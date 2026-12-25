using AI_Studio.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AI_Studio
{
    internal abstract class AIBaseCommand<T> : BaseCommand<T> where T : class, new()
    {
        protected abstract PromptKind Kind { get; }
        protected abstract Task<string> GetCustomizationAsync(Commands options, List<string> fallback);

        protected virtual Task<string> BuildAdditionalContextAsync(ITextSnapshot snapshot, SnapshotSpan selection,
            CancellationToken cancellationToken) => Task.FromResult<string>(null);

        protected override async Task ExecuteAsync(OleMenuCmdEventArgs e)
        {
            var generalOptions = await General.GetLiveInstanceAsync();
            var options = await Commands.GetLiveInstanceAsync();

            if (ChatClientFactory.RequiresApiKey(generalOptions.Provider) && string.IsNullOrEmpty(generalOptions.ApiKey))
            {
                await VS.MessageBox.ShowAsync(
                    $"API Key is missing for {generalOptions.Provider}. Go to Tools > Options > AI Studio > General to add your API key.",
                    buttons: OLEMSGBUTTON.OLEMSGBUTTON_OK);

                Package.ShowOptionPage(typeof(General));
                return;
            }

            var fallback = new List<string>();
            var customization = await GetCustomizationAsync(options, fallback);
            await VS.StatusBar.StartAnimationAsync(StatusAnimation.General);
            await VS.StatusBar.ShowMessageAsync("AI Studio: Working on it...");

            var statusEnded = false;
            async Task EndStatusOnceAsync()
            {
                if (statusEnded)
                {
                    return;
                }

                statusEnded = true;
                await VS.StatusBar.EndAnimationAsync(StatusAnimation.General);
                await VS.StatusBar.ShowMessageAsync("AI Studio: Done");
            }

            // === Collect all UI state on the main thread ===
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            var git = Kind is PromptKind.GenerateCommit or PromptKind.GeneratePR or PromptKind.ReviewChanges;
            string diagnostic = null;
            string diff = null;
            DocumentView docView;
            try
            {
                if (Kind is PromptKind.ExplainBuildError or PromptKind.FixBuildError)
                {
                    (docView, diagnostic) = await ProductivityInput.OpenDiagnosticAsync();
                }
                else
                {
                    docView = await VS.Documents.GetActiveDocumentViewAsync();
                }
                if (git)
                {
                    diff = ProductivityInput.SelectDiff(docView?.FilePath, Kind, generalOptions.Provider.ToString());
                    if (diff == null)
                    {
                        await EndStatusOnceAsync();
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                await EndStatusOnceAsync();
                await VS.MessageBox.ShowAsync(ex.Message, buttons: OLEMSGBUTTON.OLEMSGBUTTON_OK);
                return;
            }
            if (docView?.TextView == null)
            {
                await EndStatusOnceAsync();
                return;
            }
            var snapshot = docView.TextView.TextBuffer.CurrentSnapshot;
            var selection = docView.TextView.Selection.SelectedSpans.FirstOrDefault();
            if (selection.Snapshot == null)
            {
                var caretPoint = docView.TextView.Caret.Position.BufferPosition;
                selection = new SnapshotSpan(caretPoint, caretPoint);
            }

            if (!git && selection.Length == 0)
            {
                // Roslyn parsing is CPU-intensive — run it on a background thread
                var caretPos = selection.Start.Position;
                var snapshotForParse = snapshot;
                var expandedSpan = await Task.Run(() =>
                    TryExpandSelectionToMethod(snapshotForParse, caretPos, out var span)
                        ? (SnapshotSpan?)span
                        : null);

                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

                if (expandedSpan.HasValue)
                {
                    docView.TextView.Selection.Select(expandedSpan.Value, false);
                }
                else
                {
                    var snapshotLine = snapshot.GetLineFromPosition(caretPos);
                    docView.TextView.Selection.Select(new SnapshotSpan(snapshotLine.Start, snapshotLine.End), false);
                }

                selection = docView.TextView.Selection.SelectedSpans.FirstOrDefault();
            }

            if (selection.Snapshot == null)
            {
                var caretPoint = docView.TextView.Caret.Position.BufferPosition;
                selection = new SnapshotSpan(caretPoint, caretPoint);
            }

            var behavior = CommandPrompts.Behavior(Kind);
            // An editor action can target only one contiguous span.
            if (behavior != ResponseBehavior.Message && docView.TextView.Selection.SelectedSpans.Count > 1)
            {
                await EndStatusOnceAsync();
                await VS.MessageBox.ShowAsync("Select a single continuous block of code.", buttons: OLEMSGBUTTON.OLEMSGBUTTON_OK);
                return;
            }
            var text = diff ?? docView.TextView.Selection.StreamSelectionSpan.GetText();
            var contentTypeName = git ? "Git diff" : docView.TextView.TextDataModel.ContentType.DisplayName;
            var includeProject = options.UseProjectContext &&
                (Kind == PromptKind.CodeIt || Kind == PromptKind.Refactor || Kind == PromptKind.Explain || Kind == PromptKind.ReviewSelection || diagnostic != null);
            var isCSharp = docView.TextView.TextDataModel.ContentType.IsOfType("CSharp") || contentTypeName == "C#";
            var document = selection.Snapshot.GetOpenDocumentInCurrentContextWithChanges();
            var pendingChange = behavior == ResponseBehavior.Message ? null
                : new PendingEditorChange(docView, selection, Kind, generalOptions.FormatChangedText,
                    isCSharp, document?.Project.ParseOptions as CSharpParseOptions);
            var span = new TextSpan(selection.Start.Position, selection.Length);

            if (string.IsNullOrEmpty(text))
            {
                await EndStatusOnceAsync();
                await VS.MessageBox.ShowAsync("Nothing Selected!", buttons: OLEMSGBUTTON.OLEMSGBUTTON_OK);
                return;
            }

            var project = document?.Project.FilePath;
            var preferences = options.GetPreferences();
            int? toolWindowGeneration = null;
            var cts = RequestCancellationManager.Begin();
            try
            {
                string context;
                if (includeProject)
                {
                    await TaskScheduler.Default;
                    context = await ProjectContext.CollectAsync(document, span, cts.Token);
                }
                else
                {
                    context = await BuildAdditionalContextAsync(selection.Snapshot, selection, cts.Token);
                }
                cts.Token.ThrowIfCancellationRequested();
                await TaskScheduler.Default;
                if (diagnostic != null)
                {
                    context = "Visual Studio diagnostic: " + diagnostic + "\n" + context;
                }
                var privacy = new RequestPrivacy(generalOptions.ApiKey);
                var safeText = privacy.Mask(text);
                if (safeText != text)
                {
                    pendingChange = null;
                }
                var messages = PromptBuilder.Initial(Kind, privacy.MaskPreferences(preferences), contentTypeName,
                    safeText, privacy.Mask(customization), fallback.Select(privacy.Mask));
                var safeContext = privacy.Mask(context);
                PromptBuilder.AppendContext(messages[1], safeContext);

                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cts.Token);
                if (!RequestPreview.Confirm(messages, generalOptions, privacy.Count, project, safeText, safeContext))
                {
                    return;
                }
                cts.Token.ThrowIfCancellationRequested();
                using IChatClient client = ChatClientFactory.Create(generalOptions);
                toolWindowGeneration = await PrepareToolWindowAsync(messages, pendingChange);
                await TaskScheduler.Default;
                cts.Token.ThrowIfCancellationRequested();
                var responseBuilder = new StringBuilder();
                var wasCancelled = false;

                try
                {
                    await foreach (var update in client.GetStreamingResponseAsync(messages, cancellationToken: cts.Token))
                    {
                        var chunk = update?.Text;
                        if (string.IsNullOrEmpty(chunk))
                            continue;

                        responseBuilder.Append(chunk);
                        await ShowResponseInToolWindowAsync(responseBuilder.ToString(), isStreaming: true,
                            conversationGeneration: toolWindowGeneration);
                        await TaskScheduler.Default;
                    }
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    wasCancelled = true;
                }

                wasCancelled |= cts.IsCancellationRequested;
                var response = responseBuilder.ToString();
                if (!wasCancelled && pendingChange != null && !string.IsNullOrWhiteSpace(response))
                {
                    pendingChange.Response = pendingChange.Validate(response, cts.Token);
                    if (pendingChange.Response == null)
                    {
                        response += "\n\n**Editor action unavailable.** Review the response for mixed Markdown, syntax errors or unintended code changes.";
                    }
                }
                if (wasCancelled)
                    response = response.Length > 0 ? response + "\n\n_(stopped)_" : "_(stopped)_";
                await ShowResponseInToolWindowAsync(response, conversationGeneration: toolWindowGeneration);

                if (wasCancelled)
                {
                    await EndStatusOnceAsync();
                    await VS.StatusBar.ShowMessageAsync("AI Studio: Stopped");
                }
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                if (toolWindowGeneration.HasValue)
                {
                    await ShowResponseInToolWindowAsync("_(stopped)_", conversationGeneration: toolWindowGeneration);
                }
                await EndStatusOnceAsync();
                await VS.StatusBar.ShowMessageAsync("AI Studio: Stopped");
            }
            catch (Exception ex)
            {
                if (pendingChange != null)
                {
                    pendingChange.Response = null;
                }
                if (toolWindowGeneration.HasValue)
                {
                    await ShowResponseInToolWindowAsync("Request failed: " + ex.Message, conversationGeneration: toolWindowGeneration);
                }
                else
                {
                    await VS.MessageBox.ShowErrorAsync("AI Studio", "Could not prepare the request. Check the selected context and provider settings.");
                }
            }
            finally
            {
                RequestCancellationManager.End(cts);
                await EndStatusOnceAsync();
            }

        }

        private bool TryExpandSelectionToMethod(ITextSnapshot snapshot, int caretPosition, out SnapshotSpan methodSpan)
        {
            methodSpan = default;

            if (snapshot == null || snapshot.Length == 0)
            {
                return false;
            }

            SyntaxTree syntaxTree;
            try
            {
                syntaxTree = CSharpSyntaxTree.ParseText(snapshot.GetText());
            }
            catch
            {
                return false;
            }

            var root = syntaxTree.GetRoot();
            var safePosition = Math.Max(0, Math.Min(caretPosition, snapshot.Length - 1));
            var token = root.FindToken(safePosition, findInsideTrivia: true);
            var methodNode = token.Parent?
                .AncestorsAndSelf()
                .OfType<BaseMethodDeclarationSyntax>()
                .FirstOrDefault();

            if (methodNode == null)
            {
                return false;
            }

            var span = methodNode.FullSpan;
            if (span.End > snapshot.Length)
            {
                return false;
            }

            methodSpan = new SnapshotSpan(snapshot, Span.FromBounds(span.Start, span.End));
            return true;
        }

        private async System.Threading.Tasks.Task<int> PrepareToolWindowAsync(List<ChatMessage> messages, PendingEditorChange pendingChange)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var toolWindow = await Package.FindToolWindowAsync(
                typeof(OutputToolWindow), 0, true, VsShellUtilities.ShutdownToken);
            var windowFrame = (IVsWindowFrame)toolWindow.Frame;
            ErrorHandler.ThrowOnFailure(windowFrame.Show());
            if (toolWindow is OutputToolWindow outputWindow)
                return await outputWindow.BeginStreamingAsync(messages, pendingChange);

            return 0;
        }

        private async Task ShowResponseInToolWindowAsync(string response, bool isStreaming = false, int? conversationGeneration = null)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var toolWindow = await Package.FindToolWindowAsync(
                typeof(OutputToolWindow), 0, true, VsShellUtilities.ShutdownToken);
            if (toolWindow is OutputToolWindow outputWindow)
                await outputWindow.UpdateContentAsync(response, isStreaming, conversationGeneration);
        }
    }
}

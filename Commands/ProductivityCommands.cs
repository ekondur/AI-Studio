using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Shell.TableManager;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace AI_Studio
{
    internal abstract class ProductivityCommand<T> : AIBaseCommand<T> where T : class, new()
    {
        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.Productivity);
    }

    [Command(PackageIds.GenerateCommit)]
    internal sealed class GenerateCommit : ProductivityCommand<GenerateCommit>
    {
        protected override PromptKind Kind => PromptKind.GenerateCommit;
    }

    [Command(PackageIds.GeneratePR)]
    internal sealed class GeneratePR : ProductivityCommand<GeneratePR>
    {
        protected override PromptKind Kind => PromptKind.GeneratePR;
    }

    [Command(PackageIds.ReviewChanges)]
    internal sealed class ReviewChanges : ProductivityCommand<ReviewChanges>
    {
        protected override PromptKind Kind => PromptKind.ReviewChanges;
    }

    [Command(PackageIds.ReviewSelection)]
    internal sealed class ReviewSelection : ProductivityCommand<ReviewSelection>
    {
        protected override PromptKind Kind => PromptKind.ReviewSelection;
    }

    [Command(PackageIds.ExplainBuildError)]
    internal sealed class ExplainBuildError : ProductivityCommand<ExplainBuildError>
    {
        protected override PromptKind Kind => PromptKind.ExplainBuildError;
    }

    [Command(PackageIds.FixBuildError)]
    internal sealed class FixBuildError : ProductivityCommand<FixBuildError>
    {
        protected override PromptKind Kind => PromptKind.FixBuildError;
    }

    internal static class ProductivityInput
    {
        internal static async Task<(DocumentView, string)> OpenDiagnosticAsync()
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var list = await VS.GetServiceAsync<SVsErrorList, IErrorList>();
            var entries = list.TableControl.SelectedEntries.ToArray();
            if (entries.Length != 1 ||
                !entries[0].TryGetValue(StandardTableKeyNames.DocumentName, out string path) ||
                !entries[0].TryGetValue(StandardTableKeyNames.Line, out int line) ||
                !entries[0].TryGetValue(StandardTableKeyNames.Text, out string message) || !File.Exists(path))
            {
                throw new InvalidOperationException("Select one Error List entry with a source file and line.");
            }

            entries[0].TryGetValue(StandardTableKeyNames.ErrorCode, out string code);
            entries[0].TryGetValue(StandardTableKeyNames.Column, out int column);
            var view = await VS.Documents.OpenAsync(path);
            var snapshot = view.TextView.TextSnapshot;
            if (line < 0 || line >= snapshot.LineCount)
            {
                throw new InvalidOperationException("The diagnostic is stale. Rebuild the project.");
            }
            var target = snapshot.GetLineFromLineNumber(line);
            view.TextView.Selection.Clear();
            view.TextView.Caret.MoveTo(target.Start + Math.Min(Math.Max(column, 0), target.Length));
            return (view, $"{Path.GetFileName(path)}:{line + 1}:{column + 1} {code} {message}");
        }

        internal static string SelectDiff(string file, PromptKind kind, string provider)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (string.IsNullOrWhiteSpace(file))
            {
                throw new InvalidOperationException("Open a saved file in a Git repository.");
            }
            var directory = Path.GetDirectoryName(file);
            var dialog = new DialogWindow { Title = "AI Studio — Review Git context", Width = 820, Height = 580 };
            var panel = new DockPanel { Margin = new Thickness(12) };
            dialog.Content = panel;
            var scope = new ComboBox
            {
                ItemsSource = new[] { "Staged changes", "Tracked changes vs HEAD", "Branch changes vs merge base" },
                SelectedIndex = kind switch
                {
                    PromptKind.GenerateCommit => (int)DiffScope.Staged,
                    PromptKind.GeneratePR => (int)DiffScope.Branch,
                    _ => (int)DiffScope.WorkingTree
                }
            };
            var baseline = new TextBox { Text = "origin/main", ToolTip = "Base branch for branch comparisons" };
            var preview = new TextBox
            {
                IsReadOnly = true, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontFamily = new System.Windows.Media.FontFamily("Consolas")
            };
            var load = new Button { Content = "Load diff" };
            var send = new Button { Content = "Send displayed diff to " + provider, IsEnabled = false };
            foreach (var control in new Control[] { scope, baseline, load,
                new Label { Content = "Repository-wide diff from " + directory + ". Check for secrets before sending." }, send })
            {
                control.Margin = new Thickness(0, 3, 0, 3);
                DockPanel.SetDock(control, Dock.Top);
                panel.Children.Add(control);
            }
            panel.Children.Add(preview);
            void Reset()
            {
                baseline.IsEnabled = scope.SelectedIndex == (int)DiffScope.Branch;
                preview.Clear();
                send.IsEnabled = false;
            }
            scope.SelectionChanged += (_, _) => Reset();
            baseline.TextChanged += (_, _) => Reset();
            Reset();
            load.Click += (_, _) => _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                load.IsEnabled = scope.IsEnabled = baseline.IsEnabled = send.IsEnabled = false;
                try
                {
                    var selected = (DiffScope)scope.SelectedIndex;
                    var branch = baseline.Text.Trim();
                    preview.Text = await Task.Run(() => GitDiff.ReadAsync(directory, selected, branch));
                    send.IsEnabled = true;
                }
                catch (Exception ex) { preview.Text = ex.Message; }
                finally
                {
                    load.IsEnabled = scope.IsEnabled = true;
                    baseline.IsEnabled = scope.SelectedIndex == (int)DiffScope.Branch;
                }
            });
            send.Click += (_, _) => dialog.DialogResult = true;
            return dialog.ShowModal() == true ? preview.Text : null;
        }
    }
}

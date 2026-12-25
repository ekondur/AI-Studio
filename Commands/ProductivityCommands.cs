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

        internal static string SelectDiff(string file, PromptKind kind, General options)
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
            var action = options.ShowRequestPreview ? "Review request for " : "Send to ";
            var send = new Button { Content = action + options.Provider, IsEnabled = false };
            var files = new ListBox { MaxHeight = 164 };
            var all = new CheckBox { Content = "Select all files", IsEnabled = false };
            var stats = new Label();
            foreach (var control in new Control[] { scope, baseline, load, all, files, stats, send })
            {
                control.Margin = new Thickness(0, 3, 0, 3);
                DockPanel.SetDock(control, Dock.Top);
                panel.Children.Add(control);
            }
            panel.Children.Add(preview);
            bool updating = false;
            string selection = null;
            void Reset()
            {
                baseline.IsEnabled = scope.SelectedIndex == (int)DiffScope.Branch;
                files.Items.Clear();
                all.IsChecked = false;
                all.IsEnabled = false;
                stats.Content = "Load changes, then select files to include. Nothing is sent yet.";
                preview.Clear();
                selection = null;
                send.IsEnabled = false;
            }
            void Refresh()
            {
                if (updating)
                {
                    return;
                }
                var selected = files.Items.Cast<CheckBox>().Where(box => box.IsChecked == true).ToList();
                all.IsChecked = selected.Count == files.Items.Count;
                selection = string.Concat(selected.Select(box => (string)box.Tag));
                stats.Content = $"{selected.Count} of {files.Items.Count} files • {selection.Length:N0} / {GitDiff.SelectionLimit:N0} characters";
                send.IsEnabled = selection.Length > 0 && selection.Length <= GitDiff.SelectionLimit;
                preview.Text = selection.Length > GitDiff.SelectionLimit
                    ? "Select fewer files to stay within the 48,000 character limit." : selection;
            }
            all.Click += (_, _) =>
            {
                updating = true;
                foreach (CheckBox box in files.Items)
                {
                    box.IsChecked = all.IsChecked;
                }
                updating = false;
                Refresh();
            };
            scope.SelectionChanged += (_, _) => Reset();
            baseline.TextChanged += (_, _) => Reset();
            Reset();
            load.Click += (_, _) => _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                Reset();
                load.IsEnabled = scope.IsEnabled = baseline.IsEnabled = send.IsEnabled = false;
                try
                {
                    var selected = (DiffScope)scope.SelectedIndex;
                    var branch = baseline.Text.Trim();
                    var diff = await Task.Run(() => GitDiff.ReadAsync(directory, selected, branch));
                    var parts = GitDiff.SplitFiles(diff);
                    foreach (var part in parts)
                    {
                        var header = part.Substring(0, part.IndexOf('\n')).TrimEnd();
                        var box = new CheckBox
                        {
                            Content = header.Substring("diff --git ".Length),
                            IsChecked = diff.Length <= GitDiff.SelectionLimit,
                            Tag = part
                        };
                        box.Checked += (_, _) => Refresh();
                        box.Unchecked += (_, _) => Refresh();
                        files.Items.Add(box);
                    }
                    all.IsEnabled = true;
                    Refresh();
                }
                catch (Exception ex) { preview.Text = ex.Message; }
                finally
                {
                    Reset();
                load.IsEnabled = scope.IsEnabled = true;
                    baseline.IsEnabled = scope.SelectedIndex == (int)DiffScope.Branch;
                }
            });
            send.Click += (_, _) => dialog.DialogResult = true;
            return dialog.ShowModal() == true ? selection : null;
        }
    }
}

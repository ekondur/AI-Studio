using AI_Studio.Helpers;
using Microsoft.VisualStudio.PlatformUI;
using System.Windows;
using System.Windows.Controls;

namespace AI_Studio
{
    public partial class OutputToolWindowControl
    {
        private readonly ChatHistory _history = new ChatHistory();

        private void ExportChat(object sender, RoutedEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var picker = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export visible messages — review before sharing",
                Filter = "Markdown (*.md)|*.md", DefaultExt = ".md",
                FileName = $"AI-Studio-{DateTime.Now:yyyyMMdd-HHmmss}.md"
            };
            if (picker.ShowDialog() != true)
            {
                return;
            }
            try
            {
                System.IO.File.WriteAllText(picker.FileName, RequestPrivacy.Export(_conversation));
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                System.Windows.MessageBox.Show("Could not save the chat. Check the destination and permissions.", "AI Studio");
            }
        }

        private void ArchiveCurrent()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _history.Archive(_conversation, _commandContext, PromptInput.Text, _commandStreaming);
            PromptInput.Text = string.Empty;
        }

        private void ShowHistory(object sender, RoutedEventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var list = new ListBox { ItemsSource = _history.Entries, SelectedIndex = 0 };
            var open = new Button { Content = "Open", IsDefault = true };
            var delete = new Button { Content = "Delete" };
            var clear = new Button { Content = "Clear history" };
            var close = new Button { Content = "Close", IsCancel = true };
            var actions = new WrapPanel();
            foreach (var button in new[] { open, delete, clear, close })
            {
                button.Margin = new Thickness(0, 8, 8, 0);
                button.Padding = new Thickness(10, 4, 10, 4);
                actions.Children.Add(button);
            }
            var info = new TextBlock
            {
                Text = "Previous chats in this session (up to 20). Opening a chat restores its context. New requests use the current provider and model.",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
            };
            var panel = new DockPanel { Margin = new Thickness(12) };
            DockPanel.SetDock(info, Dock.Top);
            DockPanel.SetDock(actions, Dock.Bottom);
            panel.Children.Add(info);
            panel.Children.Add(actions);
            panel.Children.Add(list);
            var dialog = new DialogWindow
            {
                Title = "AI Studio — Chat history", Content = panel,
                Width = 520, Height = 360, MinWidth = 340, MinHeight = 260
            };
            void UpdateActions()
            {
                open.IsEnabled = delete.IsEnabled = list.SelectedIndex >= 0;
                clear.IsEnabled = _history.Entries.Count > 0;
            }
            UpdateActions();
            list.SelectionChanged += (_, _) => UpdateActions();
            delete.Click += (_, _) =>
            {
                _history.Remove((SavedChat)list.SelectedItem);
                list.Items.Refresh();
                list.SelectedIndex = list.Items.Count > 0 ? 0 : -1;
                UpdateActions();
            };
            clear.Click += (_, _) =>
            {
                if (System.Windows.MessageBox.Show(dialog, "Delete all previous chats? The current chat will stay open.",
                    "AI Studio", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    _history.Clear();
                    dialog.DialogResult = false;
                }
            };
            open.Click += (_, _) => dialog.DialogResult = true;
            if (dialog.ShowModal() == true && list.SelectedItem is SavedChat chat)
            {
                _history.Remove(chat);
                SwitchChat(chat);
            }
        }
    }
}

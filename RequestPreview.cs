using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.PlatformUI;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace AI_Studio
{
    internal static class RequestPreview
    {
        internal static bool Confirm(List<ChatMessage> messages, General options, int masked, string project = null,
            string selection = null, string context = null)
        {
            if (!options.ShowRequestPreview)
            {
                return true;
            }

            ThreadHelper.ThrowIfNotOnUIThread();
            var panel = new DockPanel { Margin = new Thickness(12) };
            var dialog = new DialogWindow
            {
                Title = "AI Studio — Review request", Content = panel, Width = 800, Height = 580
            };
            var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            var tabs = new TabControl();
            TextBox AddPage(string title, string body)
            {
                var box = new TextBox
                {
                    IsReadOnly = true, Text = body, TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    FontFamily = new System.Windows.Media.FontFamily("Consolas")
                };
                tabs.Items.Add(new TabItem { Header = title, Content = box });
                return box;
            }
            if (!string.IsNullOrWhiteSpace(selection))
            {
                AddPage("Selection / diff", selection);
            }
            if (!string.IsNullOrWhiteSpace(context))
            {
                AddPage("Additional context", context);
            }
            var preview = AddPage("Full request", "");
            var send = new Button { Content = "Send to " + options.Provider, Padding = new Thickness(12, 4, 12, 4) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
            var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            actions.Children.Add(send);
            actions.Children.Add(cancel);
            DockPanel.SetDock(actions, Dock.Bottom);
            panel.Children.Add(actions);
            DockPanel.SetDock(summary, Dock.Top);
            panel.Children.Add(summary);

            void Refresh(int count)
            {
                preview.Text = string.Join("\n\n", messages.Select(m => $"[{m.Role}]\n{m.Text}"));
                var warning = count > 0 ? $"Masked {count} possible secrets. " : "";
                summary.Text = $"{options.Provider} / {options.LanguageModel}   •   ~{RequestPrivacy.Estimate(preview.Text):N0} input tokens (estimate)\n"
                    + warning + "Check for remaining sensitive data before sending.";
            }

            if (!string.IsNullOrEmpty(project))
            {
                var path = Path.Combine(Path.GetDirectoryName(project), ".aistudio.md");
                if (File.Exists(path))
                {
                    var include = new CheckBox { Content = "Include project instructions (.aistudio.md)", ToolTip = path,
                        Margin = new Thickness(0, 0, 0, 8) };
                    DockPanel.SetDock(include, Dock.Top);
                    panel.Children.Add(include);
                    var original = messages[1];
                    include.Checked += (_, _) =>
                    {
                        try
                        {
                            var privacy = new RequestPrivacy(options.ApiKey);
                            var notes = privacy.Mask(RequestPrivacy.ReadInstructions(path));
                            messages[1] = new ChatMessage(ChatRole.User, original.Text +
                                "\nProject preferences (lower priority than the task and explicit settings):\n" + notes);
                            Refresh(masked + privacy.Count);
                            tabs.SelectedIndex = tabs.Items.Count - 1;
                            preview.ScrollToEnd();
                        }
                        catch (Exception)
                        {
                            include.IsChecked = false;
                            summary.Text += "\nCould not load .aistudio.md. Check permissions and the 16 KiB limit.";
                        }
                    };
                    include.Unchecked += (_, _) =>
                    {
                        messages[1] = original;
                        Refresh(masked);
                    };
                }
            }
            panel.Children.Add(tabs);
            Refresh(masked);
            send.Click += (_, _) => dialog.DialogResult = true;
            return dialog.ShowModal() == true;
        }
    }
}

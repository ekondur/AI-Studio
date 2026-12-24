using AI_Studio.Helpers;
using Microsoft.VisualStudio.PlatformUI;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace AI_Studio
{
    internal static class ModelPicker
    {
        internal static async Task ShowAsync()
        {
            var options = await General.GetLiveInstanceAsync();
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            var provider = options.Provider;
            var endpoint = options.ApiEndpoint;
            var model = new ComboBox { IsEditable = true, Text = options.LanguageModel, MinHeight = 26 };
            var test = new Button { Content = "Test connection and list models" };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var save = new Button { Content = "Save model", IsDefault = true };
            var cancel = new Button { Content = "Cancel", IsCancel = true };
            var panel = new StackPanel { Margin = new Thickness(14) };
            var dialog = new DialogWindow
            {
                Title = "AI Studio — " + provider, Width = 480, SizeToContent = SizeToContent.Height,
                Content = panel, ResizeMode = ResizeMode.NoResize
            };
            try
            {
                status.Text = "Test sends a model list request to " + ModelCatalog.Address(provider, endpoint).GetLeftPart(UriPartial.Authority)
                    + ". No chat messages are sent.";
            }
            catch (ArgumentException ex)
            {
                status.Text = ex.Message;
                test.IsEnabled = false;
            }

            foreach (var item in new FrameworkElement[] {
                new TextBlock { Text = provider == AIProvider.AzureAI ? "Model or deployment name" : "Language model" },
                model, test, status, save, cancel })
            {
                item.Margin = new Thickness(0, 4, 0, 4);
                panel.Children.Add(item);
            }
            using var lifetime = new CancellationTokenSource();
            var token = lifetime.Token;
            test.Click += (_, _) => _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                test.IsEnabled = save.IsEnabled = model.IsEnabled = false;
                status.Text = "Connecting…";
                try
                {
                    var names = await ModelCatalog.LoadAsync(provider, endpoint, options.ApiKey, token);
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }
                    var current = model.Text;
                    model.ItemsSource = names;
                    model.Text = current;
                    status.Text = $"Connected. {names.Length} models listed. Choose a chat model or enter a name manually. Chat access was not tested.";
                    model.IsEnabled = true;
                    model.IsDropDownOpen = names.Length > 0;
                }
                catch (OperationCanceledException)
                {
                    status.Text = "Connection test timed out.";
                }
                catch (InvalidOperationException ex)
                {
                    status.Text = ex.Message;
                }
                catch (Exception)
                {
                    status.Text = "Could not read models. Check the provider, endpoint and credentials under Tools > Options > AI Studio > General.";
                }
                finally
                {
                    test.IsEnabled = save.IsEnabled = model.IsEnabled = true;
                }
            });
            save.Click += (_, _) =>
            {
                if (!ModelCatalog.IsValidName(model.Text.Trim()))
                {
                    status.Text = "Enter a model name (1–256 characters).";
                    return;
                }
                dialog.DialogResult = true;
            };
            var accepted = dialog.ShowModal();
            lifetime.Cancel();
            if (accepted == true)
            {
                var original = options.LanguageModel;
                options.LanguageModel = model.Text.Trim();
                try
                {
                    await options.SaveAsync();
                }
                catch (Exception)
                {
                    options.LanguageModel = original;
                    await VS.MessageBox.ShowErrorAsync("AI Studio", "Could not save the model. The previous setting was restored.");
                }
            }
        }
    }
}

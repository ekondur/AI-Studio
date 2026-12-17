namespace AI_Studio
{
    using System.Collections.Generic;
    using AI_Studio.Helpers;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.Text;
    using Microsoft.VisualStudio.Text;
    using Microsoft.VisualStudio.Threading;
    using System.Threading;
    using System.Threading.Tasks;

    [Command(PackageIds.AddUnitTests)]
    internal sealed class AddUnitTests : AIBaseCommand<AddUnitTests>
    {
        protected override PromptKind Kind => PromptKind.AddUnitTests;

        protected override async Task<string> GetCustomizationAsync(Commands options, List<string> fallback)
        {
            var opts = await UnitTests.GetLiveInstanceAsync();

            if (!string.IsNullOrEmpty(opts.UnitTestingFramework))
            {
                fallback.Add($"Fallback unit testing framework (when no existing project convention applies): {opts.UnitTestingFramework}");
            }

            if (!string.IsNullOrEmpty(opts.IsolationFramework))
            {
                fallback.Add($"Fallback isolation framework: {opts.IsolationFramework}");
            }

            if (!string.IsNullOrEmpty(opts.TestDataFramework))
            {
                fallback.Add($"Fallback test/dummy data framework: {opts.TestDataFramework}");
            }

            if (!string.IsNullOrEmpty(opts.AssertionFramework))
            {
                fallback.Add($"Fallback assertion framework: {opts.AssertionFramework}");
            }

            return opts.Customize;
        }

        protected override async Task<string> BuildAdditionalContextAsync(ITextSnapshot snapshot, SnapshotSpan selection,
            CancellationToken cancellationToken)
        {
            var options = await UnitTests.GetLiveInstanceAsync();
            if (!options.UseExistingTestContext)
                return "\nTest reference collection is disabled. Only the selection and configured framework preferences are available.";
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            var document = snapshot.GetOpenDocumentInCurrentContextWithChanges();
            if (document == null || document.Project.Language != LanguageNames.CSharp)
                return "\nSelection-only test generation: no loaded C# solution document was available. Existing tests and base classes were not inspected.";
            var preferredProject = options.PreferredTestProject;
            await VS.StatusBar.ShowMessageAsync("AI Studio: Collecting existing tests, base classes and fixtures...");
            await TaskScheduler.Default;
            var span = new TextSpan(selection.Start.Position, selection.Length);
            // Separate budgets reserve room/time for test setup even when production dependencies are large.
            var references = await new TestGenerationContextCollector().CollectAsync(document, span, preferredProject, cancellationToken);
            var production = await new SourceContextCollector(maxDeclarations: 32, maxCharacters: 32000,
                timeout: TimeSpan.FromSeconds(15), testGeneration: true).CollectAsync(document, span, cancellationToken);
            return production + references;
        }
    }
}

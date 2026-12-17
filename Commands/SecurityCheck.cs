namespace AI_Studio
{
    using System.Collections.Generic;
    using AI_Studio.Helpers;
    using Microsoft.VisualStudio.Text;
    using System.Threading;
    using System.Threading.Tasks;

    [Command(PackageIds.SecurityCheck)]
    internal sealed class SecurityCheck : AIBaseCommand<SecurityCheck>
    {
        protected override PromptKind Kind => PromptKind.SecurityCheck;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.SecurityCheck);

        protected override Task<string> BuildAdditionalContextAsync(ITextSnapshot snapshot, SnapshotSpan selection,
            CancellationToken cancellationToken) =>
            EditorAnalysisContext.CollectAsync(snapshot, selection, securityAnalysis: true, cancellationToken: cancellationToken);
    }
}

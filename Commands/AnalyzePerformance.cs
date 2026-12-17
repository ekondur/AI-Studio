using AI_Studio.Helpers;
using Microsoft.VisualStudio.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AI_Studio
{
    [Command(PackageIds.AnalyzePerformance)]
    internal sealed class AnalyzePerformance : AIBaseCommand<AnalyzePerformance>
    {
        protected override PromptKind Kind => PromptKind.AnalyzePerformance;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.AnalyzePerformance);

        protected override Task<string> BuildAdditionalContextAsync(ITextSnapshot snapshot, SnapshotSpan selection,
            CancellationToken cancellationToken) =>
            EditorAnalysisContext.CollectAsync(snapshot, selection, securityAnalysis: false, cancellationToken: cancellationToken);
    }
}

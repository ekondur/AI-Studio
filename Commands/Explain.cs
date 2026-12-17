namespace AI_Studio
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    [Command(PackageIds.Explain)]
    internal sealed class Explain : AIBaseCommand<Explain>
    {
        protected override PromptKind Kind => PromptKind.Explain;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.Explain);
    }
}

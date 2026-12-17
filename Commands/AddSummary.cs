namespace AI_Studio
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    [Command(PackageIds.AddSummary)]
    internal sealed class AddSummary : AIBaseCommand<AddSummary>
    {
        protected override PromptKind Kind => PromptKind.AddSummary;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.AddSummary);
    }
}

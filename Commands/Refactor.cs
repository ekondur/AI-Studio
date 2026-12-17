namespace AI_Studio
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    [Command(PackageIds.Refactor)]
    internal sealed class Refactor : AIBaseCommand<Refactor>
    {
        protected override PromptKind Kind => PromptKind.Refactor;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.Refactor);
    }
}

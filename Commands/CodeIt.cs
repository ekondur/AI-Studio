namespace AI_Studio
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    [Command(PackageIds.CodeIt)]
    internal sealed class CodeIt : AIBaseCommand<CodeIt>
    {
        protected override PromptKind Kind => PromptKind.CodeIt;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.CodeIt);
    }
}

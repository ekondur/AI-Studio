namespace AI_Studio
{
    using System.Collections.Generic;
    using System.Threading.Tasks;

    [Command(PackageIds.AddComments)]
    internal sealed class AddComments : AIBaseCommand<AddComments>
    {
        protected override PromptKind Kind => PromptKind.AddComments;

        protected override Task<string> GetCustomizationAsync(Commands options, List<string> fallback) =>
            Task.FromResult(options.AddComments);
    }
}

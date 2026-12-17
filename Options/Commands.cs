using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AI_Studio
{
    internal partial class OptionsProvider
    {
        // Register the options with this attribute on your package class:
        // [ProvideOptionPage(typeof(OptionsProvider.CommandsOptions), "AI_Studio", "Commands", 0, 0, true, SupportsProfiles = true)]
        [ComVisible(true)]
        public class CommandsOptions : BaseOptionPage<Commands> { }
    }

    public class Commands : BaseOptionModel<Commands>
    {
        [Category("Commands")]
        [DisplayName("Developer Productivity")]
        [Description("Additional preferences for Git drafts, reviews and build diagnostics.")]
        public string Productivity { get; set; }

        [Category("Project Context")]
        [DisplayName("Use C# Project Context")]
        [Description("Send project conventions, containing declarations and dependency source to the provider for Code It, Refactor, Explain, Review Selection and build diagnostics. Includes unsaved code. Off by default.")]
        [DefaultValue(false)]
        public bool UseProjectContext { get; set; }

        [Category("Languages")]
        [DisplayName("Response Language")]
        [Description("Language for prose and chat. Leave empty to follow the user.")]
        public string ResponseLanguage { get; set; }

        [Category("Languages")]
        [DisplayName("Code Comments Language")]
        [Description("Language for inline comments. Leave empty to follow the source.")]
        public string CommentLanguage { get; set; }

        [Category("Languages")]
        [DisplayName("Documentation Language")]
        [Description("Language for API documentation. Leave empty to follow the source.")]
        public string DocumentationLanguage { get; set; }

        [Category("Style")]
        [DisplayName("Explanation Detail")]
        [DefaultValue(ExplanationDetail.Standard)]
        public ExplanationDetail Detail { get; set; } = ExplanationDetail.Standard;

        [Category("Style")]
        [DisplayName("Comment Density")]
        [DefaultValue(CommentDensity.Standard)]
        public CommentDensity Density { get; set; } = CommentDensity.Standard;

        [Category("Style")]
        [DisplayName("Refactoring Level")]
        [DefaultValue(RefactoringLevel.Conservative)]
        public RefactoringLevel Refactoring { get; set; } = RefactoringLevel.Conservative;

        internal PromptPreferences GetPreferences() => new PromptPreferences
        {
            ResponseLanguage = ResponseLanguage,
            CommentLanguage = CommentLanguage,
            DocumentationLanguage = DocumentationLanguage,
            Detail = Detail,
            Density = Density,
            Refactoring = Refactoring
        };

        [Category("Commands")]
        [DisplayName("Add Summary")]
        [Description("Additional instructions for the 'Add Summary' command.")]
        public string AddSummary { get; set; }

        [Category("Commands")]
        [DisplayName("Add Comments")]
        [Description("Additional instructions for the 'Add Comments' command.")]
        public string AddComments { get; set; }

        [Category("Commands")]
        [DisplayName("Refactor")]
        [Description("Additional instructions for the 'Refactor' command.")]
        public string Refactor { get; set; }

        [Category("Commands")]
        [DisplayName("Explain")]
        [Description("Additional instructions for the 'Explain' command.")]
        public string Explain { get; set; }

        [Category("Commands")]
        [DisplayName("Code It")]
        [Description("Additional instructions for the 'Code It' command.")]
        public string CodeIt { get; set; }

        [Category("Commands")]
        [DisplayName("Security Check")]
        [Description("Additional instructions for security review, including C# solution dependencies, upstream callers and relevant attributes when available.")]
        public string SecurityCheck { get; set; }

        [Category("Commands")]
        [DisplayName("Analyze Performance")]
        [Description("Additional instructions for performance analysis of selected C# code and its solution dependencies.")]
        public string AnalyzePerformance { get; set; }
    }
}

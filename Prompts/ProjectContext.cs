using AI_Studio.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AI_Studio
{
    internal static class ProjectContext
    {
        private static readonly string[] StyleKeys =
        {
            "indent_style", "indent_size", "csharp_new_line_before_open_brace",
            "csharp_style_namespace_declarations", "csharp_style_var_for_built_in_types",
            "csharp_style_expression_bodied_methods", "dotnet_sort_system_directives_first"
        };

        internal static async Task<string> CollectAsync(Document document, TextSpan span, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (document?.Project.Language != LanguageNames.CSharp)
                return "Selection only. No loaded C# project was available.";

            var root = await document.GetSyntaxRootAsync(token).ConfigureAwait(false) as CompilationUnitSyntax;
            if (root == null || span.IsEmpty || span.End > root.FullSpan.End)
                return "Selection only. No matching syntax tree was available.";

            var project = document.Project;
            var result = new StringBuilder();
            result.AppendLine("Project: " + project.Name);
            result.AppendLine("C# version: " + ((CSharpParseOptions)root.SyntaxTree.Options).LanguageVersion);
            result.AppendLine("Project nullable mode: " + project.CompilationOptions?.NullableContextOptions);
            var provider = project.AnalyzerOptions.AnalyzerConfigOptionsProvider;
            var options = provider.GetOptions(root.SyntaxTree);
            if (provider.GlobalOptions.TryGetValue("build_property.TargetFramework", out var framework))
                result.AppendLine("Target framework: " + framework);
            else
                result.AppendLine("Target framework unavailable. Do not assume the latest runtime.");
            foreach (var key in StyleKeys)
                if (options.TryGetValue(key, out var value))
                    result.AppendLine(key + " = " + value);

            var scope = root.FindToken(span.Start).Parent.AncestorsAndSelf().Reverse().ToArray();
            var namespaces = scope.OfType<BaseNamespaceDeclarationSyntax>().ToArray();
            result.AppendLine("Namespace: " + string.Join(".", namespaces.Select(n => n.Name.ToString())));
            foreach (var type in scope.OfType<TypeDeclarationSyntax>())
                result.AppendLine("Containing type: " + type.Identifier.Text + type.TypeParameterList + " " + type.BaseList);
            foreach (var import in root.Usings.Concat(namespaces.SelectMany(n => n.Usings)).Take(40))
                result.AppendLine(import.ToString());
            if (result.Length > 4000)
            {
                result.Length = 4000;
                result.AppendLine(" [metadata truncated]");
            }

            if (span.Length > 12000)
                return result.AppendLine("Dependencies skipped for a large selection.").ToString();

            var collector = new SourceContextCollector(maxDepth: 2, maxDeclarations: 16,
                maxCharacters: 24000, timeout: TimeSpan.FromSeconds(8));
            result.Append(await collector.CollectAsync(document, span, token, generalContext: true).ConfigureAwait(false));
            return result.ToString();
        }
    }
}

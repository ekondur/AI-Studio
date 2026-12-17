using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace AI_Studio
{
    internal static class EditorResponse
    {
        // Accept raw source or one complete fenced block. Never remove backticks inside a line.
        internal static string Extract(string response)
        {
            if (string.IsNullOrWhiteSpace(response) || response.IndexOf('\0') >= 0)
                return null;

            var lines = response.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var first = Array.FindIndex(lines, line => !string.IsNullOrWhiteSpace(line));
            var last = Array.FindLastIndex(lines, line => !string.IsNullOrWhiteSpace(line));
            var opening = lines[first].Trim();
            var fence = opening.StartsWith("```", StringComparison.Ordinal) ? "```" :
                opening.StartsWith("~~~", StringComparison.Ordinal) ? "~~~" : null;
            if (fence != null)
            {
                if (last <= first + 1 || lines[last].Trim() != fence ||
                    opening.Substring(3).Any(c => !char.IsLetterOrDigit(c) && !"#+.-_".Contains(c)))
                    return null;
                first++;
                last--;
            }
            for (var i = first; i <= last; i++)
            {
                var line = lines[i].TrimStart();
                if (line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("~~~", StringComparison.Ordinal))
                    return null;
            }

            var code = fence == null ? response : string.Join("\n", lines, first, last - first + 1);
            return string.IsNullOrWhiteSpace(code) ? null : code;
        }

        internal static bool ValidCSharp(PromptKind kind, string source, TextSpan selection, string code,
            CSharpParseOptions options, CancellationToken token)
        {
            var before = CSharpSyntaxTree.ParseText(source, options, cancellationToken: token);
            var insert = CommandPrompts.Behavior(kind) == ResponseBehavior.Insert;
            var change = insert ? new TextChange(new TextSpan(selection.End, 0), "\n" + code)
                : new TextChange(selection, code);
            var after = before.WithChangedText(before.GetText(token).WithChanges(change));

            // Existing syntax errors elsewhere in an unfinished document need not block a local edit.
            var errors = before.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error)
                .GroupBy(d => d.GetMessage()).ToDictionary(group => group.Key, group => group.Count());
            foreach (var diagnostic in after.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error))
            {
                var message = diagnostic.GetMessage();
                if (!errors.TryGetValue(message, out var count) || count == 0)
                    return false;
                errors[message] = count - 1;
            }

            if (kind == PromptKind.AddComments || kind == PromptKind.AddSummary)
                return ProtectedParts(before.GetRoot(token)).SequenceEqual(ProtectedParts(after.GetRoot(token)));
            return true;
        }

        private static IEnumerable<string> ProtectedParts(SyntaxNode root)
        {
            foreach (var token in root.DescendantTokens())
            {
                foreach (var item in token.LeadingTrivia.Where(Protected))
                    yield return item.ToFullString();
                yield return token.Text;
                foreach (var item in token.TrailingTrivia.Where(Protected))
                    yield return item.ToFullString();
            }
        }

        private static bool Protected(SyntaxTrivia trivia) =>
            trivia.IsDirective || trivia.IsKind(SyntaxKind.DisabledTextTrivia) || trivia.IsKind(SyntaxKind.SkippedTokensTrivia);
    }
}

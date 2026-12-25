using Microsoft.Extensions.AI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AI_Studio
{
    internal sealed class RequestPrivacy
    {
        internal const string Marker = "[REDACTED]";
        private static readonly Regex Sensitive = new Regex(
            @"-----BEGIN [A-Z ]*PRIVATE KEY-----[\s\S]*?(?:-----END [A-Z ]*PRIVATE KEY-----|\z)" +
            @"|\b(?:[a-z0-9]+[_-]){0,6}(?:api[-_ ]?key|password|pwd|(?:access|refresh|auth|id)?[-_ ]?token|(?:client[-_ ]?)?secret|connection[-_ ]?strings?|accountkey|sharedaccesssignature|authorization)[""']?[^\S\r\n]*[:=][^\r\n]*" +
            @"|\bBearer[ \t]+[\w.~+/=-]+|\b(?:sk-|gh[pousr]_|github_pat_|AKIA|AIza)[\w-]{12,}" +
            @"|\b[a-z][a-z0-9+.-]{1,20}://[^\s/:@]+:[^\s@]+@",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        private readonly string _key;
        internal int Count { get; private set; }

        internal RequestPrivacy(string key) => _key = key;

        internal string Mask(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }
            var safe = Sensitive.Replace(value, _ =>
            {
                Count++;
                return Marker;
            });
            if (!string.IsNullOrWhiteSpace(_key) && _key.Length >= 8 && safe.Contains(_key))
            {
                Count++;
                safe = safe.Replace(_key, Marker);
            }
            return safe;
        }

        internal PromptPreferences MaskPreferences(PromptPreferences preferences)
        {
            preferences.ResponseLanguage = Mask(preferences.ResponseLanguage);
            preferences.CommentLanguage = Mask(preferences.CommentLanguage);
            preferences.DocumentationLanguage = Mask(preferences.DocumentationLanguage);
            return preferences;
        }

        internal static int Estimate(string text) => (Encoding.UTF8.GetByteCount(text) + 3) / 4;

        internal static string Export(IEnumerable<ChatMessage> messages) =>
            "# AI Studio chat\n\n" + string.Join("\n\n", messages
                .Where(m => m.Role == ChatRole.User || m.Role == ChatRole.Assistant)
                .Select(m => (m.Role == ChatRole.User ? "## You" : "## AI Studio") + "\n\n" + m.Text)) + "\n";

        internal static string ReadInstructions(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("Linked instruction files are not supported.");
            }
            using var file = File.OpenRead(path);
            if (file.Length > 16384)
            {
                throw new InvalidOperationException("Project instructions exceed 16 KiB.");
            }
            using var reader = new StreamReader(file, Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }
}

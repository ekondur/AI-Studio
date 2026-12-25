using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AI_Studio
{
    internal enum DiffScope { Staged, WorkingTree, Branch }

    internal static class GitDiff
    {
        internal const int Limit = 1024 * 1024;
        internal const int SelectionLimit = 48000;

        internal static List<string> SplitFiles(string diff)
        {
            const string header = "diff --git ";
            if (!diff.StartsWith(header, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Expected a Git patch with file headers.");
            }
            var files = new List<string>();
            int start = 0;
            while (start < diff.Length)
            {
                int next = diff.IndexOf("\n" + header, start, StringComparison.Ordinal);
                int end = next < 0 ? diff.Length : next + 1;
                files.Add(diff.Substring(start, end - start));
                start = end;
            }
            return files;
        }

        internal static string FindGit()
        {
            var executable = Path.DirectorySeparatorChar == '/' ? "git" : "git.exe";
            foreach (var entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                var folder = entry.Trim('"');
                // Never resolve Git relative to the solution or Visual Studio's current directory.
                if (folder.Length == 0 || !Path.IsPathRooted(folder) ||
                    !string.Equals(Path.GetFullPath(folder), folder, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var candidate = Path.Combine(folder, executable);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            throw new FileNotFoundException("Install Git and add its installation directory to PATH.");
        }

        internal static async Task<string> ReadAsync(string directory, DiffScope scope, string baseline)
        {
            string range = scope switch
            {
                DiffScope.Staged => "--cached",
                DiffScope.WorkingTree => "HEAD",
                DiffScope.Branch when Regex.IsMatch(baseline ?? "", @"\A[A-Za-z0-9_][A-Za-z0-9_./-]*\z",
                    RegexOptions.None, TimeSpan.FromMilliseconds(250))
                    && !baseline.Contains("..") => baseline + "...HEAD",
                _ => throw new ArgumentException("Enter a base branch such as origin/main.")
            };
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo(FindGit(), $"--no-pager diff --patch --no-relative --no-color --no-textconv --no-ext-diff {range} --")
                {
                    WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                }
            };
            process.StartInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
            process.Start();
            try
            {
                var errors = process.StandardError.ReadToEndAsync();
                var output = ReadBoundedAsync(process.StandardOutput);
                if (await Task.WhenAny(output, Task.Delay(15000)).ConfigureAwait(false) != output)
                {
                    throw new TimeoutException("Git diff timed out.");
                }
                var diff = await output.ConfigureAwait(false);
                if (!process.WaitForExit(3000))
                {
                    throw new TimeoutException("Git did not exit.");
                }
                var error = await errors.ConfigureAwait(false);
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(error.Split('\n')[0]);
                }
                if (string.IsNullOrWhiteSpace(diff))
                {
                    throw new InvalidOperationException("No changes in this scope.");
                }
                return diff;
            }
            finally
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
        }

        private static async Task<string> ReadBoundedAsync(StreamReader reader)
        {
            var buffer = new char[4096];
            var result = new StringBuilder();
            int count;
            while ((count = await reader.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
            {
                if (result.Length + count > Limit)
                {
                    throw new InvalidOperationException("Local diff exceeds 1,048,576 characters. Stage a smaller change.");
                }
                result.Append(buffer, 0, count);
            }
            return result.ToString();
        }
    }
}

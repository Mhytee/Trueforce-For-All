using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Xunit;

namespace TrueforceForAll.Core.Tests
{
    /// <summary>The translated guides, Guides\&lt;tag&gt;\&lt;name&gt;.md, against their
    /// English originals. GuideText picks a translation by the panel's language and
    /// falls back to English one guide at a time, so a translation is shown as
    /// written: these are the mistakes in one that break something rather than read
    /// awkwardly. A cross-reference pointing nowhere, a {{guide:|panel:}} token that
    /// lost a half, a path or port changed inside a code span, a step dropped from a
    /// numbered list.
    ///
    /// Staleness (the English changed after the translation was made) is not a
    /// failure here: a slightly old translation still shows. tools\loc\validate.ps1
    /// lists stale guides for the release checklist instead.</summary>
    public class GuideTranslationTests
    {
        private const string GuidesRel = "src/TrueforceForAll.Plugin/Guides";
        private const string LanguagesRel = "src/TrueforceForAll.Plugin/Languages";

        [Fact]
        public void EveryTranslatedGuideKeepsTheEnglishStructure()
        {
            string guides = Path.Combine(RepoRoot(), GuidesRel);
            var problems = new List<string>();
            int checkedCount = 0;
            foreach (string dir in Directory.GetDirectories(guides))
            {
                string tag = Path.GetFileName(dir);
                foreach (string file in Directory.GetFiles(dir, "*.md"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    string english = Path.Combine(guides, name + ".md");
                    if (!File.Exists(english))
                    {
                        problems.Add(tag + "/" + name + ".md: no English guide of that name");
                        continue;
                    }
                    var en = Structure(ReadUtf8(english));
                    var tr = Structure(ReadUtf8(file));
                    foreach (var kv in en)
                        if (kv.Value != tr[kv.Key])
                            problems.Add(tag + "/" + name + ".md: " + kv.Key + " differ. English [" + kv.Value + "], here [" + tr[kv.Key] + "]");
                    checkedCount++;
                }
            }
            Assert.True(problems.Count == 0, checkedCount + " translated guide(s) checked:\n" + string.Join("\n", problems));
        }

        [Fact]
        public void GuideFoldersAreShippedLanguagesWithSourceRecords()
        {
            string root = RepoRoot();
            string guides = Path.Combine(root, GuidesRel);
            var problems = new List<string>();
            foreach (string dir in Directory.GetDirectories(guides))
            {
                string tag = Path.GetFileName(dir);
                if (!File.Exists(Path.Combine(root, LanguagesRel, tag + ".json")))
                    problems.Add("Guides/" + tag + ": no Languages/" + tag + ".json, so no panel ever selects this folder");

                var names = Directory.GetFiles(dir, "*.md").Select(Path.GetFileNameWithoutExtension).ToList();
                string sourcesPath = Path.Combine(dir, "sources.json");
                var recorded = new HashSet<string>(StringComparer.Ordinal);
                if (File.Exists(sourcesPath))
                {
                    foreach (var p in JObject.Parse(ReadUtf8(sourcesPath)).Properties())
                    {
                        recorded.Add(p.Name);
                        if (!(p.Value is JValue v) || v.Type != JTokenType.String || !Regex.IsMatch((string)v, "^[0-9a-f]{16}$"))
                            problems.Add("Guides/" + tag + "/sources.json: " + p.Name + " is not a 16-digit hex hash");
                    }
                }
                foreach (string n in names)
                    if (!recorded.Contains(n))
                        problems.Add("Guides/" + tag + "/" + n + ".md: not in sources.json, so nobody can tell when its English changes");
                foreach (string r in recorded)
                    if (!names.Contains(r))
                        problems.Add("Guides/" + tag + "/sources.json: " + r + " has no translated file");
            }
            Assert.True(problems.Count == 0, string.Join("\n", problems));
        }

        /// <summary>The parts of a guide a translation must carry over unchanged,
        /// each flattened to one comparable string.</summary>
        private static Dictionary<string, string> Structure(string md)
        {
            md = md.Replace("\r\n", "\n");
            string[] lines = md.Split('\n');
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            d["link targets"] = Join(Regex.Matches(md, @"\]\(([^)\s]+)\)").Select(m => m.Groups[1].Value).OrderBy(s => s, StringComparer.Ordinal));
            d["panel tokens"] = Join(Regex.Matches(md, @"\{\{(.*?)\}\}", RegexOptions.Singleline).Select(m =>
                string.Join("+", m.Groups[1].Value.Split('|').Where(p => p.IndexOf(':') > 0)
                    .Select(p => p.Substring(0, p.IndexOf(':')).Trim()).OrderBy(s => s, StringComparer.Ordinal))));
            d["code spans"] = Join(Regex.Matches(md, "`([^`\n]+)`").Select(m => m.Groups[1].Value).OrderBy(s => s, StringComparer.Ordinal));
            d["headings"] = Join(Regex.Matches(md, @"^(#{1,6}) ", RegexOptions.Multiline).Select(m => m.Groups[1].Value.Length.ToString()));
            d["alerts"] = Join(Regex.Matches(md, @"\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]").Select(m => m.Groups[1].Value));
            d["numbered steps"] = Join(lines.Select(l => Regex.Match(l, @"^\s*(\d+)\. ")).Where(m => m.Success).Select(m => m.Groups[1].Value));
            d["bullets"] = lines.Count(l => Regex.IsMatch(l, @"^\s*[-*] ")).ToString();
            return d;
        }

        private static string Join(IEnumerable<string> parts) => string.Join(" | ", parts);

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "src", "Directory.Build.props"))) return dir.FullName;
                dir = dir.Parent;
            }
            throw new InvalidOperationException("Repo root (a folder holding src/Directory.Build.props) not found above " + AppContext.BaseDirectory);
        }

        private static string ReadUtf8(string path)
            => File.ReadAllText(path, new UTF8Encoding(false, true)).TrimStart('﻿');
    }
}

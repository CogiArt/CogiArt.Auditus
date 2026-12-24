// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CogiArt.Auditus.Tests.Architecture;

/// <summary>
/// Guard for the product rename: fails when a file outside rename/keep.json still contains an old product word or a retired name,
/// or when rename/keep.json is malformed.
/// All names come from the repo files written by rename.ps1 (rename-stamp.json, legacy-names.json) and the copies placed by the tool
/// (frozen.json, concept-words.json); no product name is written into this test.
/// </summary>
/// <remarks>
/// Scanned files: directory recursion from the repo root (no git); skipped: rename/**, folders containing .git, symbolic links, build and test output folders, *.log, binary (NUL in the first 8 KB), files over 5 MB, lock files.
/// Also skipped: CogiArt.Auditus.Api/wwwroot/, generated and git-ignored UI build output (minification hides the allowed concept identifiers); its sources are still scanned.
/// Semantics follow the rename tool: paths (glob, / separators, ** any depth) keep whole files; paths + lineRegex keep matching lines; paths + tokenRegex mask matching spans; without paths the regex applies to all files.
/// </remarks>
[TestFixture]
public class ResidueGuardTests
{
    private const string RenameFolder = "rename";
    private const string StampFile = "rename-stamp.json";
    private const string LegacyNamesFile = "legacy-names.json";
    private const string KeepFile = "keep.json";
    private const string FrozenFile = "frozen.json";
    private const string ConceptWordsFile = "concept-words.json";
    private const int BinaryProbeBytes = 8192;
    private const long MaxFileBytes = 5L * 1024 * 1024;
    private const int MaxReportedLines = 100;
    private const int MaxLineExcerpt = 140;

    private static readonly string[] SkippedFolders = [".git", "node_modules", "bin", "obj", "dist", "target", ".angular", "TestResults", "artifacts", "coverage", ".vs"];
    private static readonly string[] IgnoredPathPrefixes = ["CogiArt.Auditus.Api/wwwroot/"];
    private static readonly string[] IgnoredFileSuffixes = [".log"];
    private static readonly string[] SkippedFileNames = ["package-lock.json", "pnpm-lock.yaml", "Cargo.lock"];

    private static readonly Lazy<string> RepoRoot = new(FindRepoRoot);

    [Test]
    public void No_file_outside_keep_json_contains_an_old_product_word_or_a_retired_name()
    {
        var keep = LoadKeep();
        if (keep.Problems.Count > 0)
        {
            Assert.Fail("rename/keep.json is invalid, see Keep_json_is_valid: " + string.Join("; ", keep.Problems));
        }

        using var stamp = ReadJson(StampFile);
        if (stamp is null)
        {
            Assert.Fail("rename/rename-stamp.json is missing. Run: pwsh -File scripts/rename/rename.ps1 -Mode stamp -Repo <this repo> -Slot <slots>");
            return;
        }

        using var legacy = ReadJson(LegacyNamesFile);
        var rules = BuildRules(stamp.RootElement, legacy?.RootElement);
        var frozen = ReadStringList(FrozenFile, "frozen");
        var concept = ReadConceptEntries();
        var enumScanner = EnumScanner.Create(concept, rules.Where(rule => rule.Word is not null).Select(rule => rule.Word!));
        var conceptByWord = new Dictionary<string, ConceptRules>(StringComparer.Ordinal);

        var offenders = new List<string>();
        foreach (var relative in ListScannedFiles())
        {
            if (keep.IsWholeFileKept(relative))
            {
                continue;
            }

            var isCode = IsCodeFile(relative);
            var enumFile = enumScanner.Applies(relative);
            var lineKeeps = keep.LineRegexesFor(relative);
            var tokenKeeps = keep.TokenRegexesFor(relative);
            var lines = File.ReadAllText(Path.Combine(RepoRoot.Value, relative)).Split('\n');
            enumScanner.Reset();
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index].TrimEnd('\r');
                if (enumFile && enumScanner.IsProtectedDeclaration(line))
                {
                    continue;
                }

                if (lineKeeps.Any(regex => regex.IsMatch(line)))
                {
                    continue;
                }

                var hostScan = MaskRegexes(line, tokenKeeps);
                var masked = MaskLiterals(hostScan, frozen);
                foreach (var rule in rules)
                {
                    if (rule.CodeOnly && !isCode)
                    {
                        continue;
                    }

                    var allowlist = EmptyConcept;
                    if (rule.Word is not null)
                    {
                        if (!conceptByWord.TryGetValue(rule.Word, out var cached))
                        {
                            cached = ConceptFor(concept, rule.Word);
                            conceptByWord[rule.Word] = cached;
                        }

                        allowlist = cached;
                    }

                    if (allowlist.LinePatterns.Any(regex => regex.IsMatch(line)))
                    {
                        continue;
                    }

                    var scan = allowlist.MaskDotted(MaskLiterals(rule.BeforeFrozen ? hostScan : masked, allowlist.Phrases));
                    foreach (Match match in rule.Pattern.Matches(scan))
                    {
                        var wordLength = rule.WordAtEnd ? rule.Word!.Length : match.Length;
                        var wordIndex = rule.WordAtEnd ? match.Index + match.Length - wordLength : match.Index;
                        if (rule.CheckIdentifier && allowlist.IsAllowed(EnclosingIdentifier(line, wordIndex, wordLength)))
                        {
                            continue;
                        }

                        if (rule.Verb && allowlist.IsVerbUse(scan, match.Index, match.Length))
                        {
                            continue;
                        }

                        offenders.Add(Describe(relative, index + 1, match.Value, line));
                    }
                }
            }
        }

        FailWithList("Old product words or retired names found outside rename/keep.json. Run the rename tool (apply) or, for a deliberate exception, add a reviewed entry to rename/keep.json (or concept-words.json for a professional word):", offenders.Distinct().ToList());
    }

    private static readonly string[] NegativeExamples = ["duration", "Operation", "Iteration", "iterations", "Moratorium", "authorised", "authorized", "historis", "Doris", "Orisha", "mail.klacks-software.ch", "klacksy\\/x"];

    private static readonly string SelfCheckWord = string.Concat("Rat", "io");

    private static readonly string SelfCheckRetired = string.Concat("Or", "is");

    private static List<string> AllNegativeExamples(string word)
    {
        var lower = word.ToLowerInvariant();
        return [.. NegativeExamples, "aspect" + lower + "\\/", "x" + lower + "%2F", "dura" + lower + "n\\/x"];
    }

    private static List<string> PositiveExamples(string word, string retired)
    {
        var lower = word.ToLowerInvariant();
        return [word, lower + "-x", lower + ":id", lower + "://x", "'" + lower + ".'", word + "Service", word + "foo", "NAME=" + lower, "\\n" + lower, lower + "svc", lower.ToUpperInvariant() + "_X", retired, retired.ToLowerInvariant() + "-x", word + ".Klacks-Software.CH", "x\\-" + lower, "%2F" + lower, "\\/" + lower + "\\/x", lower + "\\.example", lower + "\\-x", "%2F" + lower + "%2F", lower + "%2E"];
    }

    [Test]
    public void Boundary_self_check_ignores_foreign_words_and_finds_product_forms()
    {
        var lower = SelfCheckWord.ToLowerInvariant();
        using var stamp = JsonDocument.Parse("{\"slots\":{\"x\":\"Verum\"},\"legacyWords\":[\"" + SelfCheckWord + "\"],\"retired\":[\"" + SelfCheckRetired + "\"],\"hosts\":[{\"old\":\"" + lower + ".klacks-software.ch\",\"new\":\"verum.example.org\"}]}");
        var rules = BuildRules(stamp.RootElement, null);

        FailWithList("Foreign words must not be hits:", AllNegativeExamples(SelfCheckWord).Where(text => rules.Any(rule => rule.Pattern.IsMatch(text))).ToList());
        var hostExample = lower + ".klacks-software.ch";
        Assert.That(rules.Any(rule => rule.BeforeFrozen && rule.Pattern.IsMatch(hostExample)), "The old host rule must scan the line before frozen strings are masked");
        FailWithList("Product forms must be hits:", PositiveExamples(SelfCheckWord, SelfCheckRetired).Where(text => !rules.Any(rule => rule.Pattern.IsMatch(text))).ToList());
    }

    [Test]
    public void Keep_json_is_valid()
    {
        var keep = LoadKeep();

        FailWithList("rename/keep.json is invalid (every entry needs a unique id, a non-empty reason and at least one of paths, lineRegex, tokenRegex):", keep.Problems);
    }

    private static readonly ConceptRules EmptyConcept = new([], [], [], [], []);

    private sealed class EnumScanner
    {
        private static readonly Regex Header = new("(?<![A-Za-z0-9_])enum\\s+(?:class\\s+|struct\\s+)?([A-Za-z_][A-Za-z0-9_]*)(?![A-Za-z0-9_])", RegexOptions.CultureInvariant);
        private static readonly Regex CommentStart = new("^\\s*(?://|/\\*|\\*)", RegexOptions.CultureInvariant);
        private static readonly string[] Extensions = ["cs", "ts", "tsx", "rs"];
        private static readonly Regex Identifier = new("^([A-Za-z_][A-Za-z0-9_]*)\\.([A-Za-z_][A-Za-z0-9_]*)$", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, Regex> memberLines;
        private string? current;
        private int depth;
        private bool opened;

        private EnumScanner(Dictionary<string, Regex> memberLines)
        {
            this.memberLines = memberLines;
        }

        public static EnumScanner Create(List<(string Word, ConceptRules Rules)> entries, IEnumerable<string> words)
        {
            var wanted = new HashSet<string>(words, StringComparer.OrdinalIgnoreCase);
            var members = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var entry in entries.Where(entry => wanted.Contains(entry.Word)))
            {
                foreach (var match in entry.Rules.Identifiers.Select(identifier => Identifier.Match(identifier)).Where(candidate => candidate.Success))
                {
                    if (!members.TryGetValue(match.Groups[1].Value, out var list))
                    {
                        list = [];
                        members[match.Groups[1].Value] = list;
                    }

                    list.Add(match.Groups[2].Value);
                }
            }

            return new EnumScanner(members.ToDictionary(
                pair => pair.Key,
                pair => new Regex("^\\s*(?:\\[[^\\]]*\\]\\s*)*(?:" + string.Join("|", pair.Value.Distinct().Select(Regex.Escape)) + ")\\s*(?:=[^,]*)?,?\\s*(?://.*|/\\*.*)?$", RegexOptions.CultureInvariant)));
        }

        public bool Applies(string relative) =>
            memberLines.Count > 0 && Extensions.Contains(Path.GetExtension(relative).TrimStart('.'), StringComparer.OrdinalIgnoreCase);

        public void Reset()
        {
            current = null;
            depth = 0;
            opened = false;
        }

        public bool IsProtectedDeclaration(string line)
        {
            if (current is null)
            {
                if (CommentStart.IsMatch(line))
                {
                    return false;
                }

                var header = Header.Match(line);
                if (header.Success && memberLines.ContainsKey(header.Groups[1].Value))
                {
                    current = header.Groups[1].Value;
                    depth = 0;
                    opened = false;
                    UpdateDepth(line[(header.Index + header.Length)..]);
                }

                return false;
            }

            var isMember = opened && depth == 1 && memberLines[current].IsMatch(line);
            UpdateDepth(line);
            return isMember;
        }

        private void UpdateDepth(string text)
        {
            foreach (var character in text)
            {
                if (character == '{')
                {
                    depth++;
                    opened = true;
                }
                else if (character == '}')
                {
                    depth--;
                }
                else
                {
                    continue;
                }

                if (opened && depth <= 0)
                {
                    current = null;
                    return;
                }
            }
        }
    }

    private sealed record Rule(string Name, string Token, Regex Pattern, string? Word, bool CheckIdentifier, bool CodeOnly = false, bool Verb = false, bool BeforeFrozen = false, bool WordAtEnd = false);

    private sealed record ConceptRules(HashSet<string> Identifiers, List<Regex> IdentifierPatterns, List<string> Phrases, List<Regex> LinePatterns, List<Regex> VerbContexts)
    {
        private readonly Regex? dottedPattern = DottedPatternFor(Identifiers);

        public string MaskDotted(string text) =>
            dottedPattern is null ? text : dottedPattern.Replace(text, match => new string(' ', match.Length));

        private static Regex? DottedPatternFor(HashSet<string> identifiers)
        {
            var dotted = identifiers.Where(identifier => !Regex.IsMatch(identifier, "^[A-Za-z0-9_]+$")).OrderByDescending(identifier => identifier.Length).Select(Regex.Escape).ToList();
            return dotted.Count == 0 ? null : new Regex("(?<![A-Za-z0-9_])(?:" + string.Join("|", dotted) + ")(?![A-Za-z0-9_])", RegexOptions.CultureInvariant);
        }

        public bool IsVerbUse(string text, int index, int length) =>
            VerbContexts.Any(regex => regex.Matches(text).Any(match => match.Index <= index && match.Index + match.Length >= index + length));

        public bool IsAllowed(string identifier) =>
            Matches(identifier) || (identifier.Length > 0 && char.IsLower(identifier[0]) && Matches(char.ToUpperInvariant(identifier[0]) + identifier[1..]));

        private bool Matches(string identifier) =>
            Identifiers.Contains(identifier) || IdentifierPatterns.Any(regex => regex.IsMatch(identifier));
    }

    private sealed record KeepEntry(string Id, string Reason, List<Regex> Paths, Regex? LineRegex, Regex? TokenRegex)
    {
        public bool AppliesTo(string path) => Paths.Count == 0 || Paths.Any(regex => regex.IsMatch(path));
    }

    private sealed record KeepSet(List<KeepEntry> Entries, List<string> Problems)
    {
        public bool IsWholeFileKept(string path) =>
            Entries.Any(entry => entry.Paths.Count > 0 && entry.LineRegex is null && entry.TokenRegex is null && entry.AppliesTo(path));

        public List<Regex> LineRegexesFor(string path) =>
            Entries.Where(entry => entry.LineRegex is not null && entry.AppliesTo(path)).Select(entry => entry.LineRegex!).ToList();

        public List<Regex> TokenRegexesFor(string path) =>
            Entries.Where(entry => entry.TokenRegex is not null && entry.AppliesTo(path)).Select(entry => entry.TokenRegex!).ToList();
    }

    private static string FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var marker = Path.Combine(directory.FullName, ".git");
            if (Directory.Exists(marker) || File.Exists(marker))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("No .git folder or file found above " + AppContext.BaseDirectory);
    }

    private static JsonDocument? ReadJson(string name)
    {
        var path = Path.Combine(RepoRoot.Value, RenameFolder, name);
        if (!File.Exists(path))
        {
            return null;
        }

        return JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    }

    private static List<string> StringArray(JsonElement parent, string property)
    {
        var result = new List<string>();
        if (parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(property, out var array) && array.ValueKind == JsonValueKind.Array)
        {
            result.AddRange(array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!));
        }

        return result;
    }

    private static List<string> ReadStringList(string fileName, string property)
    {
        using var document = ReadJson(fileName);
        return document is null ? [] : StringArray(document.RootElement, property);
    }

    private const string QuoteCharacters = "\"'`";

    private const string Boundary = "(?:(?<![A-Za-z0-9])|(?<=\\\\[nrtbf]))";

    private const string TrailingSeparator = "[-_]|\\\\(?=[^A-Za-z0-9])|%2[FfEeDd]";

    private static readonly string[] EscapedDashDot = ["\\-", "%2D", "%2d", "\\.", "\\\\.", "%2E", "%2e"];

    private static readonly string[] EscapedDot = ["\\.", "\\\\."];

    private static readonly string[] EscapedSlash = ["\\/", "%2F", "%2f"];

    private const string VerbEndingExemption = "(?!(?:ed|er|ers|ing|ings|ation|ations)(?![a-z]))";

    private static readonly string[] CodeExtensions = ["cs", "ts", "tsx", "js", "mjs", "cjs", "yml", "yaml", "toml", "ini", "env", "sh", "ps1", "psm1", "bat", "cmd", "csproj", "props", "targets", "sql", "xml", "conf", "caddy", "service", "dockerfile", "compose", "cfg", "sln", "slnx"];

    private static readonly string[] ProseNames = ["readme", "license", "licence", "changelog", "notice", "authors", "copying"];

    private static bool IsCodeFile(string relative)
    {
        var name = relative[(relative.LastIndexOf('/') + 1)..].ToLowerInvariant();
        if (name.StartsWith(".env", StringComparison.Ordinal))
        {
            return true;
        }

        var dot = name.LastIndexOf('.');
        var extension = dot > 0 ? name[(dot + 1)..] : string.Empty;
        if (extension.Length == 0)
        {
            return !ProseNames.Contains(name);
        }

        if (extension == "json")
        {
            return !Regex.IsMatch(relative, "(^|/)(i18n|locales?|_locales)/") && !Regex.IsMatch(relative, "(^|/)(de|fr|it|en)\\.json$");
        }

        return CodeExtensions.Contains(extension);
    }

    private static string LowerWordPattern(string lower)
    {
        var escaped = Regex.Escape(lower);
        var alternatives = new List<string>
        {
            Boundary + escaped + "(?=" + TrailingSeparator + ")",
            "(?<=[-_/\\\\.@=:]|%2[FfEeDd])" + escaped + "(?![A-Za-z0-9])",
            Boundary + escaped + "(?=\\.[A-Za-z])",
            Boundary + escaped + "(?=:[A-Za-z]|://)",
        };
        foreach (var quote in QuoteCharacters)
        {
            alternatives.Add("(?<=" + quote + ")" + escaped + "(?=" + quote + ")");
            alternatives.Add("(?<=" + quote + ")" + escaped + "(?=\\." + quote + "|[:/@=])");
        }

        return string.Join("|", alternatives);
    }

    private static string GluedPattern(string word) =>
        Regex.Escape(word) + "(?=[a-z])(?!(?:ed|er|ers|ing|ings|ation|ations)(?![a-z]))";

    private static string HostPattern(string host) =>
        "(?<![A-Za-z0-9-])" + Regex.Escape(host) + "(?![A-Za-z0-9-]|\\.[A-Za-z0-9-])";

    private static List<Rule> BuildRules(JsonElement stamp, JsonElement? legacy)
    {
        var currentWords = new HashSet<string>(StringComparer.Ordinal);
        if (stamp.TryGetProperty("slots", out var stampSlots) && stampSlots.ValueKind == JsonValueKind.Object)
        {
            foreach (var slot in stampSlots.EnumerateObject().Where(slot => slot.Value.ValueKind == JsonValueKind.String))
            {
                currentWords.Add(slot.Value.GetString()!);
            }
        }

        var slotWords = new HashSet<string>(StringArray(stamp, "legacyWords"), StringComparer.Ordinal);
        var families = new HashSet<string>(StringComparer.Ordinal);
        if (legacy is { } names)
        {
            if (names.TryGetProperty("slots", out var legacySlots) && legacySlots.ValueKind == JsonValueKind.Object)
            {
                foreach (var slot in legacySlots.EnumerateObject().Where(slot => slot.Value.ValueKind == JsonValueKind.Array))
                {
                    slotWords.UnionWith(slot.Value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!));
                }
            }

            families.UnionWith(StringArray(names, "family"));
        }

        if (stamp.TryGetProperty("family", out var currentFamily) && currentFamily.ValueKind == JsonValueKind.String)
        {
            families.Remove(currentFamily.GetString()!);
        }

        var rules = new List<Rule>();
        var bareWords = slotWords.Where(word => !currentWords.Contains(word)).OrderBy(word => word, StringComparer.Ordinal).ToList();
        foreach (var word in bareWords)
        {
            var lower = word.ToLowerInvariant();
            var upper = word.ToUpperInvariant();
            rules.Add(new Rule("pascal", word, new Regex(Regex.Escape(word) + "(?![a-z])", RegexOptions.CultureInvariant), word, CheckIdentifier: true));
            rules.Add(new Rule("upper", upper, new Regex("(?<![A-Z])" + Regex.Escape(upper) + "(?![A-Z])", RegexOptions.CultureInvariant), word, CheckIdentifier: true));
            rules.Add(new Rule("glued", word, new Regex(GluedPattern(word), RegexOptions.CultureInvariant), word, CheckIdentifier: true));
            rules.Add(new Rule("lower-path", lower, new Regex(LowerWordPattern(lower), RegexOptions.CultureInvariant), word, CheckIdentifier: true));
            rules.Add(new Rule("lower-standalone", lower, new Regex(Boundary + Regex.Escape(lower) + "(?![A-Za-z])", RegexOptions.CultureInvariant), word, CheckIdentifier: true, CodeOnly: true, Verb: true));
            rules.Add(new Rule("lower-glued", lower, new Regex(Boundary + Regex.Escape(lower) + "(?=[a-z])" + VerbEndingExemption, RegexOptions.CultureInvariant), word, CheckIdentifier: true, Verb: true));
            var lowerCamel = char.ToLowerInvariant(word[0]) + word[1..];
            rules.Add(new Rule("lower-camel", lowerCamel, new Regex("(?<![A-Za-z0-9])" + Regex.Escape(lowerCamel) + "(?=[A-Z])", RegexOptions.CultureInvariant), word, CheckIdentifier: true));
        }

        var compoundWords = slotWords.Union(currentWords).OrderBy(word => word, StringComparer.Ordinal).ToList();
        foreach (var family in families.OrderBy(family => family, StringComparer.Ordinal))
        {
            var familyLower = family.ToLowerInvariant();
            var familyUpper = family.ToUpperInvariant();
            var familyCamel = char.ToLowerInvariant(family[0]) + family[1..];
            foreach (var word in compoundWords)
            {
                var camelForm = familyCamel + word;
                rules.Add(new Rule("compound", camelForm, new Regex("(?<![A-Za-z0-9])" + Regex.Escape(camelForm) + "(?![a-z])", RegexOptions.CultureInvariant), word, CheckIdentifier: true, WordAtEnd: true));
                var lower = word.ToLowerInvariant();
                var upper = word.ToUpperInvariant();
                var forms = new[]
                {
                    family + "." + word,
                    family + word,
                    family + " " + word,
                    familyLower + "-" + lower,
                    familyLower + "_" + lower,
                    familyUpper + "_" + upper,
                    familyLower + "." + lower,
                    "@" + familyLower + "/" + lower,
                }
                .Concat(EscapedDashDot.Select(separator => familyLower + separator + lower))
                .Concat(EscapedSlash.Select(separator => "@" + familyLower + separator + lower))
                .Concat(EscapedDot.Select(separator => family + separator + word))
                .ToArray();
                foreach (var form in forms)
                {
                    var tail = form.Any(char.IsUpper) && form.All(character => !char.IsLower(character)) ? "(?![A-Z])" : "(?![a-z])";
                    rules.Add(new Rule("compound", form, new Regex(Regex.Escape(form) + tail, RegexOptions.CultureInvariant), word, CheckIdentifier: true, WordAtEnd: true));
                }
            }
        }

        var vendorIds = new HashSet<string>(StringComparer.Ordinal);
        if (stamp.TryGetProperty("identifierPrefix", out var vendorPrefixElement) && vendorPrefixElement.ValueKind == JsonValueKind.String && vendorPrefixElement.GetString() is { Length: > 0 } vendorPrefix)
        {
            foreach (var word in slotWords.Union(currentWords))
            {
                vendorIds.Add(vendorPrefix + "." + word.ToLowerInvariant());
            }
        }

        if (legacy is { } legacyDocument && legacyDocument.TryGetProperty("identifiers", out var legacyIds) && legacyIds.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in legacyIds.EnumerateObject().Where(entry => entry.Value.ValueKind == JsonValueKind.Array))
            {
                vendorIds.UnionWith(entry.Value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!));
            }
        }

        if (stamp.TryGetProperty("identifiers", out var currentIds) && currentIds.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in currentIds.EnumerateObject().Where(entry => entry.Value.ValueKind == JsonValueKind.String))
            {
                vendorIds.Remove(entry.Value.GetString()!);
            }
        }

        foreach (var vendorId in vendorIds.OrderBy(id => id, StringComparer.Ordinal))
        {
            rules.Add(new Rule("vendor-id", vendorId, new Regex("(?<![A-Za-z0-9_.-])" + Regex.Escape(vendorId) + "(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant), null, CheckIdentifier: false));
        }

        var oldHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var currentHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (stamp.TryGetProperty("hosts", out var stampHosts) && stampHosts.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in stampHosts.EnumerateArray())
            {
                if (entry.TryGetProperty("old", out var oldHost) && oldHost.ValueKind == JsonValueKind.String)
                {
                    oldHosts.Add(oldHost.GetString()!);
                }

                if (entry.TryGetProperty("new", out var newHost) && newHost.ValueKind == JsonValueKind.String)
                {
                    currentHosts.Add(newHost.GetString()!);
                }
            }
        }

        if (legacy is { } legacyHostDocument)
        {
            oldHosts.UnionWith(StringArray(legacyHostDocument, "hosts"));
        }

        oldHosts.ExceptWith(currentHosts);
        foreach (var host in oldHosts.OrderBy(host => host, StringComparer.Ordinal))
        {
            rules.Add(new Rule("host", host, new Regex(HostPattern(host), RegexOptions.CultureInvariant | RegexOptions.IgnoreCase), null, CheckIdentifier: false, BeforeFrozen: true));
        }

        foreach (var retired in StringArray(stamp, "retired"))
        {
            foreach (var form in new[] { retired, retired.ToLowerInvariant(), retired.ToUpperInvariant() }.Distinct())
            {
                var retiredPattern = form == retired ? Regex.Escape(form) + "(?![a-z])" : "(?<![A-Za-z])" + Regex.Escape(form) + "(?![A-Za-z])";
                rules.Add(new Rule("retired", form, new Regex(retiredPattern, RegexOptions.CultureInvariant), null, CheckIdentifier: false));
            }
        }

        return rules;
    }

    private static List<(string Word, ConceptRules Rules)> ReadConceptEntries()
    {
        var result = new List<(string, ConceptRules)>();
        using var document = ReadJson(ConceptWordsFile);
        if (document is null || !document.RootElement.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            if (!entry.TryGetProperty("word", out var word) || word.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            result.Add((
                word.GetString()!,
                new ConceptRules(
                    new HashSet<string>(StringArray(entry, "identifiers"), StringComparer.Ordinal),
                    StringArray(entry, "identifierPatterns").Select(pattern => new Regex(pattern, RegexOptions.CultureInvariant)).ToList(),
                    StringArray(entry, "phrases"),
                    StringArray(entry, "linePatterns").Select(pattern => new Regex(pattern, RegexOptions.CultureInvariant)).ToList(),
                    StringArray(entry, "verbContexts").Select(pattern => new Regex(pattern, RegexOptions.CultureInvariant)).ToList())));
        }

        return result;
    }

    private static ConceptRules ConceptFor(List<(string Word, ConceptRules Rules)> entries, string word)
    {
        var matching = entries.Where(entry => string.Equals(entry.Word, word, StringComparison.OrdinalIgnoreCase)).Select(entry => entry.Rules).ToList();
        if (matching.Count == 0)
        {
            return EmptyConcept;
        }

        return new ConceptRules(
            new HashSet<string>(matching.SelectMany(rules => rules.Identifiers), StringComparer.Ordinal),
            matching.SelectMany(rules => rules.IdentifierPatterns).ToList(),
            matching.SelectMany(rules => rules.Phrases).ToList(),
            matching.SelectMany(rules => rules.LinePatterns).ToList(),
            matching.SelectMany(rules => rules.VerbContexts).ToList());
    }

    private static KeepSet LoadKeep()
    {
        var entries = new List<KeepEntry>();
        var problems = new List<string>();
        using var document = ReadJson(KeepFile);
        if (document is null)
        {
            problems.Add("rename/keep.json is missing (copy templates/keep.json.example and review it once per repo)");
            return new KeepSet(entries, problems);
        }

        if (!document.RootElement.TryGetProperty("keep", out var keep) || keep.ValueKind != JsonValueKind.Array)
        {
            problems.Add("property 'keep' (array) is missing");
            return new KeepSet(entries, problems);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var position = 0;
        foreach (var item in keep.EnumerateArray())
        {
            position++;
            var id = TextOf(item, "id");
            var label = string.IsNullOrWhiteSpace(id) ? "entry #" + position : "entry '" + id + "'";
            if (string.IsNullOrWhiteSpace(id))
            {
                problems.Add(label + ": id is missing or empty");
            }
            else if (!ids.Add(id))
            {
                problems.Add(label + ": duplicate id");
            }

            var reason = TextOf(item, "reason");
            if (string.IsNullOrWhiteSpace(reason))
            {
                problems.Add(label + ": reason is missing or empty");
            }

            var paths = StringArray(item, "paths");
            var lineText = TextOf(item, "lineRegex");
            var tokenText = TextOf(item, "tokenRegex");
            if (paths.Count == 0 && lineText is null && tokenText is null)
            {
                problems.Add(label + ": needs at least one of paths, lineRegex, tokenRegex");
            }

            var lineRegex = TryCompile(lineText, label + ": lineRegex", problems);
            var tokenRegex = TryCompile(tokenText, label + ": tokenRegex", problems);
            entries.Add(new KeepEntry(id ?? string.Empty, reason ?? string.Empty, paths.Select(GlobToRegex).ToList(), lineRegex, tokenRegex));
        }

        return new KeepSet(entries, problems);
    }

    private static string? TextOf(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static Regex? TryCompile(string? pattern, string label, List<string> problems)
    {
        if (pattern is null)
        {
            return null;
        }

        try
        {
            return new Regex(pattern, RegexOptions.CultureInvariant);
        }
        catch (ArgumentException exception)
        {
            problems.Add(label + " does not compile: " + exception.Message);
            return null;
        }
    }

    private static Regex GlobToRegex(string glob)
    {
        var builder = new StringBuilder("^");
        for (var index = 0; index < glob.Length; index++)
        {
            var character = glob[index];
            if (character == '*')
            {
                if (index + 1 < glob.Length && glob[index + 1] == '*')
                {
                    index++;
                    if (index + 1 < glob.Length && glob[index + 1] == '/')
                    {
                        index++;
                        builder.Append("(?:.*/)?");
                    }
                    else
                    {
                        builder.Append(".*");
                    }
                }
                else
                {
                    builder.Append("[^/]*");
                }
            }
            else if (character == '?')
            {
                builder.Append("[^/]");
            }
            else
            {
                builder.Append(Regex.Escape(character.ToString()));
            }
        }

        builder.Append('$');
        return new Regex(builder.ToString(), RegexOptions.CultureInvariant);
    }

    private static List<string> ListRepoFiles()
    {
        var result = new List<string>();
        CollectFiles(new DirectoryInfo(RepoRoot.Value), result);
        return result;
    }

    private static void CollectFiles(DirectoryInfo directory, List<string> result)
    {
        foreach (var file in directory.EnumerateFiles())
        {
            result.Add(Path.GetRelativePath(RepoRoot.Value, file.FullName).Replace('\\', '/'));
        }

        foreach (var child in directory.EnumerateDirectories())
        {
            if (child.Attributes.HasFlag(FileAttributes.ReparsePoint)
                || SkippedFolders.Contains(child.Name, StringComparer.OrdinalIgnoreCase)
                || Directory.Exists(Path.Combine(child.FullName, ".git"))
                || File.Exists(Path.Combine(child.FullName, ".git")))
            {
                continue;
            }

            CollectFiles(child, result);
        }
    }

    private static List<string> ListScannedFiles()
    {
        var result = new List<string>();
        foreach (var relative in ListRepoFiles())
        {
            var segments = relative.Split('/');
            if (relative.StartsWith(RenameFolder + "/", StringComparison.Ordinal)
                || segments.Any(segment => SkippedFolders.Contains(segment, StringComparer.OrdinalIgnoreCase))
                || IgnoredPathPrefixes.Any(prefix => relative.StartsWith(prefix, StringComparison.Ordinal))
                || IgnoredFileSuffixes.Any(suffix => relative.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                || SkippedFileNames.Contains(segments[^1], StringComparer.OrdinalIgnoreCase)
                || segments[^1].EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var full = Path.Combine(RepoRoot.Value, relative);
            if (!File.Exists(full))
            {
                continue;
            }

            var info = new FileInfo(full);
            if (info.Length > MaxFileBytes || IsBinary(full))
            {
                continue;
            }

            result.Add(relative);
        }

        return result;
    }

    private static bool IsBinary(string path)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[BinaryProbeBytes];
        var read = stream.Read(buffer, 0, buffer.Length);
        return buffer.AsSpan(0, read).Contains((byte)0);
    }

    private static string MaskLiterals(string line, IEnumerable<string> literals)
    {
        var characters = line.ToCharArray();
        foreach (var literal in literals.Where(literal => literal.Length > 0))
        {
            var start = 0;
            while ((start = line.IndexOf(literal, start, StringComparison.Ordinal)) >= 0)
            {
                Array.Fill(characters, ' ', start, literal.Length);
                start += literal.Length;
            }
        }

        return new string(characters);
    }

    private static string MaskRegexes(string line, IEnumerable<Regex> regexes)
    {
        var characters = line.ToCharArray();
        foreach (var regex in regexes)
        {
            foreach (Match match in regex.Matches(line))
            {
                if (match.Length > 0)
                {
                    Array.Fill(characters, ' ', match.Index, match.Length);
                }
            }
        }

        return new string(characters);
    }

    private static string EnclosingIdentifier(string line, int index, int length)
    {
        var start = index;
        while (start > 0 && IsIdentifierCharacter(line[start - 1]))
        {
            start--;
        }

        if (start > 0 && start < index && line[start - 1] == '\\' && "nrtbf".Contains(line[start]))
        {
            start++;
        }

        var end = index + length;
        while (end < line.Length && IsIdentifierCharacter(line[end]))
        {
            end++;
        }

        return line.Substring(start, end - start);
    }

    private static bool IsIdentifierCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character == '_';

    private static string Describe(string path, int line, string token, string text)
    {
        var excerpt = text.Trim();
        if (excerpt.Length > MaxLineExcerpt)
        {
            excerpt = excerpt[..MaxLineExcerpt] + "...";
        }

        return path + ":" + line + "  [" + token + "]  " + excerpt;
    }

    private static void FailWithList(string message, List<string> entries)
    {
        if (entries.Count == 0)
        {
            return;
        }

        var shown = entries.Take(MaxReportedLines).ToList();
        var more = entries.Count > shown.Count ? Environment.NewLine + "... and " + (entries.Count - shown.Count) + " more" : string.Empty;
        Assert.Fail(message + Environment.NewLine + string.Join(Environment.NewLine, shown) + more);
    }
}

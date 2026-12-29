using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Polyfill.Contract;

namespace Polyfill.Report
{
    /// <summary>
    /// The one text file a player hands over: the errors with their full text, what Polyfill found and the mod
    /// list. It is written locally and put on the clipboard; nothing is uploaded.
    /// </summary>
    internal static class PlayerReport
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // The summary names this many mods, the rest is in the errors below.
        private const int SummaryMods = 8;
        private const int LineCap = 100;

        private static readonly Regex ExceptionName = new(@"\b(?:\w+\.)*(\w+Exception)\b", RegexOptions.CultureInvariant);

        /// <summary>
        /// "Create report": write the file, copy it, show it. Returns the sentence the player reads.
        /// A null <paramref name="only"/> covers every mod, otherwise its errors and findings only.
        /// </summary>
        internal static string Create(ModReport only, out bool written)
        {
            string path = Write(only);
            written = path != null;
            if (path == null) return "The report could not be written, see the MelonLoader log.";

            bool copied = FileClipboard.Copy(path);
            if (copied) Core.Log.Msg("[report] report file is on the clipboard.");
            bool opened = ShowInFolder(path);
            return copied ? "Report copied. Paste it in Discord with Ctrl+V."
                 : opened ? "The report file is in the open folder. Drag it into Discord."
                 : "The report is in UserData/Polyfill in the game folder.";
        }

        /// <summary>Write the report file. Null when that failed, which is logged.</summary>
        internal static string Write(ModReport only)
        {
            try
            {
                Redactor.NotePlayers();
                Journal.Save();
                string path = PolyfillPaths.Report(MelonLoader.Utils.MelonEnvironment.UserDataDirectory);
                if (only != null)
                    path = Path.Combine(Path.GetDirectoryName(path), "polyfill-report-" + FileName(only.Display) + ".txt");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, Build(only), Encoding.UTF8);
                Core.Log.Msg("[report] report written: " + path);
                return path;
            }
            catch (Exception e)
            {
                Core.Log.Error("[report] the report could not be written: " + e);
                return null;
            }
        }

        /// <summary>
        /// Snitch's report measures and lists the mods itself, so it gets only what Polyfill alone knows: the errors
        /// and what is missing. Asked for when a player creates that report, never before.
        /// </summary>
        internal static void OfferToSnitch()
        {
#if SNITCH_API
            Snitch.Api.Profiler.RegisterReport("Polyfill", ForSnitch, "Errors and missing game parts, from Polyfill");
#endif
        }

        private static string ForSnitch()
        {
            Redactor.NotePlayers();
            var text = new StringBuilder(16384);
            text.AppendLine("Polyfill " + DooDesch.ModVersion.Current);
            Errors(text, "Errors this session", Journal.Current(), "### ");
            if (Journal.Dropped > 0) text.AppendLine().AppendLine($"{Journal.Dropped} more error(s) did not fit.");
            Errors(text, "Errors last session", Journal.Previous(), "### ");
            Found(text, null, "### ");
            return text.ToString();
        }

        private static string FileName(string name)
        {
            var safe = new StringBuilder();
            foreach (char c in name) safe.Append(char.IsLetterOrDigit(c) || c == '-' || c == '.' ? c : '-');
            return safe.ToString();
        }

        private static bool ShowInFolder(string path)
        {
            // One Explorer call with the argument in a local: mod scanners rate a start inside a catch block or a
            // shell-executed path as suspicious.
            try
            {
                string select = "/select,\"" + path + "\"";
                System.Diagnostics.Process.Start("explorer.exe", select);
                Core.Log.Msg("[report] report folder opened.");
                return true;
            }
            catch (Exception e)
            {
                Core.Log.Error("[report] the report folder could not be opened: " + e.Message);
                return false;
            }
        }

        /// <summary>The mod itself threw it, or one of its frames is on the stack.</summary>
        private static bool Belongs(Journal.Entry entry, ModReport mod)
            => entry.Owner == mod.Display || Journal.InStack(entry.Text, mod);

        private static List<Journal.Entry> Of(List<Journal.Entry> all, ModReport only)
        {
            if (only == null) return all;
            var mine = new List<Journal.Entry>();
            foreach (var entry in all) if (Belongs(entry, only)) mine.Add(entry);
            return mine;
        }

        private static string Build(ModReport only)
        {
            var mods = ReportReader.PlayerMods;
            var current = Of(Journal.Current(), only);
            var previous = Of(Journal.Previous(), only);
            int clean = 0, adaptable = 0, blocked = 0;
            foreach (var mod in mods)
                switch (mod.Verdict)
                { case "clean": clean++; break; case "adaptable": adaptable++; break; default: blocked++; break; }

            var text = new StringBuilder(16384);
            text.AppendLine("Polyfill report" + (only == null ? "" : " for " + only.Display + " " + only.Version));
            text.AppendLine("===============");

            Head(text, "Summary");
            Summary(text, mods, only, current, previous);
            text.AppendLine($"- {mods.Count} mods: {clean} need nothing, {adaptable} repaired, {blocked} might work");
            if (only != null)
                text.AppendLine("- Covers errors and findings of " + only.Display + ", and the whole mod list");

            Head(text, "Game");
            text.AppendLine("Created      " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", Inv));
            text.AppendLine("Schedule I   " + ReportReader.GameVersion);
            text.AppendLine("Polyfill     " + DooDesch.ModVersion.Current);
            text.AppendLine("MelonLoader  " + Read("MelonLoader version", () => MelonLoader.Properties.BuildInfo.Version));
            text.AppendLine("System       " + Read("operating system", () => UnityEngine.SystemInfo.operatingSystem));
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Main")
                text.AppendLine("Mode         " + Read("co-op state", Mode));

            Errors(text, "Errors this session", current);
            if (only == null && Journal.Dropped > 0)
                text.AppendLine().AppendLine($"{Journal.Dropped} more error(s) did not fit.");

            Found(text, only);

            Errors(text, "Errors last session", previous);

            Head(text, "Mods");
            text.AppendLine("| name | version | author | type | file | Polyfill |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (var mod in mods)
                text.AppendLine($"| {Cell(mod.Display)} | {Cell(mod.Version)} | {Cell(mod.Author)} | {Type(mod)} | "
                              + $"{Cell(Path.GetFileName(mod.Path ?? ""))} | {mod.Verdict} |");
            return text.ToString();
        }

        private static string Cell(string value) => (value ?? "").Replace('|', '/').Replace('\n', ' ').Replace("\r", "");

        private static string Type(ModReport mod)
            => string.Equals(Path.GetFileName(Path.GetDirectoryName(mod.Path ?? "")), "Plugins", StringComparison.OrdinalIgnoreCase)
                ? "plugin" : "mod";

        private static string Mode()
        {
            var lobby = Il2CppScheduleOne.DevUtilities.PersistentSingleton<Il2CppScheduleOne.Networking.Lobby>.Instance;
            if (lobby == null || !lobby.IsInLobby || lobby.PlayerCount <= 1) return "solo";
            return $"co-op, {(lobby.IsHost ? "host" : "guest")}, {lobby.PlayerCount} players";
        }

        /// <summary>The errors of one mod, or of the game or MelonLoader, which have no <see cref="Mod"/>.</summary>
        private sealed class Group
        {
            internal string Name;
            internal ModReport Mod;
            internal int Times;
            internal readonly List<Journal.Entry> Entries = new();
        }

        /// <summary>By mod, the most errors first; the game and MelonLoader after every mod.</summary>
        private static List<Group> Grouped(List<Journal.Entry> entries)
        {
            var groups = new List<Group>();
            foreach (var entry in entries)
            {
                var group = groups.Find(g => g.Name == entry.Owner);
                if (group == null)
                {
                    group = new Group { Name = entry.Owner };
                    foreach (var mod in ReportReader.Mods)
                        if (mod.Display == entry.Owner) { group.Mod = mod; break; }
                    groups.Add(group);
                }
                group.Entries.Add(entry);
                group.Times += entry.Count;
            }
            groups.Sort((a, b) => Last(a) != Last(b) ? Last(a).CompareTo(Last(b)) : b.Times.CompareTo(a.Times));
            return groups;

            static bool Last(Group g) => g.Name == Journal.Game || g.Name == "MelonLoader";
        }

        private static void Summary(StringBuilder text, List<ModReport> mods, ModReport only,
                                    List<Journal.Entry> current, List<Journal.Entry> previous)
        {
            var threw = Grouped(current);
            threw.RemoveAll(g => g.Name == Journal.Game || g.Name == "MelonLoader" || g.Name == "Polyfill");
            text.AppendLine($"- {threw.Count} of {mods.Count} mods threw errors this session");

            int lines = 0;
            foreach (var group in threw)
            {
                if (lines == SummaryMods) break;
                lines++;
                var top = group.Entries[0];
                foreach (var entry in group.Entries) if (entry.Count > top.Count) top = entry;

                var type = ExceptionName.Match(top.Text);
                string what = type.Success ? type.Groups[1].Value : top.Text.Split('\n')[0];
                if (what.Length > LineCap) what = what.Substring(0, LineCap);
                string frame = group.Mod == null ? null : FirstFrame(top.Text, group.Mod);
                text.AppendLine($"- {Title(group)}: {Redactor.Clean(what)} {top.Count}x" + (frame == null ? "" : ", first in " + frame));
            }

            foreach (var mod in mods)
            {
                if (lines >= SummaryMods) break;
                if (mod.Verdict != "blocked" || (only != null && mod.Display != only.Display)) continue;
                int gone = 0;
                foreach (var finding in mod.Findings)
                    if (!finding.Note && finding.Outcome != Outcome.Applied) gone++;
                if (gone == 0) continue;
                lines++;
                text.AppendLine($"- {mod.Display} {mod.Version}: asks for {gone} {(gone == 1 ? "thing" : "things")} "
                              + "this game version no longer has");
            }

            var before = Grouped(previous);
            before.RemoveAll(g => g.Name == Journal.Game || g.Name == "MelonLoader" || g.Name == "Polyfill");
            text.AppendLine(previous.Count == 0 ? "- Last session: no errors"
                          : $"- Last session: {before.Count} {(before.Count == 1 ? "mod" : "mods")} threw errors (see below)");
        }

        private static string Title(Group group)
            => group.Mod == null ? group.Name : $"{group.Mod.Display} {group.Mod.Version}";

        /// <summary>The topmost frame in the mod's own namespaces, without arguments; null when there is none.</summary>
        private static string FirstFrame(string stack, ModReport mod)
        {
            foreach (string line in stack.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal)) frame = frame.Substring(3);
                foreach (string space in mod.Namespaces)
                {
                    if (!frame.StartsWith(space + ".", StringComparison.Ordinal)) continue;
                    int end = frame.IndexOfAny(new[] { '(', ' ' });
                    return end < 0 ? frame : frame.Substring(0, end);
                }
            }
            return null;
        }

        private static void Found(StringBuilder text, ModReport only, string level = "## ")
        {
            Head(text, "What Polyfill found", level);
            int found = 0;
            foreach (var mod in ReportReader.PlayerMods)
            {
                if (only != null ? mod.Display != only.Display : mod.Verdict == "clean") continue;
                found++;
                var one = new StringBuilder();
                Findings(one, mod);
                text.Append(Redactor.Clean(one.ToString()));
            }
            if (found == 0) text.AppendLine("Nothing.");
        }

        private static void Head(StringBuilder text, string title, string level = "## ")
        {
            text.AppendLine();
            text.AppendLine(level + title);
            text.AppendLine();
        }

        private static void Errors(StringBuilder text, string title, List<Journal.Entry> entries, string level = "## ")
        {
            Head(text, title, level);
            if (entries.Count == 0) { text.AppendLine("None."); return; }
            foreach (var group in Grouped(entries))
            {
                string author = group.Mod == null || string.IsNullOrEmpty(group.Mod.Author) ? "" : " by " + group.Mod.Author;
                text.AppendLine("#" + level + Title(group) + author);
                text.AppendLine();
                foreach (var entry in group.Entries)
                {
                    text.Append("--- x").Append(entry.Count).Append("   ")
                        .Append(entry.First.ToString("yyyy-MM-dd HH:mm:ss", Inv));
                    if (entry.Count > 1) text.Append(" to ").Append(entry.Last.ToString("HH:mm:ss", Inv));
                    text.AppendLine();
                    text.AppendLine(Redactor.Clean(entry.Text));
                    text.AppendLine();
                }
            }
        }

        private static void Findings(StringBuilder text, ModReport mod)
        {
            text.AppendLine($"{mod.Display}  {mod.Version}  [{mod.Verdict}]");
            text.AppendLine($"  {mod.TypeRefs} type refs, {mod.MemberRefs} member refs, "
                          + $"{mod.HarmonyTargetsChecked} Harmony targets checked");
            if (mod.RepairedBy.Count > 0)
                text.AppendLine("  repaired by Polyfill fix " + string.Join(", ", mod.RepairedBy));

            Section(text, mod, "REPAIRED - Polyfill put these back", f => f.Outcome == Outcome.Applied);
            // What Polyfill had a candidate for and did not trust: the part a mod author needs most.
            Section(text, mod, "REFUSED - there was a candidate and Polyfill did not trust it",
                    f => f.Outcome == Outcome.Refused);
            Section(text, mod, "MATCHED - a candidate, not yet applied",
                    f => f.Fixable && f.Outcome != Outcome.Applied && f.Outcome != Outcome.Refused);
            Section(text, mod, "MISSING - nothing to point at", f => !f.Fixable && f.Outcome != Outcome.Refused);
            text.AppendLine();
        }

        private static void Section(StringBuilder text, ModReport mod, string title, Func<Finding, bool> wanted)
        {
            var lines = new List<Finding>();
            foreach (var finding in mod.Findings)
                if (wanted(finding)) lines.Add(finding);
            if (lines.Count == 0) return;

            text.AppendLine("  " + title);
            foreach (var finding in lines)
            {
                text.AppendLine($"    {finding.Kind}  {finding.Symbol}");

                // What was put back says everything the candidate said, so one of the two is printed.
                if (finding.Outcome == Outcome.Applied)
                    text.AppendLine("        -> " + (!string.IsNullOrEmpty(finding.OutcomeDetail) ? finding.OutcomeDetail : finding.Hint));
                else if (finding.Outcome == Outcome.Refused)
                {
                    if (!string.IsNullOrEmpty(finding.Hint)) text.AppendLine($"        candidate  {finding.Hint}");
                    text.AppendLine($"        refused    {finding.OutcomeDetail}");
                }
                else if (!string.IsNullOrEmpty(finding.Hint)) text.AppendLine($"        -> {finding.Hint}");
                else text.AppendLine($"        {finding.Reason}");
                if (!string.IsNullOrEmpty(finding.Site)) text.AppendLine($"        at {finding.Site}");
            }
        }

        private static string Read(string what, Func<string> read)
        {
            try { return read(); }
            catch (Exception e)
            {
                Core.Log.Warning($"[report] the {what} could not be read: {e.Message}");
                return "unknown";
            }
        }
    }
}

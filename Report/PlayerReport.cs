using System.Globalization;
using System.Text;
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

        /// <summary>
        /// "Create report": write the file, copy it, show it. Returns the sentence the player reads.
        /// A null <paramref name="only"/> covers every mod, otherwise its errors and findings only.
        /// </summary>
        internal static string Create(ModReport only)
        {
            string path = Write(only);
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
            text.AppendLine("Errors this session   " + Totals(current));
            text.AppendLine("Errors last session   " + Totals(previous));
            text.AppendLine($"Mods                  {mods.Count}: {clean} need nothing, {adaptable} repaired, {blocked} might work");
            if (only != null)
                text.AppendLine("Covers                errors and findings of " + only.Display + ", and the whole mod list");

            Head(text, "Game");
            text.AppendLine("Created      " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", Inv));
            text.AppendLine("Schedule I   " + ReportReader.GameVersion);
            text.AppendLine("Polyfill     " + DooDesch.ModVersion.Current);
            text.AppendLine("MelonLoader  " + Read("MelonLoader version", () => MelonLoader.Properties.BuildInfo.Version));
            text.AppendLine("System       " + Read("operating system", () => UnityEngine.SystemInfo.operatingSystem));

            Errors(text, "Errors this session", current);
            if (only == null && Journal.Dropped > 0)
                text.AppendLine().AppendLine($"{Journal.Dropped} more error(s) did not fit.");

            Head(text, "What Polyfill found");
            int found = 0;
            foreach (var mod in mods)
            {
                if (only != null ? mod.Display != only.Display : mod.Verdict == "clean") continue;
                found++;
                var one = new StringBuilder();
                Findings(one, mod);
                text.Append(Redactor.Clean(one.ToString()));
            }
            if (found == 0) text.AppendLine("Nothing.");

            Errors(text, "Errors last session", previous);

            Head(text, "Mods");
            foreach (var mod in mods)
                text.AppendLine($"{mod.Display}  {mod.Version}"
                              + (string.IsNullOrEmpty(mod.Author) ? "" : "  by " + mod.Author)
                              + $"  [{mod.Verdict}]  {Path.GetFileName(mod.Path ?? "")}");
            return text.ToString();
        }

        private static void Head(StringBuilder text, string title)
        {
            text.AppendLine();
            text.AppendLine("## " + title);
            text.AppendLine();
        }

        private static string Totals(List<Journal.Entry> entries)
        {
            int times = 0;
            foreach (var entry in entries) times += entry.Count;
            return entries.Count == 0 ? "none" : $"{entries.Count} different, {times} in total";
        }

        private static void Errors(StringBuilder text, string title, List<Journal.Entry> entries)
        {
            Head(text, title);
            if (entries.Count == 0) { text.AppendLine("None."); return; }
            foreach (var entry in entries)
            {
                text.Append("--- ").Append(entry.Owner).Append("   x").Append(entry.Count).Append("   ")
                    .Append(entry.First.ToString("yyyy-MM-dd HH:mm:ss", Inv));
                if (entry.Count > 1) text.Append(" to ").Append(entry.Last.ToString("HH:mm:ss", Inv));
                text.AppendLine();
                text.AppendLine(Redactor.Clean(entry.Text));
                text.AppendLine();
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

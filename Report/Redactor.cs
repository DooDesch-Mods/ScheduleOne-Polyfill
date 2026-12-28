using System.Text.RegularExpressions;

namespace Polyfill.Report
{
    /// <summary>
    /// Takes personal data out of a report a player hands to strangers. Error messages are written by other
    /// mods and can carry any text, so the finished text is cleaned: folders of a path, Steam ids, the Windows
    /// user, the PC name and player names.
    /// </summary>
    internal static class Redactor
    {
        private const RegexOptions Flags = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

        // The user folder first, because a user name can contain spaces, which end a path for the second rule.
        private static readonly Regex UserFolder = new(@"(?:(?<![A-Z])[A-Z]:)?[\\/](?:Users|home)[\\/][^\\/|\r\n""':]+", Flags);
        // A drive letter stands alone, so the "s:/" of a web address is not one.
        private static readonly Regex Folders = new(@"(?:(?<![A-Z])[A-Z]:|<user>)[\\/](?:[^\\/|\r\n""<>:*?]+[\\/])*", Flags);
        private static readonly Regex SteamId = new(@"(?<!\d)7656119\d{10}(?!\d)", Flags);

        // "at Namespace.Type.Method(": a code identifier, even where a namespace equals a user or PC name.
        private static readonly Regex Frame = new(@"^\s*at [\w.`+<>\[\],]+\.[\w<>`\[\],]+\s*\(", Flags);

        // Kept for the rest of the session: an error from the world is still cleaned back in the main menu.
        private static readonly HashSet<string> Players = new(StringComparer.OrdinalIgnoreCase);
        private static bool _namesFailed;

        /// <summary>Remember who is playing. Main thread only.</summary>
        internal static void NotePlayers()
        {
            try
            {
                var players = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;
                for (int i = 0; players != null && i < players.Count; i++)
                    if (players[i] != null) Players.Add(players[i].PlayerName ?? "");
                string own = Il2CppSteamworks.SteamFriends.GetPersonaName();
                if (!string.IsNullOrEmpty(own)) Players.Add(own);
            }
            catch (Exception e)
            {
                if (!_namesFailed)
                    Core.Log.Msg("[report] player names cannot be read yet: " + e.Message);
                _namesFailed = true;
            }
        }

        internal static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = UserFolder.Replace(text, "<user>");
            text = Folders.Replace(text, "<path>/");
            text = SteamId.Replace(text, "<steam id>");
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                if (!Frame.IsMatch(lines[i])) lines[i] = Names(lines[i]);
            return string.Join("\n", lines);
        }

        private static string Names(string text)
        {
            text = Word(text, Environment.MachineName, "<pc>");
            text = Word(text, Environment.UserName, "<user>");
            text = Word(text, Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), "<user>");
            foreach (string player in Players) text = Word(text, player, "<player>");
            return text;
        }

        /// <summary>Replaces a whole word. Names under three characters stay, they would hit ordinary text.</summary>
        private static string Word(string text, string word, string with)
        {
            if (word == null || word.Trim().Length < 3) return text;
            return Regex.Replace(text, @"(?<!\w)" + Regex.Escape(word.Trim()) + @"(?!\w)", with, Flags);
        }
    }
}

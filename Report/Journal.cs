using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MelonLoader;

namespace Polyfill.Report
{
    /// <summary>
    /// Every distinct error of this session with its full text, for the report a player hands over.
    /// </summary>
    /// <remarks>
    /// <see cref="Watch"/> drops messages because what it keeps is sent to the compatibility list. This keeps
    /// them, and nothing here is ever sent: it goes into the report file and into a small file under
    /// UserData/Polyfill, so the errors of a session that crashed are still there on the next start.
    /// </remarks>
    internal static class Journal
    {
        internal sealed class Entry
        {
            internal string Owner;      // the melon, a mod known by its namespace, or "game"
            internal string Text;       // message and stack, as logged
            internal int Count = 1;
            internal DateTime First, Last;
        }

        internal const string Game = "game";

        private const string CurrentFile = "errors.txt", PreviousFile = "errors-previous.txt";
        private const string Head = "=== ";
        private const string Format = "yyyy-MM-dd HH:mm:ss";

        // A loop that throws a new message every frame must not grow the file or push other mods out.
        private const int DistinctCap = 150, PerOwnerCap = 25, TextCap = 4000;
        private const double SaveEverySeconds = 5.0;
        private static readonly TimeSpan BurstWindow = TimeSpan.FromMilliseconds(250);

        // An exception type or "Exception: ...". The bare word alone is prose.
        private static readonly Regex Thrown = new(@"\wException\b|\bException:", RegexOptions.CultureInvariant);
        private static readonly Regex Digits = new(@"\d+", RegexOptions.CultureInvariant);
        private static readonly object Gate = new();
        private static readonly Dictionary<string, Entry> Seen = new(StringComparer.Ordinal);
        private static readonly List<Entry> Order = new();

        private static Entry _burst;
        private static int _dropped;
        private static bool _dirty, _started, _saveFailed, _attachedUnity;
        private static DateTime _saved;
        private static UnityEngine.Application.LogCallback _unity;

        /// <summary>Errors that did not fit under the caps.</summary>
        internal static int Dropped { get { lock (Gate) return _dropped; } }

        private static string Folder
            => Contract.PolyfillPaths.Folder(MelonLoader.Utils.MelonEnvironment.UserDataDirectory);

        /// <summary>Keep the last session's file and listen to MelonLoader. Before the other mods initialise.</summary>
        internal static void Start()
        {
            if (_started) return;
            _started = true;
            try
            {
                Directory.CreateDirectory(Folder);
                string current = Path.Combine(Folder, CurrentFile), previous = Path.Combine(Folder, PreviousFile);
                if (File.Exists(current)) File.Move(current, previous, true);
                else if (File.Exists(previous)) File.Delete(previous);
            }
            catch (Exception e)
            {
                Core.Log.Warning("[report] the last session's errors could not be kept: " + e.Message);
            }

            MelonLogger.ErrorCallbackHandler += OnError;
            MelonLogger.WarningCallbackHandler += OnWarning;
            _dirty = true;
        }

        /// <summary>Unity's log, for what MelonLoader does not catch: coroutines and events the game invokes.</summary>
        internal static void AttachUnity()
        {
            if (_attachedUnity) return;
            _attachedUnity = true;
            try
            {
                _unity = new Action<string, string, UnityEngine.LogType>(OnUnity);
                UnityEngine.Application.add_logMessageReceived(_unity);
            }
            catch (Exception e)
            {
                Core.Log.Warning("[report] Unity's log could not be read, so the report holds MelonLoader's errors only: "
                               + e.Message);
            }
        }

        private static void OnError(string melon, string text) => Add(Name(melon), text, false);

        private static void OnWarning(string melon, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                // A warning is an error only with an exception or a stack in it. The lines a mod prints right
                // after one, in the same burst, belong to it.
                bool continues;
                lock (Gate)
                    continues = _burst != null && _burst.Owner == Name(melon) && DateTime.Now - _burst.Last <= BurstWindow;
                if (continues) Append(text);
                else if (Thrown.IsMatch(text) || HasFrame(text)) Add(Name(melon), text, true);
            }
            catch { }                                   // a log handler that throws would log itself forever
        }

        private static void OnUnity(string message, string stackTrace, UnityEngine.LogType type)
        {
            if (type != UnityEngine.LogType.Exception && type != UnityEngine.LogType.Error) return;
            try
            {
                string text = string.IsNullOrEmpty(stackTrace) ? message : message + "\n" + stackTrace.TrimEnd();
                Add(Owner(text), text, false);
            }
            catch { }                                   // see OnWarning
        }

        private static string Name(string melon) => string.IsNullOrWhiteSpace(melon) ? "MelonLoader" : melon.Trim();

        private static string Owner(string text)
        {
            if (!ReportReader.Loaded) return Game;
            foreach (var mod in ReportReader.Mods)
                if (InStack(text, mod)) return mod.Display;
            return Game;
        }

        /// <summary>Does a frame of this text lie in one of the mod's namespaces.</summary>
        internal static bool InStack(string text, Contract.ModReport mod)
        {
            foreach (string line in text.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal)) frame = frame.Substring(3);
                foreach (string space in mod.Namespaces)
                    if (frame.StartsWith(space + ".", StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool HasFrame(string text)
        {
            foreach (string line in text.Split('\n'))
            {
                string frame = line.Trim();
                if (frame.StartsWith("at ", StringComparison.Ordinal) && frame.IndexOf('(') > 3) return true;
            }
            return false;
        }

        private static void Add(string owner, string text, bool burst)
        {
            if (string.IsNullOrEmpty(text)) return;
            text = Cap(text.Replace("\r", "").TrimEnd());
            var now = DateTime.Now;
            lock (Gate)
            {
                _burst = null;
                // Numbers differ between two throws of one fault: ids, positions, addresses.
                int second = text.IndexOf('\n');
                second = second < 0 ? -1 : text.IndexOf('\n', second + 1);
                string key = owner + "\n" + Digits.Replace(second < 0 ? text : text.Substring(0, second), "#");
                if (Seen.TryGetValue(key, out var known))
                {
                    known.Count++;
                    known.Last = now;
                    _dirty = true;
                    return;
                }

                int ofOwner = 0;
                foreach (var one in Order) if (one.Owner == owner) ofOwner++;
                if (Order.Count >= DistinctCap || ofOwner >= PerOwnerCap) { _dropped++; _dirty = true; return; }

                var entry = new Entry { Owner = owner, Text = text, First = now, Last = now };
                Seen[key] = entry;
                Order.Add(entry);
                if (burst) _burst = entry;
                _dirty = true;
            }
        }

        private static void Append(string text)
        {
            lock (Gate)
            {
                if (_burst == null) return;
                _burst.Last = DateTime.Now;
                if (!_burst.Text.Contains(text.Replace("\r", "").TrimEnd(), StringComparison.Ordinal))
                    _burst.Text = Cap(_burst.Text + "\n" + text.Replace("\r", "").TrimEnd());
                _dirty = true;
            }
        }

        private static string Cap(string text)
            => text.Length <= TextCap ? text : text.Substring(0, TextCap) + "\n(cut)";

        /// <summary>This session's errors, oldest first.</summary>
        internal static List<Entry> Current()
        {
            lock (Gate)
            {
                var copy = new List<Entry>();
                foreach (var e in Order)
                    copy.Add(new Entry { Owner = e.Owner, Text = e.Text, Count = e.Count, First = e.First, Last = e.Last });
                return copy;
            }
        }

        /// <summary>The errors of the session before this one, empty when there is no file.</summary>
        internal static List<Entry> Previous()
        {
            var entries = new List<Entry>();
            try
            {
                string path = Path.Combine(Folder, PreviousFile);
                if (!File.Exists(path)) return entries;
                Entry entry = null;
                var text = new StringBuilder();
                foreach (string line in File.ReadAllLines(path))
                {
                    if (line.StartsWith(Head, StringComparison.Ordinal))
                    {
                        Close();
                        var parts = line.Substring(Head.Length).Split('|', 4);
                        if (parts.Length == 4 && int.TryParse(parts[0], out int count)
                            && DateTime.TryParseExact(parts[1], Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var first)
                            && DateTime.TryParseExact(parts[2], Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var last))
                            entry = new Entry { Count = count, First = first, Last = last, Owner = parts[3] };
                    }
                    else if (entry != null) text.Append(line).Append('\n');
                }
                Close();

                void Close()
                {
                    if (entry != null) { entry.Text = text.ToString().TrimEnd(); entries.Add(entry); }
                    entry = null;
                    text.Clear();
                }
            }
            catch (Exception e)
            {
                Core.Log.Warning("[report] the last session's errors could not be read: " + e.Message);
            }
            return entries;
        }

        /// <summary>Write the file when something changed, at most every few seconds.</summary>
        internal static void OnUpdate()
        {
            if (!_dirty || (DateTime.UtcNow - _saved).TotalSeconds < SaveEverySeconds) return;
            Save();
        }

        internal static void Save()
        {
            if (!_started) return;
            _saved = DateTime.UtcNow;
            _dirty = false;
            Redactor.NotePlayers();
            try
            {
                var file = new StringBuilder("errors of one session, kept for the report\n");
                foreach (var e in Current())
                    file.Append(Head).Append(e.Count).Append('|')
                        .Append(e.First.ToString(Format, CultureInfo.InvariantCulture)).Append('|')
                        .Append(e.Last.ToString(Format, CultureInfo.InvariantCulture)).Append('|')
                        .Append(e.Owner).Append('\n')
                        .Append(Redactor.Clean(e.Text)).Append('\n');
                File.WriteAllText(Path.Combine(Folder, CurrentFile), file.ToString());
                _saveFailed = false;
            }
            catch (Exception e)
            {
                // Once per run of failures, not every few seconds.
                if (!_saveFailed) Core.Log.Warning("[report] this session's errors could not be saved: " + e.Message);
                _saveFailed = true;
            }
        }
    }
}

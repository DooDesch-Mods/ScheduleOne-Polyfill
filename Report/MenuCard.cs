using System;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using static Polyfill.Report.CardParts;

namespace Polyfill.Report
{
    /// <summary>
    /// A short card in the main menu that says what Polyfill did with the installed mods.
    /// </summary>
    /// <remarks>
    /// It slides in once per session, counts up, pops a check mark with a chime and leaves again. A click on
    /// it opens the list of those mods; it takes no click outside its own shape. Everything is built from
    /// the report the plugin already wrote, so nothing is added to the game's start.
    /// </remarks>
    internal static class MenuCard
    {
        private const float Width = 460f, Height = 104f, Margin = 32f;
        // Clears the row of social links in the bottom right corner of the menu.
        private const float Bottom = 96f;
        private const float Delay = 1.5f, SlideIn = 0.45f, CountFrom = 0.25f, CountFor = 0.8f;
        private const float Hold = 7f, SlideOut = 0.35f;
        // How long it stays once the pointer has left it or the list has closed.
        private const float Linger = 2.5f;

        private static MelonPreferences_Entry<bool> _enabled;
        private static bool _waiting, _shown, _chimed;
        private static float _time;
        private static GameObject _root;
        private static RectTransform _card, _badge, _more;
        private static Image _panel, _moreMark;
        private static Hover _hover;
        private static TextMeshProUGUI _headline;
        private static AudioClip _chime;
        private static int _count;
        private static Func<int, string> _sentence;

        internal static void Declare()
        {
            try
            {
                var category = MelonPreferences.GetCategory("Polyfill")
                            ?? MelonPreferences.CreateCategory("Polyfill");
                _enabled = category.GetEntry<bool>("ShowMenuCard")
                        ?? category.CreateEntry("ShowMenuCard", true, "Show the main menu card");
            }
            catch (Exception e)
            {
                Core.Log.Warning("[card] the setting could not be declared, so the card stays on: " + e.Message);
            }
        }

        internal static void OnScene(string sceneName)
        {
            if (sceneName != "Menu")
            {
                _waiting = false;
                Destroy();
                ModListWindow.Destroy();
                return;
            }
            if (_shown || Contract.Headless.Yes()) return;
            if (_enabled != null && !_enabled.Value)
            {
                Core.Log.Msg("[card] switched off in the preferences.");
                return;
            }
            _waiting = true;
            _time = 0f;
        }

        /// <summary>Show it now, whatever was shown before. The console uses this.</summary>
        internal static void Replay()
        {
            Destroy();
            _waiting = true;
            _time = Delay;
        }

        internal static void OnUpdate()
        {
            if (!_waiting && _root == null) return;
            try
            {
                // The first frames after a scene load are long, so one step is capped.
                _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (_waiting)
                {
                    if (_time < Delay) return;
                    _waiting = false;
                    _shown = true;
                    Build();
                    _time = 0f;
                    return;
                }
                Animate();
            }
            catch (Exception e)
            {
                _waiting = false;
                Destroy();
                Core.Log.Warning("[card] the main menu card was dropped: " + e.Message);
            }
        }

        private static void Animate()
        {
            // Nobody loses the card from under their pointer, or while they read the list.
            if ((_hover.On || ModListWindow.IsOpen) && _time <= SlideIn + Hold)
                _time = Mathf.Min(_time, SlideIn + Hold - Linger);

            float x;
            if (_time < SlideIn) x = Mathf.LerpUnclamped(Width + Margin, -Margin, EaseOutBack(_time / SlideIn));
            else if (_time < SlideIn + Hold) x = -Margin;
            else
            {
                float t = (_time - SlideIn - Hold) / SlideOut;
                if (t >= 1f) { Destroy(); return; }
                x = Mathf.Lerp(-Margin, Width + Margin, t * t);
            }
            _card.anchoredPosition = new Vector2(x, Bottom);

            // It grows from its bottom right corner, so its edge never moves away from the pointer.
            _hover.Step();
            _card.localScale = Vector3.one * (1f + 0.02f * _hover.Level);
            _panel.color = Color.Lerp(Panel, PanelLit, _hover.Level);
            _moreMark.color = Color.Lerp(Quiet, Color.white, _hover.Level);
            _more.anchoredPosition = new Vector2(Width - 28f + 4f * _hover.Level, Height / 2f);

            float counted = Mathf.Clamp01((_time - CountFrom) / CountFor);
            _headline.text = _sentence(Mathf.RoundToInt(_count * (1f - (1f - counted) * (1f - counted))));

            float pop = Mathf.Clamp01((_time - CountFrom - CountFor) / 0.3f);
            _badge.localScale = Vector3.one * (pop <= 0f ? 0f : EaseOutBack(pop));
            if (pop > 0f && !_chimed)
            {
                _chimed = true;
                Chime();
            }
        }

        private static void Build()
        {
            var mods = ReportReader.PlayerMods;
            if (mods.Count == 0)
            {
                Core.Log.Msg("[card] no mods in the report, so there is nothing to show.");
                return;
            }

            int repaired = ReportReader.WithVerdict("adaptable").Count;
            int blocked = ReportReader.WithVerdict("blocked").Count;

            string game = "Schedule I " + ReportReader.GameVersion;
            string detail = game;
            Color accent = Good;
            if (repaired > 0)
            {
                _count = repaired;
                _sentence = n => n == 1 ? "1 mod repaired" : n + " mods repaired";
                if (blocked > 0) detail = blocked == 1 ? "1 mod might work" : blocked + " mods might work";
            }
            else if (blocked > 0)
            {
                accent = Attention;
                _count = blocked;
                _sentence = n => n == 1 ? "1 mod might work" : n + " mods might work";
            }
            else
            {
                _count = mods.Count;
                _sentence = n => n == 1 ? "1 mod is fine" : n + " mods are fine";
            }

            _root = CardParts.Screen("PolyfillMenuCard", 30000);

            _card = Box("Card", _root.transform, Panel, Rounded(14));
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(1f, 0f);
            _card.sizeDelta = new Vector2(Width, Height);
            _card.anchoredPosition = new Vector2(Width + Margin, Bottom);
            _panel = _card.GetComponent<Image>();
            _hover = Clickable(_card, Click);

            _badge = Box("Badge", _card, accent, Rounded(28));
            Place(_badge, new Vector2(50f, Height / 2f), new Vector2(56f, 56f));
            var mark = Box("Mark", _badge, Color.white, Drawn(repaired == 0 && blocked > 0 ? Icon.Alert : Icon.Check, 36f));
            Place(mark, new Vector2(28f, 28f), new Vector2(36f, 36f));
            _badge.localScale = Vector3.zero;

            _more = Box("More", _card, Quiet, Drawn(Icon.ChevronRight, 24f));
            Place(_more, new Vector2(Width - 28f, Height / 2f), new Vector2(24f, 24f));
            _moreMark = _more.GetComponent<Image>();

            var font = CardParts.Font();
            Line("Name", "POLYFILL", font, 15f, accent, 76f);
            _headline = Line("Headline", _sentence(0), font, 27f, Color.white, 50f);
            Line("Detail", detail, font, 17f, Quiet, 24f);

            _chimed = false;
            Core.Log.Msg($"[card] shown: {repaired} repaired, {blocked} might work, {mods.Count} checked.");
        }

        private static void Click()
        {
            ClickSound();
            ModListWindow.Open();
        }

        private static TextMeshProUGUI Line(string name, string text, TMP_FontAsset font, float size,
                                            Color color, float centreY)
        {
            const float left = 96f, width = Width - left - 44f;
            var label = Label(name, _card, text, font, size, color, TextAlignmentOptions.Left);
            Place(label.rectTransform, new Vector2(left + width / 2f, centreY), new Vector2(width, size * 1.5f));
            return label;
        }

        /// <summary>Two rising notes, made here so the mod ships no sound file.</summary>
        private static void Chime()
        {
            try
            {
                if (_chime == null)
                {
                    const int rate = 44100;
                    var samples = new float[(int)(rate * 0.45f)];
                    for (int i = 0; i < samples.Length; i++)
                    {
                        float t = i / (float)rate;
                        float note = t < 0.09f ? 784f : 1175f;
                        float since = t < 0.09f ? t : t - 0.09f;
                        samples[i] = MathF.Sin(2f * MathF.PI * note * since)
                                   * MathF.Exp(-9f * since) * Math.Min(1f, since * 200f);
                    }
                    _chime = AudioClip.Create("PolyfillChime", samples.Length, 1, rate, false);
                    _chime.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    _chime.SetData(samples, 0);
                }
                var source = _root.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                source.PlayOneShot(_chime, 0.2f);
            }
            catch (Exception e)
            {
                Core.Log.Warning("[card] the chime could not be played: " + e.Message);
            }
        }

        private static void Destroy()
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
        }

#if DEBUG
        /// <summary>Drive the card and its list from the console, so a script can take a picture of every state.</summary>
        internal static void Command(string argument)
        {
            var parts = (argument ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string what = parts.Length > 0 ? parts[0] : "", which = parts.Length > 1 ? parts[1] : "";
            switch (what)
            {
                case "": Replay(); return;
                case "hover": HoverFor(which); return;
                case "click":
                    if (_root == null) { Core.Log.Warning("[card] the card is not on screen."); return; }
                    _card.GetComponent<Button>().onClick.Invoke();
                    return;
                case "open":
                    if (which == "") ModListWindow.Open(); else ModListWindow.OpenSample(which);
                    return;
                case "scroll":
                    if (int.TryParse(which, out int percent)) ModListWindow.ScrollTo(percent);
                    else Core.Log.Warning("[card] say how far, `polyfillcard scroll 100`.");
                    return;
                case "escape": Escape(); return;
                case "entry": MenuEntry.Press(); return;
                case "report": ModListWindow.PressReport(parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : ""); return;
                case "pause": Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.UI.PauseMenu>.Instance.Pause(); return;
                case "resume": Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.UI.PauseMenu>.Instance.Resume(); return;
                case "fault": Fault(which); return;
                case "close": ModListWindow.Close("console"); return;
                default:
                    Core.Log.Warning("[card] use hover on|off|close, click, open [long|fine], scroll <percent>, escape, close, entry, report [mod], pause, resume or fault <mod>.");
                    return;
            }
        }

        /// <summary>
        /// Log an error in the name of an installed mod, carrying everything the report has to take out.
        /// </summary>
        private static void Fault(string mod)
        {
            var hit = ReportReader.Find(mod);
            if (hit.Count == 0) { Core.Log.Warning($"[card] no mod matches '{mod}'."); return; }
            var players = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;
            string player = players != null && players.Count > 0 ? players[0].PlayerName : "";
            Core.Log.Msg($"[card] fault names player '{player}'.");
            string personal = $@"C:\Users\{Environment.UserName}\AppData\save.json on {Environment.MachineName} for 76561198000000001, player {player}";
            try { throw new InvalidOperationException("test fault reading " + personal); }
            catch (Exception e)
            {
                string own = hit[0].Namespaces.Count == 0 ? "" : $"\n   at {hit[0].Namespaces[0]}.Machine.Refresh()";
                new MelonLogger.Instance(hit[0].Display).Error(e + own);
            }
        }

        private static void HoverFor(string which)
        {
            if (which == "close") { ModListWindow.HoverClose(); return; }
            if (_root == null) { Core.Log.Warning("[card] the card is not on screen."); return; }
            _hover.On = which != "off";
            Core.Log.Msg($"[card] hover {(_hover.On ? "on" : "off")}.");
        }

        /// <summary>The game's own answer to Escape, without the key, and which menu screen it left open.</summary>
        private static void Escape()
        {
            string before = MenuScreenName();
            Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.GameInput>.Instance
                .Exit(Il2CppScheduleOne.ExitType.Primary);
            Core.Log.Msg($"[card] escape: menu screen before {before}, after {MenuScreenName()}.");
        }

        private static string MenuScreenName()
        {
            var screen = Il2CppScheduleOne.UI.MainMenu.MenuScreen.Current;
            return screen == null ? "none" : screen.name;
        }
#endif
    }
}

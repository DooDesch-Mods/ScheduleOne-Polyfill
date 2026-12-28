using System;
using Il2CppScheduleOne;
using Il2CppTMPro;
using Polyfill.Contract;
using UnityEngine;
using UnityEngine.UI;
using static Polyfill.Report.CardParts;

namespace Polyfill.Report
{
    /// <summary>
    /// The list behind the main menu card: which mods Polyfill repaired and which might work.
    /// </summary>
    /// <remarks>
    /// It covers the whole menu while it is open, so a click beside it closes it and reaches nothing under
    /// it. The names come from the same report `polyfilllist` prints.
    /// </remarks>
    internal static class ModListWindow
    {
        private const float Width = 640f, Pad = 28f, Header = 118f, MaxList = 560f;
        private const float ReportWidth = 80f, CreateWidth = 150f;
        private const float GroupHeight = 44f, RowHeight = 36f, GroupGap = 16f, FineHeight = 150f;
        private const float FadeTime = 0.14f, WheelStep = 90f;
        // Above every listener of the menu's own screens: the game asks the highest first.
        private const int ExitPriority = 1000;

        private static GameObject _root;
        private static CanvasGroup _group;
        private static RectTransform _panel, _view, _content;
        private static Image _close, _closeMark;
        private static Hover _closeHover;
        private static float _shown, _overflow, _scrollTo;
        private static bool _closing, _scrolling;
        private static GameInput.ExitDelegate _exit;
        private static TextMeshProUGUI _detail;
        private static readonly List<(Image Image, Hover Hover)> Buttons = new();
        private static readonly Dictionary<string, Button> ReportButtons = new(StringComparer.OrdinalIgnoreCase);

        internal static bool IsOpen => _root != null;

        internal static void Open()
            => Open(ReportReader.WithVerdict("adaptable"), ReportReader.WithVerdict("blocked"), Threw());

        /// <summary>Mods that fit the game and threw this session, at the start or while playing.</summary>
        private static List<ModReport> Threw()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var trouble in Watch.Troubles) names.Add(trouble.Mod);
            // Watch starts with the world, so what threw before it is only in the journal.
            foreach (var entry in Journal.Current()) names.Add(entry.Owner);
            var hits = ReportReader.WithVerdict("clean");
            hits.RemoveAll(mod => !names.Contains(mod.Display));
            return hits;
        }

        private static void Open(List<ModReport> repaired, List<ModReport> blocked, List<ModReport> threw)
        {
            if (_root != null)
            {
                Core.Log.Msg("[card] the list is already open.");
                return;
            }
            try
            {
                Build(repaired, blocked, threw);
                ListenForEscape();
                Core.Log.Msg($"[card] list open: {repaired.Count} repaired, {blocked.Count} might work, "
                           + $"{threw.Count} with errors, {ReportReader.PlayerMods.Count} checked.");
            }
            catch (Exception e)
            {
                Core.Log.Error("[card] the list could not be opened: " + e);
                Destroy();
            }
        }

        internal static void Close(string how)
        {
            if (_root == null) { Core.Log.Msg("[card] the list is not open."); return; }
            if (_closing) return;
            _closing = true;
            Core.Log.Msg($"[card] list closed ({how}).");
        }

        /// <summary>Gone at once, for a scene change.</summary>
        internal static void Destroy()
        {
            StopListening();
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _root = null;
        }

        internal static void OnUpdate()
        {
            if (_root == null) return;
            try
            {
                // Only when the game would not take the listener; otherwise it hands Escape over itself.
                if (_exit == null && Input.GetKeyDown(KeyCode.Escape)) Close("escape");

                _shown = Mathf.MoveTowards(_shown, _closing ? 0f : 1f, Mathf.Min(Time.unscaledDeltaTime, 0.05f) / FadeTime);
                if (_closing && _shown <= 0f) { Destroy(); return; }
                float eased = 1f - (1f - _shown) * (1f - _shown);
                _group.alpha = eased;
                _panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, eased);

                _closeHover.Step();
                _close.color = new Color(1f, 1f, 1f, 0.10f * _closeHover.Level);
                _closeMark.color = Color.Lerp(Quiet, Color.white, _closeHover.Level);
                foreach (var (image, hover) in Buttons)
                {
                    hover.Step();
                    image.color = new Color(1f, 1f, 1f, 0.10f + 0.12f * hover.Level);
                }
                Scroll();
            }
            catch (Exception e)
            {
                Core.Log.Warning("[card] the list was dropped: " + e.Message);
                Destroy();
            }
        }

        /// <summary>
        /// The wheel, eased. ScrollRect would jump, and how far depends on the input module's scale.
        /// </summary>
        private static void Scroll()
        {
            if (_overflow <= 0f) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !_closing
                && RectTransformUtility.RectangleContainsScreenPoint(_view, Input.mousePosition, null))
            {
                if (!_scrolling) _scrollTo = _content.anchoredPosition.y;
                _scrollTo = Mathf.Clamp(_scrollTo - wheel * WheelStep, 0f, _overflow);
                _scrolling = true;
            }
            // Holding the button means dragging the list or its bar, and that wins.
            if (Input.GetMouseButton(0)) _scrolling = false;
            if (!_scrolling) return;

            float y = Mathf.Lerp(_content.anchoredPosition.y, _scrollTo, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            if (Mathf.Abs(y - _scrollTo) < 0.5f) { y = _scrollTo; _scrolling = false; }
            _content.anchoredPosition = new Vector2(0f, y);
        }

        private static void Build(List<ModReport> repaired, List<ModReport> blocked, List<ModReport> threw)
        {
            _closing = _scrolling = false;
            _shown = 0f;
            var font = CardParts.Font();
            bool fine = repaired.Count == 0 && blocked.Count == 0 && threw.Count == 0;
            Buttons.Clear();
            ReportButtons.Clear();
            var accent = repaired.Count > 0 || fine ? Good : Attention;

            float listHeight = 0f;
            foreach (var group in new[] { repaired, blocked, threw })
                if (group.Count > 0) listHeight += GroupSize(group) + (listHeight > 0f ? GroupGap : 0f);
            if (fine) listHeight = FineHeight;
            float viewHeight = Mathf.Min(listHeight, MaxList);
            _overflow = listHeight - viewHeight;

            _root = CardParts.Screen("PolyfillModList", 30001);
            _group = _root.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            var behind = Box("Behind", _root.transform, new Color(0f, 0f, 0f, 0.6f), null);
            Fill(behind);
            Clickable(behind, () => { ClickSound(); Close("click outside"); });

            _panel = Box("Panel", _root.transform, new Color(Panel.r, Panel.g, Panel.b, 0.98f), Rounded(14));
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.sizeDelta = new Vector2(Width, Header + viewHeight + Pad);
            _panel.GetComponent<Image>().raycastTarget = true;

            float inner = Width - 2f * Pad;
            Line("Name", "POLYFILL", 15f, accent, Pad, 22f, inner - 60f, 22f);
            Line("Title", "Your mods", 27f, Color.white, Pad, 42f, inner - 60f, 38f);
            int count = ReportReader.PlayerMods.Count;
            _detail = Label("Detail", _panel, $"{count} {(count == 1 ? "mod" : "mods")} checked on Schedule I {ReportReader.GameVersion}",
                            font, 17f, Quiet, TextAlignmentOptions.Left);
            PlaceTop(_detail.rectTransform, Pad, 78f, inner, 26f);
            SmallButton("Create report", _panel, Width - 16f - 40f - 12f - CreateWidth, 18f, CreateWidth, 36f, 17f, null, font);

            var close = Box("Close", _panel, Color.clear, Rounded(8));
            PlaceTop(close, Width - 16f - 40f, 16f, 40f, 40f);
            _close = close.GetComponent<Image>();
            var mark = Box("Mark", close, Quiet, Drawn(Icon.Close, 24f));
            Place(mark, new Vector2(20f, 20f), new Vector2(24f, 24f));
            _closeMark = mark.GetComponent<Image>();
            _closeHover = Clickable(close, () => { ClickSound(); Close("close button"); });

            var list = Empty("List", _panel);
            PlaceTop(list, 0f, Header, Width, viewHeight);
            _view = Box("View", list, Color.clear, null);
            Fill(_view);
            _view.GetComponent<Image>().raycastTarget = true;
            _view.gameObject.AddComponent<RectMask2D>();
            _content = Empty("Content", _view);
            PlaceTop(_content, 0f, 0f, Width, listHeight);

            if (fine) Fine(font);
            else
            {
                float y = Group("Repaired by Polyfill", repaired, Good, Icon.Check, 0f, font);
                if (y > 0f && blocked.Count > 0) y += GroupGap;
                y = Group("Might work", blocked, Attention, Icon.Alert, y, font);
                if (y > 0f && threw.Count > 0) y += GroupGap;
                Group("Had errors", threw, Attention, Icon.Alert, y, font);
            }
            if (_overflow > 0f) Scrollable(list, viewHeight);

            void Line(string name, string text, float size, Color color, float x, float top, float width, float height)
                => PlaceTop(Label(name, _panel, text, font, size, color, TextAlignmentOptions.Left).rectTransform,
                            x, top, width, height);
        }

        private static float GroupSize(List<ModReport> mods)
            => mods.Count == 0 ? 0f : GroupHeight + mods.Count * RowHeight;

        /// <summary>One group from <paramref name="y"/> down. Returns where it ends; an empty group takes no room.</summary>
        private static float Group(string title, List<ModReport> mods, Color accent, Icon icon, float y, TMP_FontAsset font)
        {
            if (mods.Count == 0) return y;

            var badge = Box("Badge", _content, accent, Rounded(12));
            PlaceTop(badge, Pad, y + 10f, 24f, 24f);
            Place(Box("Mark", badge, Color.white, Drawn(icon, 16f)), new Vector2(12f, 12f), new Vector2(16f, 16f));
            PlaceTop(Label("Group", _content, title, font, 19f, accent, TextAlignmentOptions.Left).rectTransform,
                     Pad + 36f, y, 400f, GroupHeight);
            PlaceTop(Label("Count", _content, mods.Count.ToString(), font, 17f, accent, TextAlignmentOptions.Right).rectTransform,
                     Width - Pad - 80f, y, 80f, GroupHeight);
            y += GroupHeight;

            foreach (var mod in mods)
            {
                var rule = Box("Rule", _content, new Color(1f, 1f, 1f, 0.06f), null);
                PlaceTop(rule, Pad, y, Width - 2f * Pad, 1f);
                PlaceTop(Label("Mod", _content, mod.Display, font, 18f, Color.white, TextAlignmentOptions.Left).rectTransform,
                         Pad, y, 350f, RowHeight);
                PlaceTop(Label("Version", _content, mod.Version ?? "", font, 16f, Quiet, TextAlignmentOptions.Right).rectTransform,
                         Width - Pad - ReportWidth - 12f - 130f, y, 130f, RowHeight);
                SmallButton("Report", _content, Width - Pad - ReportWidth, y + 4f, ReportWidth, RowHeight - 8f, 15f, mod, font);
                y += RowHeight;
            }
            return y;
        }

        /// <summary>A report button: for every mod without <paramref name="mod"/>, else for that one.</summary>
        private static void SmallButton(string text, Transform parent, float x, float y, float width, float height,
                                        float size, ModReport mod, TMP_FontAsset font)
        {
            var box = Box(text, parent, new Color(1f, 1f, 1f, 0.10f), Rounded(6));
            PlaceTop(box, x, y, width, height);
            var hover = Clickable(box, () =>
            {
                ClickSound();
                string said = PlayerReport.Create(mod, out bool written);
                if (_detail == null) return;
                _detail.text = said;
                _detail.color = written ? Good : Attention;
            });
            Buttons.Add((box.GetComponent<Image>(), hover));
            ReportButtons[mod?.Display ?? ""] = box.GetComponent<Button>();
            Fill(Label("Text", box, text, font, size, Color.white, TextAlignmentOptions.Center).rectTransform);
        }

        private static void Fine(TMP_FontAsset font)
        {
            var badge = Box("Badge", _content, Good, Rounded(28));
            PlaceTop(badge, (Width - 56f) / 2f, 14f, 56f, 56f);
            Place(Box("Mark", badge, Color.white, Drawn(Icon.Check, 36f)), new Vector2(28f, 28f), new Vector2(36f, 36f));
            PlaceTop(Label("Fine", _content, "All your mods are fine. Have fun!", font, 21f, Color.white,
                           TextAlignmentOptions.Center).rectTransform,
                     Pad, 84f, Width - 2f * Pad, 36f);
        }

        /// <summary>Drag to scroll, and a bar that shows there is more.</summary>
        private static void Scrollable(RectTransform list, float viewHeight)
        {
            var track = Box("Bar", list, new Color(1f, 1f, 1f, 0.06f), Rounded(3));
            PlaceTop(track, Width - 16f, 0f, 6f, viewHeight);
            track.GetComponent<Image>().raycastTarget = true;
            var handle = Box("Handle", track, new Color(1f, 1f, 1f, 0.35f), Rounded(3));
            Fill(handle);
            handle.GetComponent<Image>().raycastTarget = true;

            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = handle.GetComponent<Image>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            var navigation = bar.navigation;
            navigation.mode = Navigation.Mode.None;
            bar.navigation = navigation;

            var scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = _view;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 0f;
            scroll.verticalScrollbar = bar;
            scroll.verticalNormalizedPosition = 1f;
        }

        /// <summary>
        /// Take the game's cancel input before any screen of the menu does.
        /// </summary>
        /// <remarks>
        /// The game asks its exit listeners in turn until one uses the press. This one uses every press until
        /// the list is gone, fading out included, so a second Escape does not leave the screen under it.
        /// </remarks>
        private static void ListenForEscape()
        {
            try
            {
                GameInput.ExitDelegate exit = (Action<ExitAction>)OnExit;
                GameInput.RegisterExitListener(exit, ExitPriority);
                _exit = exit;
            }
            catch (Exception e)
            {
                _exit = null;
                Core.Log.Warning("[card] the game did not take the Escape listener, so the menu may react too: " + e.Message);
            }
        }

        private static void OnExit(ExitAction action)
        {
            try
            {
                if (action == null || action.Used || _root == null) return;
                action.Use();
                if (action.Type == ExitType.Primary && !_closing) Close("escape");
            }
            catch (Exception e) { Core.Log.Warning("[card] Escape could not close the list: " + e.Message); }
        }

        private static void StopListening()
        {
            if (_exit == null) return;
            try { GameInput.DeregisterExitListener(_exit); }
            catch (Exception e) { Core.Log.Warning("[card] the Escape listener could not be removed: " + e.Message); }
            _exit = null;
        }

#if DEBUG
        /// <summary>Open with what one machine's mods cannot show: more rows than fit, or nothing to report.</summary>
        internal static void OpenSample(string which)
        {
            var none = new List<ModReport>();
            if (which == "fine") { Open(none, none, none); return; }

            var mods = ReportReader.Mods;
            if (mods.Count == 0) { Core.Log.Warning("[card] no mods in the report to repeat."); return; }
            var repaired = new List<ModReport>();
            var blocked = new List<ModReport>();
            for (int i = 0; i < 20; i++) repaired.Add(mods[i % mods.Count]);
            for (int i = 0; i < 12; i++) blocked.Add(mods[i % mods.Count]);
            Open(repaired, blocked, none);
        }

        /// <summary>Press "Create report", or the button of the mod with this name.</summary>
        internal static void PressReport(string mod)
        {
            if (_root == null || !ReportButtons.TryGetValue(mod, out var button))
            {
                Core.Log.Warning($"[card] no report button for '{mod}' on screen.");
                return;
            }
            button.onClick.Invoke();
            Core.Log.Msg($"[card] list says: {_detail.text}");
        }

        internal static void ScrollTo(float percent)
        {
            if (_root == null) { Core.Log.Warning("[card] the list is not open."); return; }
            _scrollTo = _overflow * Mathf.Clamp01(percent / 100f);
            _scrolling = _overflow > 0f;
            Core.Log.Msg($"[card] list scrolls to {_scrollTo:0} of {_overflow:0}.");
        }

        internal static void HoverClose()
        {
            if (_root == null) { Core.Log.Warning("[card] the list is not open."); return; }
            _closeHover.On = true;
            Core.Log.Msg("[card] close button hover on.");
        }
#endif
    }
}

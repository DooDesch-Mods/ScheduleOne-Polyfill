using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
using static Polyfill.Report.CardParts;

namespace Polyfill.Report
{
    /// <summary>
    /// The small "Polyfill" button in the main menu and the pause menu that opens the list of mods.
    /// </summary>
    internal static class MenuEntry
    {
        private const float Width = 132f, Height = 40f, Margin = 24f;

        // Lighter than the list's panel, so it reads on the dark menu scene.
        private static readonly Color Rest = new(0.22f, 0.26f, 0.31f, 0.96f);
        private static readonly Color Lit = new(0.32f, 0.37f, 0.43f, 1f);

        private static GameObject _root;
        private static Image _panel;
        private static Hover _hover;
        private static bool _menu, _failed;

        internal static void OnScene(string sceneName)
        {
            _menu = sceneName == "Menu";
            Show(false);
        }

        internal static void OnUpdate()
        {
            if (_failed) return;
            try
            {
                bool paused = !_menu && Paused();
                // The pause menu can be left by its own key while the list is open over it.
                if (!_menu && !paused && ModListWindow.IsOpen) ModListWindow.Destroy();
                Show((_menu || paused) && !Contract.Headless.Yes() && ReportReader.PlayerMods.Count > 0);
                if (_root == null || !_root.activeSelf) return;
                _hover.Step();
                _panel.color = Color.Lerp(Rest, Lit, _hover.Level);
            }
            catch (Exception e)
            {
                _failed = true;
                Core.Log.Error("[entry] the Polyfill button was dropped: " + e);
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
            }
        }

        private static bool Paused()
            => Singleton<PauseMenu>.InstanceExists && Singleton<PauseMenu>.Instance.IsPaused;

        private static void Show(bool on)
        {
            if (_root == null)
            {
                if (!on) return;
                Build();
            }
            // Bottom left in the main menu. The pause menu shows its key hints there, so bottom right.
            if (on)
            {
                var button = _root.transform.GetChild(0).GetComponent<RectTransform>();
                button.anchorMin = button.anchorMax = button.pivot = new Vector2(_menu ? 0f : 1f, 0f);
                button.anchoredPosition = new Vector2(_menu ? Margin : -Margin, Margin);
            }
            if (_root.activeSelf == on) return;
            _root.SetActive(on);
            if (!on) _hover.On = false;
            Core.Log.Msg($"[entry] Polyfill button {(on ? "shown" : "hidden")} ({(_menu ? "main menu" : "pause menu")}).");
        }

        private static void Build()
        {
            _root = CardParts.Screen("PolyfillEntry", 29999);
            var button = Box("Button", _root.transform, Rest, Rounded(8));
            button.anchorMin = button.anchorMax = button.pivot = Vector2.zero;
            button.sizeDelta = new Vector2(Width, Height);
            button.anchoredPosition = new Vector2(Margin, Margin);
            _panel = button.GetComponent<Image>();
            _hover = Clickable(button, Click);
            var label = Label("Name", button, "Polyfill", CardParts.Font(), 19f, Color.white, TextAlignmentOptions.Center);
            Fill(label.rectTransform);
            _root.SetActive(false);
        }

        private static void Click()
        {
            ClickSound();
            ModListWindow.Open();
        }

#if DEBUG
        internal static void Press()
        {
            if (_root == null || !_root.activeSelf) { Core.Log.Warning("[entry] the Polyfill button is not on screen."); return; }
            _root.transform.GetChild(0).GetComponent<Button>().onClick.Invoke();
        }
#endif
    }
}

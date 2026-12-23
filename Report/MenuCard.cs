using System;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace Polyfill.Report
{
    /// <summary>
    /// A short card in the main menu that says what Polyfill did with the installed mods.
    /// </summary>
    /// <remarks>
    /// It slides in once per session, counts up, pops a check mark with a chime and leaves again. It has no
    /// GraphicRaycaster, so it never takes a click from the menu under it. Everything is built from the
    /// report the plugin already wrote, so nothing is added to the game's start.
    /// </remarks>
    internal static class MenuCard
    {
        private const float Width = 440f, Height = 104f, Margin = 32f;
        // Clears the row of social links in the bottom right corner of the menu.
        private const float Bottom = 96f;
        private const float Delay = 1.5f, SlideIn = 0.45f, CountFrom = 0.25f, CountFor = 0.8f;
        private const float Hold = 7f, SlideOut = 0.35f;

        private static readonly Color Panel = new(0.07f, 0.09f, 0.11f, 0.95f);
        private static readonly Color Good = new(0.27f, 0.82f, 0.47f, 1f);
        private static readonly Color Attention = new(0.96f, 0.70f, 0.24f, 1f);
        private static readonly Color Quiet = new(0.66f, 0.70f, 0.75f, 1f);

        private static MelonPreferences_Entry<bool> _enabled;
        private static bool _waiting, _shown, _chimed;
        private static float _time;
        private static GameObject _root;
        private static RectTransform _card, _badge;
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

        private static float EaseOutBack(float t)
        {
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + 2.70158f * u * u * u + 1.70158f * u * u;
        }

        private static void Build()
        {
            var mods = ReportReader.Mods;
            if (mods.Count == 0)
            {
                Core.Log.Msg("[card] no mods in the report, so there is nothing to show.");
                return;
            }

            int repaired = 0, blocked = 0;
            foreach (var mod in mods)
            {
                string verdict = mod.Verdict;
                if (verdict == "adaptable") repaired++;
                else if (verdict == "blocked") blocked++;
            }

            string game = "Schedule I " + ReportReader.GameVersion;
            string detail = game;
            Color accent = Good;
            if (repaired > 0)
            {
                _count = repaired;
                _sentence = n => n == 1 ? "1 mod repaired" : n + " mods repaired";
                if (blocked > 0) detail = blocked == 1 ? "1 mod needs an update" : blocked + " mods need an update";
            }
            else if (blocked > 0)
            {
                accent = Attention;
                _count = blocked;
                _sentence = n => n == 1 ? "1 mod needs an update" : n + " mods need an update";
            }
            else
            {
                _count = mods.Count;
                _sentence = n => n == 1 ? "1 mod is fine" : n + " mods are fine";
            }

            _root = new GameObject("PolyfillMenuCard");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _card = Box("Card", _root.transform, Panel, Rounded(14));
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(1f, 0f);
            _card.sizeDelta = new Vector2(Width, Height);
            _card.anchoredPosition = new Vector2(Width + Margin, Bottom);

            _badge = Box("Badge", _card, accent, Rounded(28));
            Place(_badge, new Vector2(50f, Height / 2f), new Vector2(56f, 56f));
            var mark = Box("Mark", _badge, Color.white, Mark(repaired == 0 && blocked > 0));
            Place(mark, new Vector2(28f, 28f), new Vector2(36f, 36f));
            _badge.localScale = Vector3.zero;

            var font = Font();
            Label("Name", "POLYFILL", font, 15f, accent, 76f);
            _headline = Label("Headline", _sentence(0), font, 27f, Color.white, 50f);
            Label("Detail", detail, font, 17f, Quiet, 24f);

            _chimed = false;
            Core.Log.Msg($"[card] shown: {repaired} repaired, {blocked} need an update, {mods.Count} checked.");
        }

        private static RectTransform Box(string name, Transform parent, Color color, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return go.GetComponent<RectTransform>();
        }

        private static void Place(RectTransform rect, Vector2 centre, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = size;
        }

        private static TextMeshProUGUI Label(string name, string text, TMP_FontAsset font, float size,
                                             Color color, float centreY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_card, false);
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Left;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            float width = Width - 110f;
            Place(go.GetComponent<RectTransform>(), new Vector2(96f + width / 2f, centreY), new Vector2(width, size * 1.5f));
            return label;
        }

        private static TMP_FontAsset Font()
        {
            TMP_FontAsset any = null;
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font == null) continue;
                if (font.name == "OpenSans-SemiBold SDF") return font;
                any ??= font;
            }
            return any;
        }

        private static Sprite Rounded(int radius)
        {
            int size = radius * 2 + 2;
            var texture = Blank(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(radius - (x + 0.5f), x + 0.5f - (size - radius)));
                float dy = Mathf.Max(0f, Mathf.Max(radius - (y + 0.5f), y + 0.5f - (size - radius)));
                float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                 SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        /// <summary>The Lucide check, or the Lucide arrow-up when a mod is waiting for an update.</summary>
        private static Sprite Mark(bool arrow)
        {
            // Both in Lucide's 24 unit box, y pointing down.
            var lines = arrow
                ? new[] { (new Vector2(12, 19), new Vector2(12, 5)), (new Vector2(5, 12), new Vector2(12, 5)),
                          (new Vector2(12, 5), new Vector2(19, 12)) }
                : new[] { (new Vector2(20, 6), new Vector2(9, 17)), (new Vector2(9, 17), new Vector2(4, 12)) };

            const int size = 72;
            var texture = Blank(size);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) * 24f / size, 24f - (y + 0.5f) * 24f / size);
                float nearest = float.MaxValue;
                foreach (var (a, b) in lines)
                {
                    var ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    nearest = Mathf.Min(nearest, (p - a - ab * t).magnitude);
                }
                float alpha = Mathf.Clamp01((1.5f - nearest) * size / 24f + 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        }

        private static Texture2D Blank(int size)
            => new(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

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
    }
}

using System;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.DevUtilities;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Polyfill.Report
{
    /// <summary>What the main menu card and the list behind it are both built from.</summary>
    internal static class CardParts
    {
        internal static readonly Color Panel = new(0.07f, 0.09f, 0.11f, 0.95f);
        internal static readonly Color PanelLit = new(0.12f, 0.15f, 0.18f, 0.98f);
        internal static readonly Color Good = new(0.27f, 0.82f, 0.47f, 1f);
        internal static readonly Color Attention = new(0.96f, 0.70f, 0.24f, 1f);
        internal static readonly Color Quiet = new(0.66f, 0.70f, 0.75f, 1f);

        internal enum Icon { Check, ArrowUp, Close, ChevronRight }

        /// <summary>Whether the pointer is on something, and how far its highlight has faded in.</summary>
        internal sealed class Hover
        {
            internal bool On;
            internal float Level { get; private set; }
            internal void Step() => Level = Mathf.MoveTowards(Level, On ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
        }

        private static readonly Dictionary<string, Sprite> Sprites = new();
        private static AudioSource _speaker;
        private static AudioClip _click;
        private static float _clickVolume;

        /// <summary>A canvas of its own above the menu, scaled like the game's menu.</summary>
        internal static GameObject Screen(string name, int order)
        {
            var root = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();
            return root;
        }

        internal static RectTransform Empty(string name, Transform parent)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>A shape. It lets the pointer through until it is given a click or told to block.</summary>
        internal static RectTransform Box(string name, Transform parent, Color color, Sprite sprite)
        {
            var rect = Empty(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            }
            image.raycastTarget = false;
            return rect;
        }

        internal static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font,
                                              float size, Color color, TextAlignmentOptions alignment)
        {
            var label = Empty(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            // Mod names come from other people, so a tag in one is text and not formatting.
            label.richText = false;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>Position by centre, measured from the parent's bottom left corner.</summary>
        internal static void Place(RectTransform rect, Vector2 centre, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = centre;
            rect.sizeDelta = size;
        }

        /// <summary>Position by top left corner, measured down from the parent's.</summary>
        internal static void PlaceTop(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Make a shape clickable. The highlight is left to the caller, who reads it from the returned state.
        /// </summary>
        /// <remarks>
        /// Navigation is off so the shape never becomes the selected control: the menu's own selection is
        /// what the keyboard and a controller act on.
        /// </remarks>
        internal static Hover Clickable(RectTransform rect, Action click)
        {
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            button.onClick.AddListener((UnityAction)(() =>
            {
                try { click(); }
                catch (Exception e) { Core.Log.Error($"[card] the click on {rect.name} failed: {e}"); }
            }));

            var hover = new Hover();
            var trigger = rect.gameObject.AddComponent<EventTrigger>();
            On(trigger, EventTriggerType.PointerEnter, () => hover.On = true);
            On(trigger, EventTriggerType.PointerExit, () => hover.On = false);
            return hover;
        }

        private static void On(EventTrigger trigger, EventTriggerType type, Action run)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener((UnityAction<BaseEventData>)(_ => run()));
            trigger.triggers.Add(entry);
        }

        internal static TMP_FontAsset Font()
        {
            TMP_FontAsset any = null;
            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font == null) continue;
                if (font.name == "OpenSans-SemiBold SDF") return font;
                any ??= font;
            }
            Core.Log.Warning("[card] the menu's font was not found, using "
                           + (any == null ? "the default." : any.name + "."));
            return any;
        }

        internal static float EaseOutBack(float t)
        {
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + 2.70158f * u * u * u + 1.70158f * u * u;
        }

        internal static Sprite Rounded(int radius)
        {
            string key = "rounded" + radius;
            if (Sprites.TryGetValue(key, out var known) && known != null) return known;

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
            return Keep(key, texture, radius);
        }

        /// <summary>A Lucide icon, drawn for the size it is shown at.</summary>
        internal static Sprite Drawn(Icon icon, float shownAt)
        {
            // Twice the size, so it stays sharp above 1080p.
            int size = Mathf.CeilToInt(shownAt * 2f);
            string key = icon + "" + size;
            if (Sprites.TryGetValue(key, out var known) && known != null) return known;

            // The paths in Lucide's 24 unit box, y pointing down.
            var lines = icon switch
            {
                Icon.ArrowUp => new[] { (new Vector2(12, 19), new Vector2(12, 5)), (new Vector2(5, 12), new Vector2(12, 5)),
                                        (new Vector2(12, 5), new Vector2(19, 12)) },
                Icon.Close => new[] { (new Vector2(18, 6), new Vector2(6, 18)), (new Vector2(6, 6), new Vector2(18, 18)) },
                Icon.ChevronRight => new[] { (new Vector2(9, 18), new Vector2(15, 12)), (new Vector2(15, 12), new Vector2(9, 6)) },
                _ => new[] { (new Vector2(20, 6), new Vector2(9, 17)), (new Vector2(9, 17), new Vector2(4, 12)) },
            };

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
                // Lucide strokes are two units wide. The marks on a coloured badge get three, so they stand out.
                float half = icon is Icon.Close or Icon.ChevronRight ? 1f : 1.5f;
                float alpha = Mathf.Clamp01((half - nearest) * size / 24f + 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            return Keep(key, texture, 0);
        }

        private static Texture2D Blank(int size)
            => new(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };

        /// <summary>Shapes are drawn once per session and kept through the scene changes that drop unused assets.</summary>
        private static Sprite Keep(string key, Texture2D texture, int border)
        {
            texture.Apply();
            texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                                       new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                                       new Vector4(border, border, border, border));
            sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprites[key] = sprite;
            return sprite;
        }

        /// <summary>The click of the game's own menu buttons, at the volume its sliders give interface sounds.</summary>
        internal static void ClickSound()
        {
            try
            {
                if (!Singleton<AudioManager>.InstanceExists)
                {
                    Core.Log.Warning("[card] no click sound: the game's audio is not up.");
                    return;
                }
                if (_click == null && !FindClick())
                {
                    Core.Log.Warning("[card] no click sound: no menu button carries one.");
                    return;
                }
                if (_speaker == null)
                {
                    // Not on the card or the list, because both can be gone before the sound has ended.
                    var go = new GameObject("PolyfillClickSound");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _speaker = go.AddComponent<AudioSource>();
                    _speaker.playOnAwake = false;
                    _speaker.spatialBlend = 0f;
                }
                var audio = Singleton<AudioManager>.Instance;
                _speaker.outputAudioMixerGroup = audio.MenuMixer;
                _speaker.PlayOneShot(_click, _clickVolume * audio.GetVolume(EAudioType.UI, true));
            }
            catch (Exception e)
            {
                Core.Log.Warning("[card] the click sound could not be played: " + e.Message);
            }
        }

        private static bool FindClick()
        {
            foreach (var sound in Resources.FindObjectsOfTypeAll<ButtonSound>())
            {
                if (sound == null || sound._clickClip == null) continue;
                _click = sound._clickClip;
                _clickVolume = sound._clickVolume;
                var source = sound.GetComponent<AudioSourceController>();
                if (source != null) _clickVolume *= source._defaultBaseVolume;
                return true;
            }
            return false;
        }
    }
}

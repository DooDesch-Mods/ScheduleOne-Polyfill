using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace Polyfill.ModFixes
{
    /// <summary>SavesPlus's own buttons show their own words again, the delete button first of all.</summary>
    /// <remarks>
    /// SavesPlus builds its buttons, toggle and dialogs as copies of the game's own and writes its label on the
    /// copy. 0.4.8 puts a localisation component on those labels, which writes the game's word back the moment the
    /// copy is switched on, so the red delete button reads "Export". The component is taken off each copy while it
    /// is still inactive, before the mod writes on it. The save rows keep theirs: their words are the game's.
    /// </remarks>
    internal sealed class SavesPlusButtonLabels : Fix
    {
        internal override string Id => "savesplus-button-labels";
        internal override string Mod => "SavesPlus";
        internal override string ModVersions => "1.0.0";
        internal override string GameVersions => ">=0.4.8";
        internal override string What => "SavesPlus's delete, backup and new-save buttons show their own labels";
        internal override string StandsDownBecause => "SavesPlus's buttons read like the game buttons they copy";

        private static MelonLogger.Instance _log;
        private static bool _said;

        internal override bool Apply(MelonLogger.Instance log)
        {
            var clone = AccessTools.Method(AccessTools.TypeByName("SavesPlus.Ui"), "Clone");
            if (clone == null)
            {
                log.Warning("[fix] savesplus-button-labels: SavesPlus.Ui.Clone is not there; the labels are left as they are.");
                return false;
            }

            var text = AccessTools.Method(AccessTools.TypeByName("SavesPlus.Ui"), "Text");
            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(clone, prefix: new HarmonyMethod(typeof(SavesPlusButtonLabels), nameof(BeforeClone)));
            if (text != null)
                harmony.Patch(text, postfix: new HarmonyMethod(typeof(SavesPlusButtonLabels), nameof(AfterText)));
            else
                log.Warning("[fix] savesplus-button-labels: SavesPlus.Ui.Text is not there; its dialog texts are left as they are.");
            return true;
        }

        // The texts of the mod's dialogs are copies of the menu title, made by their own method.
        private static void AfterText(Il2CppTMPro.TMP_Text __result)
        {
            if (__result != null) Strip(__result.gameObject, __result.gameObject.name);
        }

        private static void BeforeClone(string name, ref Action<GameObject> fix)
        {
            if (name == null || name.StartsWith("Slot", StringComparison.Ordinal)) return;
            var own = fix;
            fix = copy =>
            {
                Strip(copy, name);
                own?.Invoke(copy);
            };
        }

        private static void Strip(GameObject copy, string name)
        {
            try
            {
                int removed = 0;
                foreach (var component in copy.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null) continue;
                    for (var type = component.GetIl2CppType(); type != null; type = type.BaseType)
                    {
                        if (type.Name != "LocalizeStringEvent") continue;
                        UnityEngine.Object.DestroyImmediate(component);
                        removed++;
                        break;
                    }
                }

                if (removed > 0 && !_said)
                {
                    _said = true;
                    _log.Msg($"[fix] savesplus-button-labels: took {removed} localisation component(s) off \"{name}\".");
                }
            }
            catch (Exception e)
            {
                _log.Error($"[fix] savesplus-button-labels: \"{name}\" keeps the game's label: {e}");
                Fixes.Record("savesplus-button-labels", "label cleanup failed: " + e.GetBaseException().Message);
            }
        }
    }
}

using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>
    /// Give an item definition, an effect or a vehicle the name a mod wrote to it, now that the game reads names from its
    /// localization tables.
    /// </summary>
    /// <remarks>
    /// THE HALF OF THE BRIDGE THAT HOLDS THE VALUE. 0.4.7 had public string fields <c>Name</c> and
    /// <c>Description</c> on every item definition and <c>Name</c> on every effect, and a mod that made its own
    /// item wrote them. 0.4.8 answers all three from a <c>LocalizedString</c> (BaseItemDefinition.cs:50, :62 and
    /// Effect.cs:49-58 on 0.4.8f4), and a LocalizedString has no way to hold a plain string. A vehicle's
    /// vehicleName went the same way (LandVehicle.cs:262 on 0.4.8f4). The plugin puts the setters back as a
    /// doorway (Set.cs and Reshaped.cs in Bridges/Steps/S0_4_7f12_To_0_4_8f3); this keeps the string per object,
    /// keyed by the native pointer, and a prefix on the game's getter answers it.
    ///
    /// The prefix goes on the native getter, so the game's own item lists, tooltips and shop entries see the
    /// name too, not only the mod that wrote it. An object without a kept string goes to the game unchanged,
    /// and the getter is patched only when a mod on this machine names the setter.
    ///
    /// Early, because mods name their items in their own startup. A setter called before the slot is filled
    /// writes nothing.
    /// </remarks>
    internal sealed class LocalizedTextOverrides : Fix
    {
        internal override string Id => "localized-text";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.8";
        internal override bool Early => true;

        internal override string What => "items, effects and vehicles a mod makes show the name the mod gave them";

        internal override string StandsDownBecause
            => "an item, effect or vehicle a mod makes shows an empty name, or none at all.";

        private sealed class Kept
        {
            internal Il2CppObjectBase Owner;
            internal string Text;
        }

        private sealed class Target
        {
            internal Type Type;
            internal string Member;
            internal string Setter;              // the 0.4.7 member, when it is not Member
            internal Dictionary<IntPtr, Kept> Texts;
            internal string Prefix;
        }

        private static readonly Dictionary<IntPtr, Kept> ItemNames = new();
        private static readonly Dictionary<IntPtr, Kept> ItemDescriptions = new();
        private static readonly Dictionary<IntPtr, Kept> EffectNames = new();
        private static readonly Dictionary<IntPtr, Kept> VehicleNames = new();
        private static MelonLogger.Instance _log;
        private static readonly HashSet<string> Said = new();

        internal override bool Apply(MelonLogger.Instance log)
        {
            _log = log;
            var item = typeof(Il2CppScheduleOne.Core.Items.Framework.BaseItemDefinition);
            var effect = typeof(Il2CppScheduleOne.Effects.Effect);
            var targets = new[]
            {
                new Target { Type = item, Member = "Name", Texts = ItemNames, Prefix = nameof(ItemName) },
                new Target { Type = item, Member = "Description", Texts = ItemDescriptions, Prefix = nameof(ItemDescription) },
                new Target { Type = effect, Member = "Name", Texts = EffectNames, Prefix = nameof(EffectName) },
                new Target
                {
                    Type = typeof(Il2CppScheduleOne.Vehicles.LandVehicle), Member = "VehicleName", Setter = "vehicleName",
                    Texts = VehicleNames, Prefix = nameof(VehicleName),
                },
            };

            bool any = false;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes.localized-text");
            foreach (var target in targets)
            {
                string label = target.Type.Name + "." + target.Member;

                // The slot exists only when a mod on this machine names the setter; absent means nobody asks.
                var slot = target.Type.GetField("<polyfill>set_" + (target.Setter ?? target.Member), BindingFlags.Public | BindingFlags.Static);
                if (slot == null) continue;

                var getter = AccessTools.PropertyGetter(target.Type, target.Member);
                if (getter == null)
                {
                    log.Warning($"[fix] localized-text: {label} has no getter on this build, so a name a mod writes "
                              + "there is kept but never shown.");
                    continue;
                }

                var texts = target.Texts;
                slot.SetValue(null, new Action<object, object>((self, value) => Keep(texts, label, self, value)));
                harmony.Patch(getter, prefix: new HarmonyMethod(typeof(LocalizedTextOverrides), target.Prefix));
                log.Msg($"[fix] localized-text: {label} answers the text a mod writes to it.");
                any = true;
            }
            return any;
        }

        private static void Keep(Dictionary<IntPtr, Kept> texts, string label, object self, object value)
        {
            try
            {
                if (self is not Il2CppObjectBase owner || owner.Pointer == IntPtr.Zero)
                {
                    _log?.Warning($"[fix] localized-text: a mod wrote {label} on a destroyed object; nothing was kept.");
                    return;
                }

                if (value is not string text)
                {
                    texts.Remove(owner.Pointer);
                    return;
                }

                texts[owner.Pointer] = new Kept { Owner = owner, Text = text };
                if (Said.Add(label))
                    _log?.Msg($"[fix] localized-text: kept the first {label} a mod wrote (\"{text}\").");
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] localized-text: could not keep {label}: " + e);
            }
        }

        private static bool ItemName(object __instance, ref string __result) => Answer(ItemNames, __instance, ref __result);
        private static bool ItemDescription(object __instance, ref string __result) => Answer(ItemDescriptions, __instance, ref __result);
        private static bool EffectName(object __instance, ref string __result) => Answer(EffectNames, __instance, ref __result);
        private static bool VehicleName(object __instance, ref string __result) => Answer(VehicleNames, __instance, ref __result);

        /// <summary>The kept text for this object, or the game's own getter when there is none.</summary>
        private static bool Answer(Dictionary<IntPtr, Kept> texts, object instance, ref string result)
        {
            if (texts.Count == 0 || instance is not Il2CppObjectBase owner) return true;
            if (!texts.TryGetValue(owner.Pointer, out var kept)) return true;
            result = kept.Text;
            return false;
        }
    }
}

using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Framework;
using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>
    /// Give an NPC the first and last name a mod wrote into its BasicInfo, now that the game reads both from its
    /// localization tables.
    /// </summary>
    /// <remarks>
    /// THE HALF OF THE BRIDGE THAT HOLDS THE VALUE, like <see cref="LocalizedTextOverrides"/>. 0.4.7's BasicInfo
    /// had the strings FirstName and LastName and the flag HasLastName, and NPC read them on every use
    /// (BasicInfo.cs:8-12, NPC.cs:190-205 on 0.4.7f12). 0.4.8's has two LocalizedStrings; NPC copies their text
    /// into its own FirstName and LastName once, in ApplyNPCData, and joins them in GetLongDisplayName and
    /// GetTwoLineDisplayName (NPC.cs:530-531, :812-828 on 0.4.8f4). The plugin puts the old members back as a
    /// doorway (Bridges/Steps/S0_4_7f12_To_0_4_8f3/Reshaped.cs); this keeps the strings per BasicInfo.
    ///
    /// The kept name is written to the NPC when the game applies its data, and at once when a mod names an NPC
    /// that already has it. The two joined names are answered here because the game asks its own BasicInfo
    /// whether there is a last name. GetShortDisplayName is not patched: it only returns FirstName, and a body
    /// that small can share its address with others.
    ///
    /// GetCopy carries the names over, because the game works on a copy of the data a prefab holds.
    /// </remarks>
    internal sealed class NpcNameOverrides : Fix
    {
        internal override string Id => "npc-names";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.8";
        internal override bool Early => true;

        internal override string What => "NPCs a mod makes or renames show the name the mod gave them";

        internal override string StandsDownBecause
            => "an NPC a mod names through its BasicInfo shows an empty name, or the game's.";

        private sealed class Names
        {
            internal BasicInfo Owner;            // held so the address is not given to another object
            internal string First, Last;
            internal bool? HasLast;
        }

        private static readonly Dictionary<IntPtr, Names> Kept = new();
        private static MelonLogger.Instance _log;
        private static MethodInfo _setFirst, _setLast;
        private static bool _said;

        internal override bool Apply(MelonLogger.Instance log)
        {
            _log = log;
            var info = typeof(BasicInfo);

            // A slot exists only for a member a mod on this machine names.
            bool any = Fill(info, "<polyfill>set_FirstName", new Action<object, object>((self, value) => Keep(self, n => n.First = value as string)))
                     | Fill(info, "<polyfill>set_LastName", new Action<object, object>((self, value) => Keep(self, n => n.Last = value as string)))
                     | Fill(info, "<polyfill>set_HasLastName", new Action<object, object>((self, value) => Keep(self, n => n.HasLast = value as bool?)))
                     | Fill(info, "<polyfill>get_FirstName", new Func<object, object>(self => Read(self, "LocalizedFirstName", n => n.First)))
                     | Fill(info, "<polyfill>get_LastName", new Func<object, object>(self => Read(self, "LocalizedLastName", n => n.Last)));
            if (!any)
            {
                log.Msg("[fix] npc-names: no installed mod names an NPC through BasicInfo, nothing to do.");
                return false;
            }

            _setFirst = AccessTools.PropertySetter(typeof(NPC), "FirstName");
            _setLast = AccessTools.PropertySetter(typeof(NPC), "LastName");
            var apply = AccessTools.DeclaredMethod(typeof(NPC), "ApplyNPCData");
            var longName = AccessTools.DeclaredMethod(typeof(NPC), "GetLongDisplayName");
            var twoLines = AccessTools.DeclaredMethod(typeof(NPC), "GetTwoLineDisplayName");
            var copy = AccessTools.DeclaredMethod(info, nameof(BasicInfo.GetCopy));
            foreach (var (part, name) in new (object, string)[]
                     {
                         (_setFirst, "NPC.FirstName"), (_setLast, "NPC.LastName"), (apply, "NPC.ApplyNPCData"),
                         (longName, "NPC.GetLongDisplayName"), (twoLines, "NPC.GetTwoLineDisplayName"),
                         (copy, "BasicInfo.GetCopy"),
                     })
                if (part == null)
                {
                    log.Warning($"[fix] npc-names: {name} is not on this build, so a name a mod gives an NPC is not shown.");
                    return false;
                }

            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes.npc-names");
            harmony.Patch(copy, postfix: new HarmonyMethod(typeof(NpcNameOverrides), nameof(Copied)));
            harmony.Patch(apply, postfix: new HarmonyMethod(typeof(NpcNameOverrides), nameof(Applied)));
            harmony.Patch(longName, prefix: new HarmonyMethod(typeof(NpcNameOverrides), nameof(LongName)));
            harmony.Patch(twoLines, prefix: new HarmonyMethod(typeof(NpcNameOverrides), nameof(TwoLines)));
            log.Msg("[fix] npc-names: NPCs answer the first and last name a mod writes to their BasicInfo.");
            return true;
        }

        private static bool Fill(Type info, string slot, Delegate with)
        {
            var field = info.GetField(slot, BindingFlags.Public | BindingFlags.Static);
            if (field == null) return false;
            field.SetValue(null, with);
            return true;
        }

        private static void Keep(object self, Action<Names> write)
        {
            try
            {
                if (self is not BasicInfo info || info.Pointer == IntPtr.Zero)
                {
                    _log?.Warning("[fix] npc-names: a mod named an NPC whose BasicInfo is gone; nothing was kept.");
                    return;
                }
                if (!Kept.TryGetValue(info.Pointer, out var names)) Kept[info.Pointer] = names = new Names { Owner = info };
                write(names);
                if (!_said && names.First != null)
                {
                    _said = true;
                    _log?.Msg($"[fix] npc-names: kept the first NPC name a mod wrote (\"{names.First}\").");
                }

                foreach (var npc in NPCManager.NPCRegistry)
                    if (npc != null && Of(npc) == names) Write(npc, names);
            }
            catch (Exception e)
            {
                _log?.Error("[fix] npc-names: could not keep a name: " + e);
            }
        }

        /// <summary>The kept string, or the game's localized one when no mod wrote this name.</summary>
        private static object Read(object self, string localized, Func<Names, string> kept)
        {
            try
            {
                if (self is not BasicInfo info) return null;
                if (Kept.TryGetValue(info.Pointer, out var names) && kept(names) is string text) return text;

                var source = AccessTools.Property(typeof(BasicInfo), localized)?.GetValue(info);
                if (source == null) return string.Empty;
                if (AccessTools.PropertyGetter(source.GetType(), "IsEmpty")?.Invoke(source, null) is true) return string.Empty;
                return AccessTools.Method(source.GetType(), "GetLocalizedString", Type.EmptyTypes)?.Invoke(source, null) as string;
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] npc-names: could not read {localized}: " + e);
                return null;
            }
        }

        private static Names Of(NPC npc)
        {
            var info = npc?.NPCData?.BasicInfo;
            return info != null && Kept.TryGetValue(info.Pointer, out var names) ? names : null;
        }

        private static void Write(NPC npc, Names names)
        {
            if (names.First != null) _setFirst.Invoke(npc, new object[] { names.First });
            if (names.Last != null) _setLast.Invoke(npc, new object[] { names.Last });
        }

        private static void Copied(BasicInfo __instance, BasicInfo __result)
        {
            if (Kept.Count == 0 || __instance == null || __result == null) return;
            if (Kept.TryGetValue(__instance.Pointer, out var names))
                Kept[__result.Pointer] = new Names { Owner = __result, First = names.First, Last = names.Last, HasLast = names.HasLast };
        }

        private static void Applied(NPC __instance)
        {
            try
            {
                if (Kept.Count > 0 && Of(__instance) is { } names) Write(__instance, names);
            }
            catch (Exception e)
            {
                _log?.Error("[fix] npc-names: could not name an NPC: " + e);
            }
        }

        private static bool LongName(NPC __instance, ref string __result) => Join(__instance, " ", ref __result);
        private static bool TwoLines(NPC __instance, ref string __result) => Join(__instance, "\n", ref __result);

        /// <summary>First and last name as the game joins them, with the mod's word on whether there is a last one.</summary>
        private static bool Join(NPC npc, string between, ref string result)
        {
            if (Kept.Count == 0 || Of(npc) is not { } names) return true;
            bool hasLast = names.HasLast ?? npc.NPCData.BasicInfo.HasLastName;
            result = hasLast ? npc.FirstName + between + npc.LastName : npc.FirstName;
            return false;
        }
    }
}

using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Framework;
using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>NPCs that mods create get the empty lists of alternative looks 0.4.9 expects.</summary>
    /// <remarks>
    /// 0.4.9 added <c>AlternativeAppearances</c> and <c>AlternativeOutfits</c> to an NPC's appearance data
    /// (Appearance.cs:28-29 on 0.4.9f5) and searches them by label. The game's own NPCs load them from their assets.
    /// Data a mod builds in code leaves both null, S1API 3.3.0 included, so the search has nothing to walk. An empty
    /// list is the answer such an NPC would give: no other look.
    ///
    /// The members are looked up by name because the build references are older than 0.4.9.
    /// </remarks>
    internal sealed class NpcAlternativeLooks : Fix
    {
        internal override string Id => "npc-alternative-looks";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.9";
        internal override bool Armed => true;
        internal override string What => "NPCs that mods add have the outfit lists the game looks through";
        internal override string StandsDownBecause => "NPCs that mods add can fail to load";

        private static MelonLogger.Instance _log;
        private static readonly List<PropertyInfo> Lists = new();

        internal override bool Apply(MelonLogger.Instance log)
        {
            Lists.Clear();
            foreach (string name in new[] { "AlternativeAppearances", "AlternativeOutfits" })
            {
                var list = AccessTools.Property(typeof(Appearance), name);
                if (list != null) Lists.Add(list);
            }
            var initialize = AccessTools.Method(typeof(NPC), "InitializeNPC", new[] { typeof(NPCData) });
            if (Lists.Count == 0 || initialize == null)
            {
                log.Warning("[fix] npc-alternative-looks: the lists or NPC.InitializeNPC are not there; nothing is changed.");
                return false;
            }

            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(initialize, prefix: new HarmonyMethod(typeof(NpcAlternativeLooks), nameof(BeforeInitialize)));

            // Data can also be swapped after the NPC was set up, so the search itself is covered too.
            foreach (string name in new[] { "TryGetAlternativeAppearance", "TryGetAlternativeOutfit" })
            {
                var search = AccessTools.Method(typeof(Appearance), name);
                if (search != null)
                    harmony.Patch(search, prefix: new HarmonyMethod(typeof(NpcAlternativeLooks), nameof(BeforeSearch)));
            }
            return true;
        }

        private static void BeforeInitialize(NPCData __0) => Fill(__0?.Appearance);

        private static void BeforeSearch(Appearance __instance) => Fill(__instance);

        private static void Fill(Appearance appearance)
        {
            if (appearance == null) return;
            try
            {
                foreach (var list in Lists)
                {
                    if (list.GetValue(appearance) != null) continue;
                    // The interop array types all have a constructor that takes the length as a long.
                    list.SetValue(appearance, Activator.CreateInstance(list.PropertyType, 0L));
                    Fixes.Acted("npc-alternative-looks", _log);
                }
            }
            catch (Exception e)
            {
                _log.Error($"[fix] npc-alternative-looks: an NPC keeps its missing lists: {e}");
                Fixes.Record("npc-alternative-looks", "filling the lists failed: " + e.GetBaseException().Message);
            }
        }
    }
}

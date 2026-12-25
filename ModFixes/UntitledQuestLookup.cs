using HarmonyLib;
using Il2CppScheduleOne.Quests;
using MelonLoader;
using UnityEngine;

namespace Polyfill.ModFixes
{
    /// <summary>The game finds its quests again when a mod has added one without a localized title.</summary>
    /// <remarks>
    /// On 0.4.8 <c>Quest.GetQuest</c> compares <c>EnglishTitle</c>, which reads the localized title of every quest it
    /// passes. A quest a mod built for 0.4.7 only carries the old <c>title</c> field, so reading it throws, and every
    /// lookup behind that quest fails with it: the game's own quest setters and conditions included. The lookup here
    /// reads each quest on its own and falls back to the old field, which is what 0.4.7 compared.
    /// </remarks>
    internal sealed class UntitledQuestLookup : Fix
    {
        internal override string Id => "quest-lookup";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.8";
        internal override string What => "the game finds its quests although a mod added one without a title";
        internal override string StandsDownBecause => "a mod's quest without a title can stop the game's quests";

        private static MelonLogger.Instance _log;
        private static System.Reflection.MethodInfo _english;
        private static readonly HashSet<string> _named = new();

        internal override bool Apply(MelonLogger.Instance log)
        {
            var lookup = AccessTools.Method(typeof(Quest), "GetQuest", new[] { typeof(string) });
            _english = AccessTools.PropertyGetter(typeof(Quest), "EnglishTitle");
            if (lookup == null || _english == null)
            {
                log.Warning("[fix] quest-lookup: Quest.GetQuest or Quest.EnglishTitle is not there; the game's lookup is left as it is.");
                return false;
            }

            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(lookup, prefix: new HarmonyMethod(typeof(UntitledQuestLookup), nameof(Find)));
            return true;
        }

        private static bool Find(string questName, ref Quest __result)
        {
            try
            {
                __result = null;
                var quests = Quest.Quests;
                if (quests == null || questName == null) return false;
                for (int i = 0; i < quests.Count; i++)
                {
                    var quest = quests[i];
                    if (quest == null || !string.Equals(TitleOf(quest), questName, StringComparison.OrdinalIgnoreCase)) continue;
                    __result = quest;
                    break;
                }
                return false;
            }
            catch (Exception e)
            {
                _log.Error($"[fix] quest-lookup: looking for \"{questName}\" failed, the game's lookup runs instead: {e}");
                Fixes.Record("quest-lookup", "lookup failed: " + e.GetBaseException().Message);
                return true;
            }
        }

        private static string TitleOf(Quest quest)
        {
            try { return (string)_english.Invoke(quest, null); }
            catch (Exception e)
            {
                string old = quest.title;
                if (_named.Add(quest.name + "|" + old))
                    _log.Warning($"[fix] quest-lookup: the quest \"{old}\" on \"{quest.name}\" has no localized title "
                               + $"({e.GetBaseException().GetType().Name}). Report this to the author of the mod that adds it.");
                return old;
            }
        }

#if DEBUG
        /// <summary>Puts a quest without any title in front of the list and looks up a quest behind it.</summary>
        internal static void Command(string _)
        {
            var holder = new GameObject("Polyfill_UntitledQuest");
            holder.SetActive(false);
            var broken = holder.AddComponent<Quest>();
            var quests = Quest.Quests;
            string wanted = quests.Count > 0 ? TitleOf(quests[quests.Count - 1]) : "none";
            quests.Insert(0, broken);
            try
            {
                var found = Quest.GetQuest(wanted);
                _log?.Msg($"[fix] quest-lookup check: \"{wanted}\" among {quests.Count} quests -> {(found == null ? "not found" : "found")}");
            }
            catch (Exception e)
            {
                MelonLogger.Msg($"quest-lookup check: \"{wanted}\" threw {e.GetBaseException().Message}");
            }
            finally
            {
                quests.Remove(broken);
                UnityEngine.Object.Destroy(holder);
            }
        }
#endif
    }
}

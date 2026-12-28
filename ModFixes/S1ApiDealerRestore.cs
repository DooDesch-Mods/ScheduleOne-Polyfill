using System.Collections;
using HarmonyLib;
using Il2CppFishNet.Connection;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using MelonLoader;
using UnityEngine;

namespace Polyfill.ModFixes
{
    /// <summary>
    /// A hired dealer added by a mod keeps its customers, cash, deals and goods after a reload.
    /// </summary>
    /// <remarks>
    /// Since 0.4.8 <c>Dealer.SetIsRecruited</c> reads its greeting through <c>NPC.DialogueHandler</c>, which the
    /// NPC's <c>Awake</c> assigns. S1API loads a dealer it created before the network spawn runs <c>Awake</c>, so
    /// the call throws, and S1API's Dealer_Load_Prefix calls it first inside one try block: cash, customers,
    /// contracts and overflow items are skipped, and the next save stores them empty. The call sets
    /// <c>IsRecruited</c> before it throws, so the later call from <c>Awake</c> returns early and the dealer never
    /// gets its trade, cash and customer choices (ifBars/S1API#557).
    ///
    /// The prefix leaves the call out while there is no handler and only sets the flag, so S1API restores the
    /// rest and a save made before the spawn still says recruited. Once the dealer is spawned, the flag is
    /// cleared and the game's own call runs.
    ///
    /// <c>Awake</c> also throws away the items S1API has loaded by then: <c>Dealer.Awake</c> replaces the overflow
    /// slots, and <c>NPC.InitializeNPC</c> clears the inventory of an NPC that already has its data. Both are
    /// written back after the spawn.
    /// </remarks>
    internal sealed class S1ApiDealerRestore : Fix
    {
        internal override string Id => "s1api-dealer-restore";
        internal override string Mod => "S1API";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.8";

        // Only a save with a hired dealer from a mod gets here.
        internal override bool Armed => true;

        internal override string What
            => "hired dealers added by mods keep their customers, cash, deals and items after a reload";

        internal override string StandsDownBecause
            => "a hired dealer added through S1API loses its customers and cash when a save is loaded.";

        // S1API's own repair of the same load; with it there is nothing left to do here.
        private const string TheirRepair = "S1API.Internal.Entities.DealerLoadRestorePolicy";
        private const float SpawnWaitSeconds = 120f;

        private static MelonLogger.Instance _log;
        private static readonly HashSet<IntPtr> Waiting = new();

        internal override bool Apply(MelonLogger.Instance log)
        {
            _log = log;

            if (AccessTools.TypeByName(TheirRepair) != null)
            {
                log.Msg($"[fix] {Id}: this S1API restores hired dealers itself, nothing to do.");
                return false;
            }

            var target = AccessTools.DeclaredMethod(typeof(Dealer), nameof(Dealer.SetIsRecruited),
                                                    new[] { typeof(NetworkConnection) });
            if (target == null)
            {
                log.Warning($"[fix] {Id}: Dealer.SetIsRecruited(NetworkConnection) is not in this game, so hired "
                          + "dealers added by mods can still lose their customers and cash after a reload.");
                return false;
            }

            new HarmonyLib.Harmony("doodesch.polyfill.s1apidealerrestore").Patch(target,
                prefix: new HarmonyMethod(typeof(S1ApiDealerRestore), nameof(Hold)));
            return true;
        }

        private static bool Hold(Dealer __instance)
        {
            try
            {
                if (__instance == null || __instance.DialogueHandler != null) return true;

                __instance.IsRecruited = true;
                if (Waiting.Add(__instance.Pointer))
                    MelonCoroutines.Start(RecruitAfterSpawn(__instance, __instance.ID));
                Fixes.Acted("s1api-dealer-restore", _log);
                return false;
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] s1api-dealer-restore: could not hold back the early recruit call "
                          + $"({e.GetType().Name}: {e.Message}), so this dealer may lose its customers and cash.");
                return true;
            }
        }

        private static IEnumerator RecruitAfterSpawn(Dealer dealer, string id)
        {
            var pointer = dealer.Pointer;

            // S1API loads both sets of items right after the held call, in the same frame.
            yield return null;
            var overflow = Items(OverflowSlots(dealer, id));
            var inventory = Items(InventorySlots(dealer, id));

            float deadline = Time.realtimeSinceStartup + SpawnWaitSeconds;
            while (dealer != null && !Spawned(dealer) && Time.realtimeSinceStartup < deadline)
                yield return null;

            Waiting.Remove(pointer);
            if (dealer == null)
            {
                _log?.Msg($"[fix] s1api-dealer-restore: '{id}' was removed before it spawned, nothing to finish.");
                yield break;
            }
            if (!Spawned(dealer))
            {
                _log?.Warning($"[fix] s1api-dealer-restore: '{id}' did not spawn within {SpawnWaitSeconds:0} s. It "
                            + "stays hired, but its dealer choices are missing until the save is loaded again.");
                yield break;
            }

            int written = WriteBack(overflow, OverflowSlots(dealer, id), "overflow items", id)
                        + WriteBack(inventory, InventorySlots(dealer, id), "inventory", id);
            try
            {
                // The game's call does nothing while the flag is set.
                dealer.IsRecruited = false;
                dealer.SetIsRecruited(null);
                _log?.Msg($"[fix] s1api-dealer-restore: '{id}' is hired again after the load "
                        + $"({written} item stack(s) written back).");
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] s1api-dealer-restore: recruiting '{id}' after the spawn failed "
                          + $"({e.GetType().Name}: {e.Message}), so its dealer choices are missing.");
            }
            finally
            {
                if (!dealer.IsRecruited) dealer.IsRecruited = true;
            }
        }

        private static bool Spawned(Dealer dealer) => dealer.DialogueHandler != null && dealer.IsServerInitialized;

        private static ItemSlot[] OverflowSlots(Dealer dealer, string id)
            => Read(() => dealer.overflowSlots?.ToArray(), "overflow slots", id);

        private static ItemSlot[] InventorySlots(Dealer dealer, string id)
            => Read(() => dealer.GetComponent<NPCInventory>()?.ItemSlots?.ToArray(), "inventory slots", id);

        private static ItemSlot[] Read(Func<ItemSlot[]> read, string what, string id)
        {
            try
            {
                return read() ?? Array.Empty<ItemSlot>();
            }
            catch (Exception e)
            {
                _log?.Warning($"[fix] s1api-dealer-restore: the {what} of '{id}' could not be read "
                            + $"({e.GetType().Name}: {e.Message}), so items in them may be lost.");
                return Array.Empty<ItemSlot>();
            }
        }

        // The items themselves, because Awake empties or replaces the slots that hold them.
        private static ItemInstance[] Items(ItemSlot[] slots) => slots.Select(s => s?.ItemInstance).ToArray();

        /// <summary>Puts the loaded items back slot by slot, as the game's own load does.</summary>
        private static int WriteBack(ItemInstance[] loaded, ItemSlot[] slots, string what, string id)
        {
            int written = 0;
            try
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] == null) continue;
                    if (i >= slots.Length || slots[i] == null)
                    {
                        _log?.Warning($"[fix] s1api-dealer-restore: '{id}' has no slot {i} for its {what} any more, "
                                    + $"so {loaded[i].ID} is lost.");
                        continue;
                    }
                    if (slots[i].ItemInstance?.Pointer == loaded[i].Pointer) continue;
                    slots[i].SetStoredItem(loaded[i]);
                    written++;
                }
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] s1api-dealer-restore: writing back the {what} of '{id}' stopped after {written} "
                          + $"({e.GetType().Name}: {e.Message}).");
            }
            return written;
        }
    }
}

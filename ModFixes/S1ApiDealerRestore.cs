using System.Collections;
using HarmonyLib;
using Il2CppFishNet.Connection;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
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
    /// <c>Dealer.Awake</c> also replaces the overflow slots S1API has filled by then, so their items are moved
    /// into the new slots.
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
            => "hired dealers added by mods keep their customers, cash and deals after a reload";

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

            // S1API fills the overflow slots right after the held call, in the same frame.
            yield return null;
            var loaded = Slots(dealer, id);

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

            int moved = MoveOverflow(dealer, loaded, id);
            try
            {
                // The game's call does nothing while the flag is set.
                dealer.IsRecruited = false;
                dealer.SetIsRecruited(null);
                _log?.Msg($"[fix] s1api-dealer-restore: '{id}' is hired again after the load "
                        + $"({moved} overflow item(s) moved).");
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

        private static ItemSlot[] Slots(Dealer dealer, string id)
        {
            try
            {
                return dealer == null || dealer.overflowSlots == null
                    ? Array.Empty<ItemSlot>()
                    : dealer.overflowSlots.ToArray();
            }
            catch (Exception e)
            {
                _log?.Warning($"[fix] s1api-dealer-restore: the overflow slots of '{id}' could not be read "
                            + $"({e.GetType().Name}: {e.Message}).");
                return Array.Empty<ItemSlot>();
            }
        }

        private static int MoveOverflow(Dealer dealer, ItemSlot[] loaded, string id)
        {
            int moved = 0;
            try
            {
                var now = Slots(dealer, id);
                for (int i = 0; i < loaded.Length && i < now.Length; i++)
                {
                    if (loaded[i] == null || now[i] == null || loaded[i].Pointer == now[i].Pointer) continue;
                    var item = loaded[i].ItemInstance;
                    if (item == null || now[i].ItemInstance != null) continue;
                    now[i].SetStoredItem(item);
                    moved++;
                }
            }
            catch (Exception e)
            {
                _log?.Error($"[fix] s1api-dealer-restore: moving the overflow items of '{id}' stopped after {moved} "
                          + $"({e.GetType().Name}: {e.Message}).");
            }
            return moved;
        }
    }
}

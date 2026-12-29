using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(DealerRestoreProbe.Probe), "DealerRestoreProbe", "1.0.0", "DooDesch")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace DealerRestoreProbe
{
    /// <summary>
    /// Console commands that hire a dealer, fill everything its save data holds, and print it as one line:
    /// <c>dealerprobe setup &lt;npc id&gt; &lt;cash&gt;</c> and <c>dealerprobe dump &lt;npc id&gt;</c>.
    /// Changes the loaded save; use a test copy.
    /// </summary>
    public sealed class Probe : MelonMod
    {
        private static MelonLogger.Instance _log;
        private static int _frame = -1;
        private static string _line = "";

        public override void OnInitializeMelon()
        {
            _log = LoggerInstance;
            int patched = 0;
            foreach (var method in AccessTools.GetDeclaredMethods(typeof(Il2CppScheduleOne.Console))
                                              .Where(m => m.Name == "SubmitCommand"))
            {
                var type = method.GetParameters().FirstOrDefault()?.ParameterType;
                string prefix = type == typeof(string) ? nameof(OnText)
                    : type == typeof(Il2CppSystem.Collections.Generic.List<string>) ? nameof(OnList) : null;
                if (prefix == null) continue;
                HarmonyInstance.Patch(method, prefix: new HarmonyMethod(typeof(Probe), prefix));
                patched++;
            }
            _log.Msg($"[dealerprobe] ready, {patched} console overload(s) patched");
        }

        private static bool OnText(string __0) => !Handle((__0 ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));

        private static bool OnList(Il2CppSystem.Collections.Generic.List<string> __0)
        {
            var words = new List<string>();
            for (int i = 0; __0 != null && i < __0.Count; i++) words.Add(__0[i]);
            return !Handle(words.ToArray());
        }

        private static bool Handle(string[] words)
        {
            if (words.Length == 0 || !words[0].Equals("dealerprobe", StringComparison.OrdinalIgnoreCase)) return false;

            // Both overloads can fire for one submission.
            string line = string.Join(" ", words);
            if (_frame == Time.frameCount && _line == line) return true;
            _frame = Time.frameCount;
            _line = line;

            try
            {
                if (words.Length < 3) { _log.Error("[dealerprobe] usage: dealerprobe setup|dump <npc id> [cash]"); return true; }
                var npc = NPCManager.GetNPC(words[2]);
                var dealer = npc == null ? null : npc.GetComponent<Dealer>();
                if (dealer == null) { _log.Error($"[dealerprobe] no dealer '{words[2]}'"); return true; }
                if (words[1] == "setup") Setup(dealer, float.Parse(words[3], CultureInfo.InvariantCulture));
                Dump(dealer);
            }
            catch (Exception e) { _log.Error($"[dealerprobe] '{line}' threw {e}"); }
            return true;
        }

        private static void Setup(Dealer dealer, float cash)
        {
            if (!dealer.IsRecruited) dealer.InitialRecruitment();
            // SetCash is a server call, which the game drops while a fresh dealer's client side is not up yet.
            dealer.RpcLogic___SetCash_431000436(cash);

            var free = UnityEngine.Object.FindObjectsOfType<Customer>()
                .Where(c => c.NPC != null && c.AssignedDealer == null && c.NPC.RelationData.Unlocked)
                .OrderBy(c => c.NPC.ID, StringComparer.Ordinal).ToList();

            dealer.Inventory.InsertItem(Registry.GetItem("cuke").GetDefaultInstance(2));
            dealer.overflowSlots[0].SetStoredItem(Registry.GetItem("banana").GetDefaultInstance(3));

            foreach (var customer in free.Take(3))
            {
                if (dealer.ActiveContracts.Count > 0) break;
                try
                {
                    customer.ForceDealOffer();
                    var contract = customer.ContractAccepted(EDealWindow.Night, false, dealer);
                    if (contract != null) dealer.AddContract(contract);
                }
                catch (Exception e) { _log.Warning($"[dealerprobe] no deal from {customer.NPC.ID}: {e.GetType().Name}: {e.Message}"); }
            }

            // After the deal: an offer from an assigned customer goes to the dealer itself.
            foreach (var customer in free.Take(3)) dealer.AddCustomer_Server(customer.NPC.ID);
        }

        private static void Dump(Dealer dealer)
        {
            var customers = new List<string>();
            for (int i = 0; i < dealer.AssignedCustomers.Count; i++) customers.Add(dealer.AssignedCustomers[i].NPC.ID);
            customers.Sort(StringComparer.Ordinal);

            var contracts = new List<string>();
            for (int i = 0; i < dealer.ActiveContracts.Count; i++) contracts.Add(dealer.ActiveContracts[i].GUID.ToString());
            contracts.Sort(StringComparer.Ordinal);

            var inventory = new List<ItemSlot>();
            for (int i = 0; i < dealer.Inventory.ItemSlots.Count; i++) inventory.Add(dealer.Inventory.ItemSlots[i]);

            var controller = dealer.DialogueController;
            _log.Msg($"[dealerprobe] DUMP id={dealer.ID} recruited={dealer.IsRecruited} "
                   + $"cash={dealer.Cash.ToString("0.##", CultureInfo.InvariantCulture)} "
                   + $"customers={Join(customers)} contracts={Join(contracts)} "
                   + $"overflow={Items(dealer.overflowSlots)} inventory={Items(inventory)} "
                   + $"choices={(controller == null ? -1 : controller.Choices.Count)} "
                   + $"greetings={(controller == null ? -1 : controller.GreetingOverrides.Count)} "
                   + $"spawned={dealer.IsServerInitialized} END");
        }

        private static string Items(IEnumerable<ItemSlot> slots)
            => Join(slots.Where(s => s?.ItemInstance != null).Select(s => $"{s.ItemInstance.ID}x{s.Quantity}")
                         .OrderBy(s => s, StringComparer.Ordinal).ToList());

        private static string Join(List<string> parts) => parts.Count == 0 ? "-" : string.Join(",", parts);
    }
}

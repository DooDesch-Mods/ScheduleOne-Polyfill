using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Messages;
using MelonLoader;
using UnityEngine;
using Registry = Il2CppScheduleOne.Registry;
using Text = UnityEngine.UI.Text;
using TMP_Text = Il2CppTMPro.TMP_Text;

namespace Polyfill.ModFixes
{
    /// <summary>SkillTree's numbers reach the screens that changed to TextMesh Pro, and its stack sizes apply.</summary>
    /// <remarks>
    /// The bridges hand SkillTree a UI.Text nobody sees for the labels 0.4.8 turned into TextMeshProUGUI. What it
    /// writes there is copied to the game's label after each of its patches. Its dealer screen looks a customer's
    /// name up as a UI.Text in the hierarchy, and its stack size pass reads <c>name</c> from every entry of the
    /// registry's list, the backing array included, and stops the whole skill setup at a destroyed one.
    /// </remarks>
    internal sealed class SkillTreeTextMeshPro : Fix
    {
        internal override string Id => "skilltree-labels";
        internal override string Mod => "SkillTree";
        internal override string ModVersions => "3.4.1";
        internal override string GameVersions => ">=0.4.8";
        internal override string What => "SkillTree's ATM, order and dealer screens and its stack sizes work";
        internal override string StandsDownBecause => "SkillTree's ATM, order and dealer screens and stack sizes can fail";

        private static MelonLogger.Instance _log;
        private static MethodInfo _multiplier, _maxCustomers, _expand;
        private static FieldInfo _stacks;

        internal override bool Apply(MelonLogger.Instance log)
        {
            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            const string mod = "SkillTree.Core.";

            var modifiers = AccessTools.TypeByName(mod + "Skills.SkillModifiers");
            var cache = AccessTools.TypeByName(mod + "Cache");
            _multiplier = modifiers == null ? null : AccessTools.Method(modifiers, "GetInventoryStackSizeMultiplier");
            _maxCustomers = modifiers == null ? null : AccessTools.Method(modifiers, "GetMaxCustomers");
            _expand = AccessTools.Method(AccessTools.TypeByName(mod + "Patches.Logistician.DealerPatches"), "CheckAndExpandUI");
            _stacks = cache == null ? null : AccessTools.Field(cache, "OriginalItemStackSize");

            var atm = AccessTools.TypeByName(mod + "Patches.Hustler.ATMPatches");
            var supplier = AccessTools.TypeByName(mod + "Patches.Logistician.SupplierPatches");
            var dealer = AccessTools.TypeByName(mod + "Patches.Logistician.DealerPatches");
            var stacks = AccessTools.TypeByName(mod + "Patches.Enforcer.ItemStackPatches");

            int done = 0;
            done += Patch(harmony, atm, "PrefixSetSelected", postfix: nameof(AfterAtm));
            done += Patch(harmony, atm, "PostfixUpdate", postfix: nameof(AfterAtm));
            done += Patch(harmony, supplier, "Patch_CartChanged", postfix: nameof(AfterCart));
            if (_expand != null && _maxCustomers != null)
                done += Patch(harmony, dealer, "SetDisplayedDealer_Postfix", prefix: nameof(ShowDealer));
            else
                log.Warning($"[fix] {Id}: SkillTree's customer limit or its dealer screen setup is not there; the dealer screen is left as it is.");
            if (_multiplier != null && _stacks != null)
                done += Patch(harmony, stacks, "SetItemStackSize", prefix: nameof(SetStackSizes));
            else
                log.Warning($"[fix] {Id}: SkillTree's stack multiplier or its original stack sizes are not there; its stack size pass is left as it is.");
            return done > 0;
        }

        private int Patch(HarmonyLib.Harmony harmony, Type type, string name, string prefix = null, string postfix = null)
        {
            var target = type == null ? null : AccessTools.Method(type, name);
            if (target == null)
            {
                _log.Warning($"[fix] {Id}: SkillTree's {name} is not there; it is left as it is.");
                return 0;
            }
            if (!Patchable.Check(target, Id, _log)) return 0;
            harmony.Patch(target,
                prefix: prefix == null ? null : new HarmonyMethod(typeof(SkillTreeTextMeshPro), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(SkillTreeTextMeshPro), postfix));
            return 1;
        }

        private static void AfterAtm(ATMInterface __0)
        {
            Mirror(__0, "amountLabelText", color: false);
            Mirror(__0, "depositLimitText", color: true);
        }

        private static void AfterCart(PhoneShopInterface __0) => Mirror(__0, "OrderTotalLabel", color: true);

        /// <summary>
        /// Moves what SkillTree wrote into the stand-in over to the game's label.
        /// </summary>
        /// <remarks>
        /// Both getters have one name and differ in what they return, so they are picked by that. The stand-in is
        /// emptied, so a text is copied once and the game's own stays when SkillTree writes nothing.
        /// </remarks>
        private static void Mirror(object screen, string label, bool color)
        {
            try
            {
                if (screen == null) return;
                Text written = null;
                TMP_Text shown = null;
                foreach (var method in screen.GetType().GetMethods())
                {
                    if (method.Name != "get_" + label) continue;
                    if (method.ReturnType == typeof(Text)) written = (Text)method.Invoke(screen, null);
                    else if (typeof(TMP_Text).IsAssignableFrom(method.ReturnType)) shown = (TMP_Text)method.Invoke(screen, null);
                }
                if (written == null || shown == null || string.IsNullOrEmpty(written.text)) return;
                shown.text = written.text;
                if (color) shown.color = written.color;
                written.text = "";
            }
            catch (Exception e) { Failed("copying " + label, e); }
        }

        /// <summary>SkillTree's dealer screen, with the customer's name written to whichever label is there.</summary>
        private static bool ShowDealer(DealerManagementApp __0, Dealer __1)
        {
            try
            {
                var app = __0;
                var dealer = __1;
                if (app == null || dealer == null) return false;
                _expand.Invoke(null, new object[] { app });
                int max = (int)_maxCustomers.Invoke(null, null);
                var assign = app.AssignCustomerButton;
                if (assign != null)
                {
                    assign.gameObject.SetActive(dealer.AssignedCustomers.Count < max);
                    assign.transform.SetSiblingIndex(1);
                }
                // The game's heading counts against its own limit of ten. Game versions without this heading have
                // nothing to correct.
                var heading = app.GetType().GetProperty("_assignedCustomers")?.GetValue(app);
                if (heading != null)
                {
                    var replace = heading.GetType().GetMethod("SetReplacement");
                    if (replace != null) replace.Invoke(heading, new object[] { "{Max}", max.ToString() });
                    else _log.Warning("[fix] skilltree-labels: the dealer screen's heading cannot be changed; it shows the game's own limit.");
                }
                var entries = app.CustomerEntries;
                for (int i = 0; i < entries.Length; i++)
                {
                    var entry = entries[i];
                    if (i >= dealer.AssignedCustomers.Count) { entry.gameObject.SetActive(false); continue; }

                    var customer = dealer.AssignedCustomers[i];
                    entry.Find("Mugshot").GetComponent<UnityEngine.UI.Image>().sprite = customer.NPC.MugshotSprite;
                    var name = entry.Find("Name");
                    var mesh = name.GetComponent<TMP_Text>();
                    if (mesh == null) name.GetComponent<Text>().text = customer.NPC.FullName;
                    // The game's own label also names the district. Only a slot it has not filled gets the name.
                    else if (mesh.text == null || !mesh.text.StartsWith(customer.NPC.FullName)) mesh.text = customer.NPC.FullName;
                    var remove = entry.Find("Remove").GetComponent<UnityEngine.UI.Button>();
                    remove.onClick.RemoveAllListeners();
                    remove.onClick.AddListener((Action)(() =>
                    {
                        dealer.SendRemoveCustomer(customer.NPC.ID);
                        app.SetDisplayedDealer(dealer);
                    }));
                    entry.gameObject.SetActive(true);
                }
            }
            catch (Exception e) { Failed("showing a dealer", e); }
            return false;
        }

        /// <summary>SkillTree's stack size pass, over the items that are really there.</summary>
        private static bool SetStackSizes()
        {
            try
            {
                var registry = Singleton<Registry>.Instance;
                if (registry == null) return false;
                int multiplier = (int)_multiplier.Invoke(null, null);
                var original = (IDictionary<string, int>)_stacks.GetValue(null);
                var items = registry.GetAllItems();
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    if (item == null) continue;
                    string name = item.name;
                    if (!original.TryGetValue(name, out int limit)) original[name] = limit = item.StackLimit;
                    if (item.StackLimit > 1) item.StackLimit = limit * multiplier;
                }
            }
            catch (Exception e) { Failed("setting stack sizes", e); }
            return false;
        }

        private static void Failed(string what, Exception e)
        {
            _log.Error($"[fix] skilltree-labels: {what} failed: {e}");
            Fixes.Record("skilltree-labels", what + " failed: " + e.GetBaseException().Message);
        }
    }
}

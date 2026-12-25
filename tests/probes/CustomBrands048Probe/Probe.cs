using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Product.Packaging;
using MelonLoader;
using UnityEngine;
using Il2CppItems = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.ItemFramework.ItemInstance>;

[assembly: MelonInfo(typeof(CustomBrands048Probe.Probe), "CustomBrands048Probe", "1.0.0", "DooDesch")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace CustomBrands048Probe
{
    /// <summary>
    /// Drives Custom Brands' consume, dealer handover, deal popup and printer name hooks once a save is
    /// loaded, and logs one PASS or FAIL line for each. Changes the loaded save; use a test copy.
    /// </summary>
    public sealed class Probe : MelonMod
    {
        private bool _started;
        private Assembly _mod;

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            if (_started || sceneName != "Main") return;
            _started = true;
            MelonCoroutines.Start(Run());
        }

        private void Check(string name, bool ok, string detail)
        {
            var line = $"[cb048] {(ok ? "PASS" : "FAIL")} {name}: {detail}";
            if (ok) LoggerInstance.Msg(line);
            else LoggerInstance.Error(line);
        }

        private bool Step(string name, Action action)
        {
            try { action(); return true; }
            catch (Exception e) { Check(name, false, e.ToString()); return false; }
        }

        private Type Mod(string name) => _mod.GetTypes().First(t => t.Name == name);

        private int Held()
            => ((IDictionary)AccessTools.Field(Mod("OpenPackageAnimation"), "_hold").GetValue(null)).Count;

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(45f);
            _mod = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "CustomBrands");
            if (_mod == null) { Check("load", false, "CustomBrands is not loaded"); yield break; }

            ProductItemInstance product = null;
            Step("product", () =>
            {
                var designs = ((IEnumerable)AccessTools.Property(Mod("DesignStore"), "All")?.GetValue(null)
                    ?? (IEnumerable)AccessTools.Field(Mod("DesignStore"), "All").GetValue(null)).Cast<object>().ToList();
                var design = designs[0];
                var designId = (string)(AccessTools.Field(design.GetType(), "Id")?.GetValue(design)
                    ?? AccessTools.Property(design.GetType(), "Id").GetValue(design));
                var bases = (Array)(AccessTools.Field(Mod("Ids"), "Bases")?.GetValue(null)
                    ?? AccessTools.Property(Mod("Ids"), "Bases").GetValue(null));
                var id = (string)AccessTools.Method(Mod("Ids"), "DesignVariantId")
                    .Invoke(null, new[] { designId, bases.GetValue(0) });
                var packaging = Registry.GetItem(id).TryCast<PackagingDefinition>();
                var definition = Registry.GetItem("ogkush").TryCast<ProductDefinition>();
                product = definition.GetDefaultInstance(1).TryCast<ProductItemInstance>();
                product.SetPackaging(packaging);
                Check("product", product.PackagingID == id, $"ogkush in {product.PackagingID}");
            });
            if (product == null) yield break;

            var customers = UnityEngine.Object.FindObjectsOfType<Customer>().ToList();
            int before = Held();
            Step("consume", () =>
            {
                var behaviour = UnityEngine.Object.FindObjectsOfType<ConsumeProductBehaviour>(true)
                    .First(b => b.Npc != null && b.Npc.gameObject.activeInHierarchy);
                behaviour.ConsumeProduct_Client(product);
            });
            yield return new WaitForSeconds(1f);
            Check("consume", Held() > before, $"package routines held {before} -> {Held()}");

            Il2CppScheduleOne.Quests.Contract contract = null;
            Customer customer = null;
            foreach (var candidate in customers)
            {
                Step("offer", () => candidate.ForceDealOffer());
                yield return new WaitForSeconds(0.5f);
                Step("accept", () => contract = candidate.ContractAccepted(EDealWindow.Night, false, null));
                if (contract != null) { customer = candidate; break; }
            }
            if (contract == null) { Check("contract", false, $"none from {customers.Count} customers"); yield break; }

            before = Held();
            Step("dealer-handover", () =>
            {
                var behaviour = UnityEngine.Object.FindObjectsOfType<DealerAttendDealBehaviour>(true).First();
                behaviour.AssignContract(contract);
                behaviour.BeginHandover();
            });
            yield return new WaitForSeconds(1f);
            Check("dealer-handover", Held() > before, $"package routines held {before} -> {Held()}");

            Step("deal-popup", () =>
            {
                var items = new Il2CppItems();
                items.Add(product);
                customer.ProcessHandover(contract, items, true, true);
            });
            yield return new WaitForSeconds(2f);
            var texts = UnityEngine.Object.FindObjectsOfType<Il2CppTMPro.TextMeshProUGUI>()
                .Select(t => t.text).Where(t => !string.IsNullOrEmpty(t)).ToList();
            var popup = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.UI.DealCompletionPopup>();
            var shown = popup == null ? "" : string.Join(" | ",
                popup.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true)
                    .Where(t => t.gameObject.activeInHierarchy).Select(t => t.text));
            Check("deal-popup", shown.Length > 0, $"popup reads: {shown}");

            Step("printer-name", () =>
            {
                var flag = AccessTools.Field(Mod("GamePatches"), "_printerContext");
                flag.SetValue(null, true);
                var name = ConfigurableType.GetName((EConfigurableType)1);
                flag.SetValue(null, false);
                Check("printer-name", name == "Label Printer", $"GetName answers '{name}'");
            });
            LoggerInstance.Msg("[cb048] DONE");
        }
    }
}

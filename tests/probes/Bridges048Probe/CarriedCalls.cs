using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Effects;
using Il2CppScheduleOne.Interaction;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Management;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.NPCs.Relation;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Quests;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.UI.Shop;

namespace Bridges048Probe
{
    /// <summary>One method per bridge of Bridges/Steps/S0_4_7f12_To_0_4_8f3/Carried.cs, each naming the 0.4.7 member.</summary>
    internal static class CarriedCalls
    {
        private static bool Hunted(PlayerCrimeData data) => data.CurrentPursuitLevel != PlayerCrimeData.EPursuitLevel.None;
        private static bool Loading(LoadManager manager) => manager.LoadStatus != LoadManager.ELoadStatus.None;
        private static string Products(ProductList list) => list.GetCommaSeperatedString();

        private static string Route(MoveItemBehaviour move, TransitRoute route, ItemInstance item)
            => move.IsTransitRouteValid(route, item, out string reason) ? null : reason;

        private static string FolderName(ShopInterface shop) => shop.SaveFolderName;
        private static string FileName(ShopInterface shop) => shop.SaveFileName;
        private static void Code(ShopInterface shop) => shop.ShopCode = "probe";
        private static void Enforce(ShopListing listing) => listing.EnforceMinimumGameCreationVersion = false;
        private static void Minimum(ShopListing listing) => listing.MinimumGameCreationVersion = 0f;
        private static Il2CppSystem.Action Callback(Response response) => response.callback;
        private static void SetCallback(Response response) => response.callback = null;
        private static string EntryTitle(QuestEntry entry) => entry.Title;
        private static void Hide(HintDisplay hints) => hints.Hide();

        private static string MixName(NewMixScreen screen, Il2CppReferenceArray<Effect> effects)
            => screen.GenerateUniqueName(effects, EDrugType.Marijuana);

        private static string SavesPath(SaveManager saves) => saves.IndividualSavesContainerPath;
        private static string SaveName(SaveManager saves) => saves.SaveName;
        private static float DestroyTime() => InteractionManager.timeToDestroy;
        private static ERelationshipCategory Category() => RelationshipCategory.GetCategory(3f);
        private static UnityEngine.Color32 CategoryColor() => RelationshipCategory.GetColor(ERelationshipCategory.Loyal);
    }

    /// <summary>Names the method and no parameters, the way five published mods patch it.</summary>
    [HarmonyPatch(typeof(LoadManager), "ExitToMenu")]
    internal static class ExitToMenuPatch
    {
        private static void Prefix() => MelonLoader.MelonLogger.Msg("[bridges048] ExitToMenu patch ran");
    }
}

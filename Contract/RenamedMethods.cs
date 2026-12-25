namespace Polyfill.Contract
{
    /// <summary>
    /// Methods 0.4.6 renamed, so a patch aimed at the old name binds to the new one.
    /// </summary>
    /// <remarks>
    /// NOT THE SAME REPAIR AS A BRIDGE, and the difference is what a mod does with the name. A bridge
    /// writes the old method back so a CALL works; that is right for a call and wrong for a patch,
    /// because the game never calls the name Polyfill wrote - so a patch on it binds and never fires.
    ///
    /// Writing a hook and relaying from the replacement fixes the firing but not the meaning. Tweakables'
    /// prefix on <c>PackagingStation.Open</c> returns false to suppress the vanilla open; nothing that
    /// runs after the real method can suppress it. A prefix has to be a prefix ON THE REAL METHOD.
    ///
    /// So this table does not write anything. It redirects Harmony's own lookup: when a patch asks a type
    /// for a name the build no longer has, and the rename is on record here, the lookup answers with the
    /// method that took over. The patch then binds to what the game actually calls, and a prefix
    /// returning false suppresses it exactly as it always did.
    ///
    /// One rename per line, and each one carries where it was read. A guess here is a patch pointed at
    /// the wrong method, which is worse than a patch that does not bind: the mod stays silent and the
    /// behaviour changes.
    /// </remarks>
    internal static class RenamedMethods
    {
        internal sealed class Entry
        {
            /// <summary>The type as the MOD spells it - a stand-in name where the type was renamed too.</summary>
            internal string Type;
            internal string OldName;
            internal string NewName;
            internal string Because;
            /// <summary>Also answer <c>AccessTools.Method</c>, for a mod that patches by hand with it.</summary>
            internal bool ByHand;
        }

        internal static readonly Entry[] All =
        {
            new Entry
            {
                Type = "Il2CppScheduleOne.ObjectScripts.PackagingStation",
                OldName = "Open",
                NewName = "Use",
                Because = "0.4.5f2 PackagingStation.Open() set the camera up and opened the canvas; "
                        + "0.4.6f13 Use() pushes a state and opens the canvas, on the same type "
                        + "(PackagingStation.cs:405)",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.UI.Handover.HandoverScreenPriceSelector",
                OldName = "SetPrice",
                NewName = "SetAmount",
                Because = "the price control became the game's general amount box in 0.4.6, and SetPrice"
                        + "(float) became SetAmount(float) on it (AmountSelector.cs:61)",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.NPCs.NPC",
                OldName = "CreateMessageConversation",
                NewName = "CreateAndAssignDefaultMessageConversation",
                Because = "0.4.6f13 CreateMessageConversation() built the NPC's MSGConversation and made it known, called "
                        + "when the player spawned (NPC.cs:381, :384-403); 0.4.7f12 "
                        + "CreateAndAssignDefaultMessageConversation() does the same at the same point "
                        + "(NPC.cs:603, :613, :616-627)",
            },

            // The one station screen whose begin handler changed its name along with the screen. Cauldron,
            // mixing station, packaging station, lab oven and brick press all still have a public
            // BeginButtonPressed in front of their private BeginTask, so a patch on those binds by itself.
            new Entry
            {
                Type = "Il2CppScheduleOne.UI.Stations.ChemistryStationCanvas",
                OldName = "BeginButtonPressed",
                NewName = "BeginTask",
                Because = "0.4.5f2 ChemistryStationCanvas had one begin method, the public BeginButtonPressed(); "
                        + "0.4.6 ChemistryStationInterface has one, the private BeginTask(), which Awake adds "
                        + "to BeginButton.onClick and Update calls on Submit "
                        + "(ChemistryStationInterface.cs:50, :67 and :190 on 0.4.6f13)",
            },

            // 0.4.7 split HandoverScreen.Open(contract, customer, mode, ...) into one public Open_* per
            // mode, and every one of them ends in the same private OnOpen(mode) - the camera, the slots,
            // the state push, IsOpen and OnHandoverScreenOpened all live there. A patch on Open is a patch
            // on "the screen opened", and OnOpen is where that happens, with the mode under the same name.
            new Entry
            {
                Type = "Il2CppScheduleOne.UI.Handover.HandoverScreen",
                OldName = "Open",
                NewName = "OnOpen",
                Because = "0.4.7 split Open into Open_Contract, Open_Sample, Open_Offer and "
                        + "Open_SpecialCustomer, and each ends in OnOpen(EMode mode), which does what the end "
                        + "of Open did (HandoverScreen.cs:148-174, OnOpen at :181 on 0.4.7f6)",
            },

            // FishNet hashes the parameter list, not the name, so the RPC body kept its hash through the
            // rename - and its body still logs "Received player name data".
            new Entry
            {
                Type = "Il2CppScheduleOne.PlayerScripts.Player",
                OldName = "RpcLogic___ReceivePlayerNameData_3895153758",
                NewName = "RpcLogic___SetPlayerNameAndId_Client_3895153758",
                Because = "0.4.7 renamed the client half of the player name RPC to SetPlayerNameAndId_Client "
                        + "with the same (conn, playerName, id) and the same signature hash; its body sets "
                        + "PlayerName and PlayerCode and logs \"Received player name data\" (Player.cs on "
                        + "0.4.7f6)",
            },

            // Both judged from the 0.4.7 bodies against what the mods' own patches do with them; the version
            // history has no pairing (HandoverChosen "removed", CreateMessageConversation "ambiguous").
            new Entry
            {
                Type = "Il2CppScheduleOne.Economy.Supplier",
                OldName = "CreateMessageConversation",
                NewName = "OnMessageConversationAssigned",
                Because = "0.4.7 builds the conversation elsewhere and hands it to the NPC; a supplier sets up its "
                        + "own sendable messages (dead drop, meet-up, pay debt) in OnMessageConversationAssigned "
                        + "(Supplier.cs on 0.4.7f6), which is the moment a patch after CreateMessageConversation "
                        + "was waiting for. A postfix means the same thing; a prefix does not: on 0.4.6 it ran "
                        + "before the conversation existed and returning false stopped it being made, while on "
                        + "0.4.7 it runs after the conversation is assigned, cannot stop that, and runs again if "
                        + "the conversation is reassigned",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.Economy.Customer",
                OldName = "HandoverChosen",
                NewName = "CompleteContractDialogueChosen",
                Because = "the dialogue choice that hands over for a contract: 0.4.7's "
                        + "CompleteContractDialogueChosen skips the dialogue's end and opens the contract "
                        + "handover screen (Customer.cs on 0.4.7f6)",
            },

            // 0.4.7's TrashItem has no Start. Awake runs inside Instantiate, before the item has its GUID;
            // Initialize is the first moment it is whole, which is what Start was on 0.4.6.
            new Entry
            {
                Type = "Il2CppScheduleOne.Trash.TrashItem",
                OldName = "Start",
                NewName = "Initialize",
                Because = "0.4.6 gave a new trash item its GUID and velocity right after Instantiate and Unity "
                        + "ran its Start a frame later (TrashManager.cs:165-172, TrashItem.cs:110-116 on "
                        + "0.4.6f13); 0.4.7 has no Start and calls Initialize(guid, initialVelocity) once on "
                        + "every item and bag it creates (TrashItem.cs:62-69, TrashManager.cs:198, :242 on "
                        + "0.4.7f6). A postfix sees the same finished item; a prefix runs before the GUID is "
                        + "set, where on 0.4.6 it ran after",
            },

            // An avatar had two per-frame methods up to 0.4.3 and has had one since 0.4.4f10. A patch on the one that
            // went is a patch on "once a frame, for every avatar", which is what Update still is.
            // NPCInteract360 1.1.1 hangs its whole setup on it: the first frame it sees an NPC's avatar, it
            // moves the body capsule to its own layer and lifts the angle limit on the interaction.
            new Entry
            {
                Type = "Il2CppScheduleOne.AvatarFramework.Avatar",
                OldName = "LateUpdate",
                NewName = "Update",
                Because = "Avatar declared Update() and LateUpdate() up to 0.4.3f3 and only Update() from "
                        + "0.4.4f10 on (s1-codearchiver 9581d62, AvatarFramework/Avatar.cs); Update is the one "
                        + "method Unity still calls on it every frame (Avatar.cs:147 on 0.4.6f13, :133 on "
                        + "0.4.7f7)",
            },

            // Also a bridge, because Tweakables CALLS the old name. A patch must not land on that bridge: the
            // game calls GenerateRuntimeIcons directly (ProductManager.cs:1810, :1982, :2153, :2324 on
            // 0.4.7f12), so DMT Mod's postfix that swaps in its own product icon would never run.
            new Entry
            {
                Type = "Il2CppScheduleOne.Product.ProductIconManager",
                OldName = "GenerateIcons",
                NewName = "GenerateRuntimeIcons",
                Because = "0.4.6's GenerateIcons(productID) made one icon per packaging and returned the product's "
                        + "own sprite; 0.4.7f12 GenerateRuntimeIcons(productID) does the same, and the product "
                        + "creation methods assign its result to the new definition's Icon "
                        + "(ProductIconManager.cs:74-109 on 0.4.7f12)",
            },

            // CustomStackSizes 1.3.5 sets the rack's ItemCapacity in a prefix here, before an employee
            // checks the rack for room.
            new Entry
            {
                Type = "Il2CppScheduleOne.NPCs.Behaviour.StartDryingRackBehaviour",
                OldName = "ActiveMinPass",
                NewName = "OnActiveTick",
                Because = "Behaviour.ActiveMinPass() and its override on StartDryingRackBehaviour (0.4.1f13, "
                        + "Behaviour.cs:53, StartDryingRackBehaviour.cs:28) became OnActiveTick() in the same place "
                        + "in 0.4.2f4 (s1-codearchiver ac4c2cb); on 0.4.7f12 it is the loop that walks the "
                        + "employee to the rack and starts the work (StartDryingRackBehaviour.cs:76)",
            },

            // The two Steam callbacks lost their "On" when 0.4.8 gave the service events of the same names
            // (OnLobbyCreated, OnLobbyEntered... are events on 0.4.8f4). Same parameter, same first lines.
            new Entry
            {
                Type = "Il2CppScheduleOne.Networking.SteamLobbyService",
                OldName = "OnLobbyCreated",
                NewName = "LobbyCreated",
                Because = "0.4.7f12 OnLobbyCreated(LobbyCreated_t result) handled Steam's lobby-created callback "
                        + "(SteamLobbyService.cs:200); 0.4.8f4 LobbyCreated(LobbyCreated_t result) is the same "
                        + "handler, starting with the same \"Lobby created\" log (SteamLobbyService.cs:214)",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.Networking.SteamLobbyService",
                OldName = "OnLobbyEntered",
                NewName = "LobbyEntered",
                Because = "0.4.7f12 OnLobbyEntered(LobbyEnter_t result) handled Steam's lobby-entered callback and "
                        + "checked the version key (SteamLobbyService.cs:222); 0.4.8f4 LobbyEntered(LobbyEnter_t "
                        + "result) does the same (SteamLobbyService.cs:239)",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.Persistence.LoadManager",
                OldName = "LoadAsClient",
                NewName = "JoinGame",
                Because = "0.4.7f12 LoadAsClient(string steamId64) joined the host's game (LoadManager.cs:693); 0.4.8f4 "
                        + "JoinGame(string joinCode) has the same body, and Lobby calls it with the lobby owner's "
                        + "Steam ID (LoadManager.cs:691, Lobby.cs:308)",
            },
            new Entry
            {
                Type = "Il2CppScheduleOne.Management.ConfigurableType",
                OldName = "GetTypeName",
                NewName = "GetName",
                ByHand = true,
                Because = "0.4.7f12 GetTypeName(EConfigurableType) returned the name of an assignable object "
                        + "(ConfigurableType.cs:5); 0.4.8f10 GetName(EConfigurableType) takes the same "
                        + "argument and returns the same string",
            },
        };

        /// <summary>What this name became on the type, or null when nothing is on record.</summary>
        internal static string Successor(string type, string oldName)
        {
            if (type == null || oldName == null) return null;
            foreach (var entry in All)
                if (string.Equals(entry.Type, type, StringComparison.Ordinal)
                    && string.Equals(entry.OldName, oldName, StringComparison.Ordinal))
                    return entry.NewName;
            return null;
        }

        /// <summary>The successor for a lookup through <c>AccessTools.Method</c>, or null.</summary>
        internal static string ByHandSuccessor(string type, string oldName)
        {
            if (type == null || oldName == null) return null;
            foreach (var entry in All)
                if (entry.ByHand && string.Equals(entry.Type, type, StringComparison.Ordinal)
                    && string.Equals(entry.OldName, oldName, StringComparison.Ordinal))
                    return entry.NewName;
            return null;
        }

        /// <summary>The rule behind a redirect, for the report.</summary>
        internal static string Because(string type, string oldName)
        {
            if (type == null || oldName == null) return null;
            foreach (var entry in All)
                if (string.Equals(entry.Type, type, StringComparison.Ordinal)
                    && string.Equals(entry.OldName, oldName, StringComparison.Ordinal))
                    return entry.Because;
            return null;
        }
    }
}

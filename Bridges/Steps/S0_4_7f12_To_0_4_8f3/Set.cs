using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;
using Forwards = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Forwards;
using Held = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Held;

namespace Polyfill.Bridges.Steps.S0_4_7f12_To_0_4_8f3
{
    /// <summary>
    /// What 0.4.8 took away from mods built against 0.4.7f12.
    /// </summary>
    /// <remarks>
    /// 0.4.8 is mostly a localization pass. Text that used to be a string - a message, a response, an
    /// NPC's name, a property's name, an interaction prompt - is now a localized or resolvable value read
    /// at display time, and the string members mods wrote to are gone. Saving lost its dirty flag. Each
    /// bridge here cites the 0.4.8f4 source it was read against; the 0.4.7f12 side is in the decompiled
    /// archive under game/0.4.7f12-mono.
    /// </remarks>
    internal sealed class Set : BridgeSet
    {
        internal override string Step => "0.4.7f12 -> 0.4.8f3";
        internal override string From => "0.4.8f3";
        internal override string VerifiedTo => "0.4.8f4";

        private const string Messaging = "Il2CppScheduleOne.Messaging.";
        private const string Npc = "Il2CppScheduleOne.NPCs.NPC";
        private const string PropertyType = "Il2CppScheduleOne.Property.Property";
        private const string Interactable = "Il2CppScheduleOne.Interaction.InteractableObject";
        private const string Networking = "Il2CppScheduleOne.Networking.";
        private const string ItemDefinition = "Il2CppScheduleOne.Core.Items.Framework.BaseItemDefinition";

        private const string ProductManager = "Il2CppScheduleOne.Product.ProductManager";

        /// <summary><c>Action&lt;ProductDefinition&gt;</c>, read off the event the game still has.</summary>
        private static TypeReference NewProductAction(ModuleDefinition module)
            => Getter(module.GetType(ProductManager), "onProductDiscovered")?.ReturnType;

        /// <summary>Every type that lost <c>HasChanged</c> when ISaveable did (ISaveable.cs on 0.4.8f4).</summary>
        private static readonly string[] Saveables =
        {
            "Il2CppScheduleOne.Economy.Customer",
            "Il2CppScheduleOne.Messaging.MSGConversation",
            Npc,
            "Il2CppScheduleOne.Product.ProductDefinition",
            PropertyType,
            "Il2CppScheduleOne.Quests.Quest",
            "Il2CppScheduleOne.Storage.WorldStorageEntity",
            "Il2CppScheduleOne.Trash.TrashGenerator",
            "Il2CppScheduleOne.UI.Shop.ShopInterface",
            "Il2CppScheduleOne.Vehicles.LandVehicle",
        };

        private const string NoDirtyFlag =
            "0.4.7's ISaveable carried HasChanged, which saving read to skip what had not changed; 0.4.8's "
            + "ISaveable has no such flag and every saveable is written on every save (ISaveable.cs, "
            + "SaveManager.cs:230-290 on 0.4.8f4), so a write changes nothing and a read is always true";

        internal override IEnumerable<Bridge> Declare()
        {
            // ---- products ----
            // Recommended Price 1.1.2 subscribes to this next to onProductDiscovered. Without the accessors
            // its whole OnStartServer prefix fails, and with it the subscription that still works.
            const string NewProduct =
                "0.4.7 raised onNewProductCreated after a mix created a product (ProductManager.cs:84, :1817 on "
                + "0.4.7f12); 0.4.8 removed it, so nothing is raised. The same creation reaches "
                + "onProductDiscovered first (ProductManager.cs:1813 on 0.4.7f12)";
            yield return Forwards.Empty(ProductManager, "get_onNewProductCreated", 0, NewProductAction, NewProduct);
            yield return Forwards.Empty(ProductManager, "set_onNewProductCreated", 1, m => m.TypeSystem.Void,
                NewProduct, NewProductAction);

            // ---- names ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Npc, OldName = "get_FullName", ParameterCount = 0,
                Because = "0.4.7's FullName was first and last name from NPCData.BasicInfo (NPC.cs:194-205 on "
                        + "0.4.7f12); 0.4.8's LongDisplayName is the same string from the same data "
                        + "(NPC.cs:198, :812-818 on 0.4.8f4). Both throw before NPCData is set, so this answers "
                        + "the empty string there, as the 0.4.5 bridge for fullName does",
                Emit = (module, npc) => Forwards.AsProperty(npc,
                    S0_4_5f2_To_0_4_6f5.Set.EmitNpcName(module, npc, "get_FullName")),
            };

            // ---- messages ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "Message", OldName = ".ctor",
                ParameterCount = 4, AllowOverload = true,
                Because = "0.4.7's Message(text, sender, endOfGroup, messageId) stored the string and ignored any "
                        + "id but -1 (Message.cs:28-37 on 0.4.7f12); 0.4.8 holds a ResolvableText and builds one "
                        + "from a string as a literal (Message.cs:39-60 on 0.4.8f4). This takes the "
                        + "(ResolvableText, sender) form and sets the group flag, which is what the obsolete "
                        + "string form does, without its warning on every message",
                Emit = EmitMessage,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "MSGConversation", OldName = "SendMessage",
                ParameterCount = 3, AllowOverload = true,
                Because = "0.4.7's SendMessage(message, notify, network) delivered at once (MSGConversation.cs:428 "
                        + "on 0.4.7f12); 0.4.8 put a delay before the flags, defaulting to 0 "
                        + "(MSGConversation.cs:425 on 0.4.8f4)",
                Emit = (module, type) => EmitDelayed(module, type, "SendMessage", 3),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "MessagingManager",
                OldName = "SendMessage_Server", ParameterCount = 3, AllowOverload = true,
                Because = "0.4.7's SendMessage_Server(m, notify, id) (MessagingManager.cs:86 on 0.4.7f12) took a "
                        + "delay before the flag in 0.4.8 (MessagingManager.cs:103 on 0.4.8f4); 0 is what "
                        + "MSGConversation.SendMessage passes by default",
                Emit = (module, type) => EmitDelayed(module, type, "SendMessage_Server", 3),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "MSGConversation",
                OldName = "CreateSendableMessage", ParameterCount = 1, AllowOverload = true,
                ParameterTypes = new[] { "System.String" },
                Because = "0.4.7's CreateSendableMessage(string) (MSGConversation.cs:749 on 0.4.7f12) takes a "
                        + "ResolvableText on 0.4.8 (MSGConversation.cs:728 on 0.4.8f4); the string goes in as a "
                        + "literal, which resolves to itself",
                Emit = EmitCreateSendable,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "SendableMessage", OldName = ".ctor",
                ParameterCount = 2, AllowOverload = true,
                ParameterTypes = new[] { "System.String", "Il2CppScheduleOne.Messaging.MSGConversation" },
                Because = "0.4.7's SendableMessage(string, conversation) (SendableMessage.cs:29 on 0.4.7f12) takes a "
                        + "ResolvableText on 0.4.8 (SendableMessage.cs:29 on 0.4.8f4); the string goes in as a literal",
                Emit = EmitSendableCtor,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "SendableMessage", OldName = "get_Text",
                ParameterCount = 0,
                Because = "0.4.7's Text was the string the option showed (SendableMessage.cs:13 on 0.4.7f12); "
                        + "0.4.8 resolves it against the conversation in GetResolvedText (SendableMessage.cs:88-92 "
                        + "on 0.4.8f4)",
                Emit = EmitSendableText,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "SendableMessage", OldName = "set_Text",
                ParameterCount = 1,
                Because = "0.4.7's Text was a public string field (SendableMessage.cs:13 on 0.4.7f12); 0.4.8 "
                        + "holds the ResolvableText property instead (SendableMessage.cs:23 on 0.4.8f4), set here "
                        + "to the string as a literal",
                Emit = EmitSendableSetText,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Messaging + "Response", OldName = ".ctor",
                ParameterCount = 4, AllowOverload = true,
                Because = "0.4.7's Response(text, label, callback, disableDefaultResponseBehaviour) "
                        + "(Response.cs:18-24 on 0.4.7f12) became Response(ResolvableText, label, onChosen) with "
                        + "the flag a public field (Response.cs:26-34 on 0.4.8f4); the text goes in as a literal "
                        + "and the flag is set after",
                Emit = EmitResponse,
            };

            // ---- saving ----
            foreach (var type in Saveables)
            {
                yield return Forwards.Empty(type, "set_HasChanged", 1, m => m.TypeSystem.Void, NoDirtyFlag,
                                            m => m.TypeSystem.Boolean);
                yield return new Bridge
                {
                    Assembly = "Assembly-CSharp", DeclaringType = type, OldName = "get_HasChanged", ParameterCount = 0,
                    Because = NoDirtyFlag,
                    Emit = (module, owner) => Forwards.AsProperty(owner, EmitTrue(module, "get_HasChanged")),
                };
            }
            yield return Forwards.Empty(Npc, "InitializeSaveable", 0, m => m.TypeSystem.Void,
                "0.4.7's NPC registered itself with SaveManager here (NPC.cs:588-591 on 0.4.7f12); 0.4.8's NPC is "
                + "no ISaveable and NPCManager saves every NPC itself, so there is nothing to register");

            // ---- interaction ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Interactable, OldName = "SetInteractionType",
                ParameterCount = 1,
                Because = "0.4.7's SetInteractionType wrote the interactionType field (InteractableObject.cs:77-80 "
                        + "on 0.4.7f12); 0.4.8 keeps the field and reads it the same way, and dropped only the "
                        + "setter (InteractableObject.cs:41, :77 on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitForward1(module, type, "SetInteractionType", "set_interactionType"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Interactable, OldName = "get_message", ParameterCount = 0,
                Because = "0.4.7's message was the prompt SetMessage wrote and ShowMessage showed "
                        + "(InteractableObject.cs:29, :87-90, :183 on 0.4.7f12); 0.4.8 keeps that prompt in "
                        + "_currentMessage (InteractableObject.cs:69, :105-108, :261 on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitGetterRename(module, type, "get_message", "_currentMessage"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Interactable, OldName = "set_message", ParameterCount = 1,
                Because = "0.4.7's message was the prompt SetMessage wrote and ShowMessage showed "
                        + "(InteractableObject.cs:29, :87-90, :183 on 0.4.7f12); 0.4.8 keeps that prompt in "
                        + "_currentMessage (InteractableObject.cs:69, :105-108, :261 on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitSetterRename(module, type, "set_message", "_currentMessage"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Interaction.InteractionManager",
                OldName = "get_Interaction_SearchMask", ParameterCount = 0,
                Because = "0.4.7's Interaction_SearchMask (InteractionManager.cs on 0.4.7f12) is the same LayerMask "
                        + "as 0.4.8's InteractionMask, renamed with its field (_interactionMask on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitGetterRename(module, type, "get_Interaction_SearchMask", "InteractionMask"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Interaction.InteractionManager",
                OldName = "get_interaction_SearchMask", ParameterCount = 0,
                Because = "0.4.7's interaction_SearchMask was the field behind Interaction_SearchMask "
                        + "(InteractionManager.cs:22, :63 on 0.4.7f12); 0.4.8 reads the same mask through InteractionMask",
                Emit = (module, type) => Forwards.EmitGetterRename(module, type, "get_interaction_SearchMask", "InteractionMask"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Quests.Contract/BonusPayment",
                OldName = ".ctor", ParameterCount = 2, AllowOverload = true,
                ParameterTypes = new[] { "System.String", "System.Single" },
                Because = "0.4.7's BonusPayment(title, amount) took the text shown in the deal popup "
                        + "(Contract.cs:29-33 on 0.4.7f12); 0.4.8 takes one of its own five bonus types instead "
                        + "(Contract.cs:36-40 on 0.4.8), so the amount is kept and the popup shows it without a text",
                Emit = EmitBonusPayment,
            };

            // ---- property ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = PropertyType, OldName = "set_propertyName",
                ParameterCount = 1,
                Because = "0.4.7's propertyName was the string PropertyName answered and the signs and map showed "
                        + "(Property.cs:58, :138 on 0.4.7f12); 0.4.8's PropertyName is _localizedName.Value "
                        + "(Property.cs:59, :133 on 0.4.8f4), so the name is written as a non-localized "
                        + "LocalizableString, which answers the string as given",
                Emit = (module, type) => Text.EmitLocalizableSetter(module, type, "set_propertyName", "_localizedName"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = PropertyType, OldName = "get_propertyName",
                ParameterCount = 0,
                Because = "0.4.7's PropertyName returned propertyName (Property.cs:138 on 0.4.7f12); 0.4.8's "
                        + "PropertyName is the same name, localized (Property.cs:133 on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitGetterRename(module, type, "get_propertyName", "PropertyName"),
            };
            yield return Forwards.Empty(PropertyType, "set_AvailableInDemo", 1, m => m.TypeSystem.Void,
                "0.4.7's AvailableInDemo (Property.cs:60 on 0.4.7f12) is gone with the demo build in 0.4.8, and "
                + "nothing reads a property's demo flag any more", m => m.TypeSystem.Boolean);
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = PropertyType, OldName = "get_AvailableInDemo",
                ParameterCount = 0,
                Because = "0.4.7's AvailableInDemo defaulted to true (Property.cs:60 on 0.4.7f12) and 0.4.8 has no "
                        + "demo, so every property is available",
                Emit = (module, owner) => Forwards.AsProperty(owner, EmitTrue(module, "get_AvailableInDemo")),
            };

            // ---- item and effect text ----
            // A doorway, not a write: the getters read a LocalizedString that has no literal mode, so the string
            // is kept by Polyfill's mod and its getters answer it (ModFixes/LocalizedTextOverrides.cs).
            yield return new Bridge
            {
                Assembly = "Il2CppScheduleOne.Core", DeclaringType = ItemDefinition, OldName = "set_Name",
                ParameterCount = 1,
                Because = "0.4.7's Name was a public string field (BaseItemDefinition.cs:11 on 0.4.7f12); 0.4.8's "
                        + "Name is a getter over the LocalizedString _name (BaseItemDefinition.cs:50 on 0.4.8f4), so "
                        + "the string is kept per definition and the getter answers it",
                Emit = (module, type) => Held.EmitHeldSetter(module, type, "set_Name", module.TypeSystem.String),
            };
            yield return new Bridge
            {
                Assembly = "Il2CppScheduleOne.Core", DeclaringType = ItemDefinition, OldName = "set_Description",
                ParameterCount = 1,
                Because = "0.4.7's Description was a public string field (BaseItemDefinition.cs:16 on 0.4.7f12); "
                        + "0.4.8's Description is a getter over the LocalizedString _description "
                        + "(BaseItemDefinition.cs:62 on 0.4.8f4), so the string is kept per definition and the "
                        + "getter answers it",
                Emit = (module, type) => Held.EmitHeldSetter(module, type, "set_Description", module.TypeSystem.String),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Effects.Effect", OldName = "set_Name",
                ParameterCount = 1,
                Because = "0.4.7's Name was a public string field (Effect.cs:10 on 0.4.7f12); 0.4.8's Name returns "
                        + "_localizedName.GetLocalizedString() while the game runs (Effect.cs:49-58 on 0.4.8f4), so "
                        + "the string is kept per effect and the getter answers it",
                Emit = (module, type) => Held.EmitHeldSetter(module, type, "set_Name", module.TypeSystem.String),
            };

            // ---- time, saves, menu ----
            yield return Defaulted("Il2CppScheduleOne.GameTime.TimeManager", "Get12HourTime",
                new[] { "System.Single", "System.Boolean" }, new object[] { false },
                "0.4.8 gave Get12HourTime a trailing hideTrailingZeros, default false, and the body is otherwise "
                + "0.4.7's (TimeManager.cs:469 on 0.4.7f12, :534 on 0.4.8f4)");
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Persistence.Datas.ItemSet",
                OldName = "GetJSON", ParameterCount = 0,
                Because = "0.4.7's GetJSON() was JsonUtility.ToJson(this, prettyPrint: true) (ItemSet.cs:25-28 on "
                        + "0.4.7f12); 0.4.8's GetJson(prettyPrint = true) is the same call (ItemSet.cs:25-28 on 0.4.8f4)",
                Emit = EmitItemSetJson,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Persistence.LoadManager",
                OldName = "ExitToMenu", ParameterCount = 3, AllowOverload = true,
                Because = "0.4.7's ExitToMenu(autoLoadSave, mainMenuPopup, preventLeaveLobby) (LoadManager.cs:890 "
                        + "on 0.4.7f12) became ExitToMenu(autoLoadSave, stayInLobby) with the same body "
                        + "(LoadManager.cs:895 on 0.4.8f4). The popup has no place in it any more, so a popup "
                        + "passed is named in the console instead of shown",
                Emit = EmitExitToMenu,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Persistence.LoadManager",
                OldName = "StartGame", ParameterCount = 3, AllowOverload = true,
                Because = "0.4.7's StartGame(info, allowLoadStacking, allowSaveBackup) (LoadManager.cs:368 on 0.4.7f12) "
                        + "became StartGame(info, useTugboat) with the same body (LoadManager.cs:337 on 0.4.8f4). "
                        + "0.4.8 never loads over a loaded game and backs up by the player's setting, so both flags "
                        + "are dropped and the game's own transport is kept",
                Emit = EmitStartGame,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Persistence.LoadManager",
                OldName = "LoadAsClient", ParameterCount = 1,
                Because = "0.4.7's LoadAsClient(steamId64) (LoadManager.cs:693 on 0.4.7f12) is 0.4.8's "
                        + "JoinGame(joinCode) with the same body (LoadManager.cs:691 on 0.4.8f4); on Steam the join "
                        + "code is the lobby owner's Steam ID (SteamLobbyService.cs:170-177 on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitForward1(module, type, "LoadAsClient", "JoinGame"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Quests.Quest",
                OldName = "GetQuestTitle", ParameterCount = 0,
                Because = "0.4.7's GetQuestTitle returned the quest's title (Quest.cs on 0.4.7f12); 0.4.8 answers "
                        + "it as DisplayTitle, localized (Quest.cs on 0.4.8f4)",
                Emit = (module, type) => Forwards.EmitForward(module, type, "GetQuestTitle", "get_DisplayTitle"),
            };

            // ---- lobby ----
            const string LobbyData =
                "0.4.7's Lobby and ILobbyService wrote and read Steam lobby data for any key (Lobby.cs:153-156, "
                + "SteamLobbyService.cs:110-130 on 0.4.7f12); 0.4.8 keeps both calls on SteamLobbyService only, "
                + "private, and uses them for its own lobby state (SteamLobbyService.cs:192-212 on 0.4.8f4). "
                + "Off Steam there is no lobby data, which is named in the console";
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Networking + "Lobby", OldName = "SetLobbyData",
                ParameterCount = 2, Because = LobbyData,
                Emit = (module, lobby) => EmitLobbyData(module, lobby, "SetLobbyData", viaService: true),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Networking + "ILobbyService", OldName = "SetLobbyData",
                ParameterCount = 2, Because = LobbyData,
                Emit = (module, service) => EmitLobbyData(module, service, "SetLobbyData", viaService: false),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Networking + "ILobbyService", OldName = "GetLobbyData",
                ParameterCount = 1, Because = LobbyData,
                Emit = (module, service) => EmitLobbyData(module, service, "GetLobbyData", viaService: false),
            };
        }

        // ---------------------------------------------------------------- messages

        /// <summary><c>new Message(text, sender, endOfGroup, id)</c> as <c>this(literal(text), sender)</c> then the group flag.</summary>
        private static MethodDefinition EmitMessage(ModuleDefinition module, TypeDefinition message)
        {
            var literal = Text.Literal(module);
            if (literal.wrap == null) return null;
            MethodDefinition target = null;
            foreach (var candidate in message.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 2
                    && candidate.Parameters[0].ParameterType.FullName == literal.wrap.DeclaringType.FullName)
                    target = candidate;
            var setGroup = Method(message, "SetEndOfGroup", 1);
            if (target == null || setGroup == null) return null;

            var method = Constructor(module);
            method.Parameters.Add(new ParameterDefinition("_text", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("_type", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[1].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("_endOfGroup", ParameterAttributes.None, module.TypeSystem.Boolean));
            method.Parameters.Add(new ParameterDefinition("_messageId", ParameterAttributes.None, module.TypeSystem.Int32));

            var il = method.Body.GetILProcessor();
            // : this(new ResolvableText(Arg.Literal.Create(_text)), _type)
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            Text.Wrap(module, il, literal);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, target);
            // SetEndOfGroup(_endOfGroup); the id was never kept by 0.4.7 either unless it was -1
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(setGroup.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, setGroup);
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary>
        /// The 0.4.7 form of a send whose 0.4.8 form took a float delay right after the message: the same
        /// arguments with 0 put in second place.
        /// </summary>
        private static MethodDefinition EmitDelayed(ModuleDefinition module, TypeDefinition type, string name, int oldCount)
        {
            MethodDefinition target = null;
            foreach (var candidate in type.Methods)
                if (candidate.Name == name && !candidate.IsStatic && candidate.Parameters.Count == oldCount + 1
                    && candidate.Parameters[1].ParameterType.MetadataType == MetadataType.Single)
                {
                    if (target != null) return null;
                    target = candidate;
                }
            if (target == null) return null;

            var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(target.ReturnType));
            method.Parameters.Add(Copy(module, target.Parameters[0]));
            for (int i = 2; i < target.Parameters.Count; i++) method.Parameters.Add(Copy(module, target.Parameters[i]));

            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg, method.Parameters[0]);
            il.Emit(OpCodes.Ldc_R4, 0f);
            for (int i = 1; i < method.Parameters.Count; i++) il.Emit(OpCodes.Ldarg, method.Parameters[i]);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitCreateSendable(ModuleDefinition module, TypeDefinition conversation)
        {
            var literal = Text.Literal(module);
            if (literal.wrap == null) return null;
            MethodDefinition target = null;
            foreach (var candidate in conversation.Methods)
                if (candidate.Name == "CreateSendableMessage" && candidate.Parameters.Count == 1
                    && candidate.Parameters[0].ParameterType.FullName == literal.wrap.DeclaringType.FullName)
                    target = candidate;
            if (target == null) return null;

            var method = new MethodDefinition("CreateSendableMessage", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(target.ReturnType));
            method.Parameters.Add(new ParameterDefinition("text", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            Text.Wrap(module, il, literal);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitSendableCtor(ModuleDefinition module, TypeDefinition sendable)
        {
            var literal = Text.Literal(module);
            if (literal.wrap == null) return null;
            MethodDefinition target = null;
            foreach (var candidate in sendable.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 2
                    && candidate.Parameters[0].ParameterType.FullName == literal.wrap.DeclaringType.FullName)
                    target = candidate;
            if (target == null) return null;

            var method = Constructor(module);
            method.Parameters.Add(new ParameterDefinition("text", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("conversation", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[1].ParameterType)));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            Text.Wrap(module, il, literal);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitSendableText(ModuleDefinition module, TypeDefinition sendable)
        {
            var method = Forwards.EmitForward(module, sendable, "get_Text", "GetResolvedText");
            if (method == null || method.ReturnType.MetadataType != MetadataType.String) return null;
            method.Attributes |= MethodAttributes.SpecialName;
            return Forwards.AsProperty(sendable, method);
        }

        private static MethodDefinition EmitSendableSetText(ModuleDefinition module, TypeDefinition sendable)
        {
            var literal = Text.Literal(module);
            var set = Method(sendable, "set_ResolvableText", 1);
            if (literal.wrap == null || set == null) return null;

            var method = new MethodDefinition("set_Text",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            Text.Wrap(module, il, literal);
            il.Emit(set.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, set);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(sendable, method);
        }

        /// <summary><c>new Response(text, label, callback, flag)</c> as <c>this(literal(text), label, callback)</c> and the flag.</summary>
        private static MethodDefinition EmitResponse(ModuleDefinition module, TypeDefinition response)
        {
            var literal = Text.Literal(module);
            if (literal.wrap == null) return null;
            MethodDefinition target = null;
            foreach (var candidate in response.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 3
                    && candidate.Parameters[0].ParameterType.FullName == literal.wrap.DeclaringType.FullName)
                    target = candidate;
            var setFlag = Method(response, "set_DisableDefaultResponseBehaviour", 1);
            if (target == null || setFlag == null) return null;

            var method = Constructor(module);
            method.Parameters.Add(new ParameterDefinition("_text", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("_label", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("_callback", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[2].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("_disableDefaultResponseBehaviour", ParameterAttributes.None,
                                                          module.TypeSystem.Boolean));
            var il = method.Body.GetILProcessor();
            // : this(new ResolvableText(Arg.Literal.Create(_text)), _label, _callback)
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            Text.Wrap(module, il, literal);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Call, target);
            // DisableDefaultResponseBehaviour = _disableDefaultResponseBehaviour
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg, method.Parameters[3]);
            il.Emit(setFlag.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, setFlag);
            il.Emit(OpCodes.Ret);
            return method;
        }

        // ---------------------------------------------------------------- saves and menu

        private static MethodDefinition EmitItemSetJson(ModuleDefinition module, TypeDefinition set)
        {
            var target = Method(set, "GetJson", 1);
            if (target == null || target.IsStatic || target.Parameters[0].ParameterType.MetadataType != MetadataType.Boolean)
                return null;
            var method = new MethodDefinition("GetJSON", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(target.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldc_I4_1);                               // prettyPrint: true, as GetJSON wrote it
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitExitToMenu(ModuleDefinition module, TypeDefinition manager)
        {
            MethodDefinition target = null;
            foreach (var candidate in manager.Methods)
                if (candidate.Name == "ExitToMenu" && !candidate.IsStatic && candidate.Parameters.Count == 2
                    && candidate.Parameters[1].ParameterType.MetadataType == MetadataType.Boolean)
                    target = candidate;
            var popup = Nested(module.GetType("Il2CppScheduleOne.UI.MainMenu.MainMenuPopup"), "Data");
            if (target == null || popup == null) return null;

            var method = new MethodDefinition("ExitToMenu", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("autoLoadSave", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[0].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("mainMenuPopup", ParameterAttributes.None, module.ImportReference(popup)));
            method.Parameters.Add(new ParameterDefinition("preventLeaveLobby", ParameterAttributes.None, module.TypeSystem.Boolean));

            var il = method.Body.GetILProcessor();
            var go = il.Create(OpCodes.Ldarg_0);
            // if (mainMenuPopup != null) Console.LogWarning(...);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Brfalse, go);
            if (!Text.Warn(module, il, "[Polyfill] LoadManager.ExitToMenu: this game version has no main menu popup "
                                     + "to pass on, so the one given is not shown.")) return null;
            // ExitToMenu(autoLoadSave, preventLeaveLobby);
            il.Append(go);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary>BonusPayment(title, amount) as BonusPayment(no type, amount).</summary>
        private static MethodDefinition EmitBonusPayment(ModuleDefinition module, TypeDefinition bonus)
        {
            MethodDefinition target = null;
            foreach (var candidate in bonus.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 2
                    && candidate.Parameters[0].ParameterType.Name == "EType")
                    target = candidate;
            if (target == null) return null;

            var method = new MethodDefinition(".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("title", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("amount", ParameterAttributes.None, module.TypeSystem.Single));
            var il = method.Body.GetILProcessor();
            // -1 is none of the game's types, so the popup finds no text for it and shows the amount alone.
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldc_I4_M1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary>StartGame(info, allowLoadStacking, allowSaveBackup) as StartGame(info, useTugboat: false).</summary>
        private static MethodDefinition EmitStartGame(ModuleDefinition module, TypeDefinition manager)
        {
            MethodDefinition target = null;
            foreach (var candidate in manager.Methods)
                if (candidate.Name == "StartGame" && !candidate.IsStatic && candidate.Parameters.Count == 2
                    && candidate.Parameters[1].ParameterType.MetadataType == MetadataType.Boolean)
                    target = candidate;
            if (target == null) return null;

            var method = new MethodDefinition("StartGame", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("info", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[0].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("allowLoadStacking", ParameterAttributes.None, module.TypeSystem.Boolean));
            method.Parameters.Add(new ParameterDefinition("allowSaveBackup", ParameterAttributes.None, module.TypeSystem.Boolean));

            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        // ---------------------------------------------------------------- lobby

        /// <summary>
        /// Lobby data through the Steam service, which is the only one that still has it.
        /// </summary>
        /// <param name="viaService">True on <c>Lobby</c>, which reaches the service through its
        /// <c>_lobbyService</c>; false on the service interface itself.</param>
        private static MethodDefinition EmitLobbyData(ModuleDefinition module, TypeDefinition owner, string name, bool viaService)
        {
            var steam = module.GetType(Networking + "SteamLobbyService");
            var getService = viaService ? Getter(owner, "_lobbyService") : null;
            var service = viaService ? getService?.ReturnType.Resolve() : owner;
            int count = name == "SetLobbyData" ? 2 : 1;
            var target = Method(steam, name, count);
            if (steam == null || service == null || target == null || (viaService && getService == null)) return null;
            MethodReference cast;
            try { cast = GenericUp(module, service, "TryCast", steam); } catch { cast = null; }
            if (cast == null) return null;

            var returns = module.ImportReference(target.ReturnType);
            var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.HideBySig, returns);
            foreach (var parameter in target.Parameters) method.Parameters.Add(Copy(module, parameter));
            var steamLocal = new VariableDefinition(module.ImportReference(steam));
            method.Body.Variables.Add(steamLocal);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Nop);
            var call = il.Create(OpCodes.Ldloc, steamLocal);

            // var s = (this or this._lobbyService)?.TryCast<SteamLobbyService>();
            il.Emit(OpCodes.Ldarg_0);
            if (viaService)
            {
                il.Emit(OpCodes.Call, getService);
                il.Emit(OpCodes.Dup);
                var have = il.Create(OpCodes.Callvirt, cast);
                il.Emit(OpCodes.Brtrue, have);
                il.Emit(OpCodes.Pop);
                il.Emit(OpCodes.Br, none);
                il.Append(have);
            }
            else
            {
                il.Emit(OpCodes.Callvirt, cast);
            }
            il.Emit(OpCodes.Stloc, steamLocal);
            il.Emit(OpCodes.Ldloc, steamLocal);
            il.Emit(OpCodes.Brtrue, call);

            // if (s == null) { warn; return default; }
            il.Append(none);
            if (!Text.Warn(module, il, $"[Polyfill] {owner.Name}.{name}: the game is not on a Steam lobby, and only "
                                     + "the Steam lobby keeps lobby data on this game version.")) return null;
            if (returns.MetadataType == MetadataType.String) il.Emit(OpCodes.Ldnull);
            else if (returns.MetadataType != MetadataType.Void) return null;
            il.Emit(OpCodes.Ret);

            // return s.<name>(args);
            il.Append(call);
            foreach (var parameter in method.Parameters) il.Emit(OpCodes.Ldarg, parameter);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        // ---------------------------------------------------------------- shared

        private static MethodDefinition Constructor(ModuleDefinition module)
        {
            var method = new MethodDefinition(".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            return method;
        }

        private static ParameterDefinition Copy(ModuleDefinition module, ParameterDefinition parameter)
            => new(parameter.Name, ParameterAttributes.None, module.ImportReference(parameter.ParameterType));

        private static MethodDefinition EmitTrue(ModuleDefinition module, string name)
        {
            var method = new MethodDefinition(name,
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Boolean);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Ret);
            return method;
        }
    }
}

using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;

namespace Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5
{
    /// <summary>
    /// 0.4.7 members that moved onto another member doing the same job, or that 0.4.7 has nothing behind.
    /// </summary>
    /// <remarks>
    /// Each one either forwards to the 0.4.7 member that took over the job, or - where 0.4.7 has nothing to do
    /// the job with - answers the empty value every caller already checks for. The reason for each is in its
    /// <c>Because</c>.
    /// </remarks>
    internal sealed class Forwards : BridgeSet
    {
        internal override string Step => "0.4.6f13 -> 0.4.7f5 (forwards)";
        internal override string From => "0.4.7f5";
        internal override string VerifiedTo => "0.4.7f6";

        internal const string Movement = "Il2CppScheduleOne.NPCs.NPCMovement";
        private const string SpeedControlType = "Il2CppScheduleOne.NPCs.SpeedControl";
        private const string Health = "Il2CppScheduleOne.NPCs.NPCHealth";
        internal const string AvatarType = "Il2CppScheduleOne.AvatarFramework.Avatar";
        internal const string Animation = "Il2CppScheduleOne.AvatarFramework.Animation.AvatarAnimation";
        private const string Impostor = "Il2CppScheduleOne.Avatar.Impostors.AvatarImpostor";
        private const string Clothing = "Il2CppScheduleOne.Clothing.ClothingDefinition";
        private const string ApplicationType = "Il2CppScheduleOne.Clothing.EClothingApplicationType";
        private const string OldBelt = "Il2CppScheduleOne.AvatarFramework.PoliceBelt";

        internal const string SpeedStack = "0.4.7 replaced NPCMovement's walk/run speeds and pause flag with "
            + "NPCSpeedController: the highest-priority speed control sets the speed, normalized ones as a "
            + "fraction of _maxSpeed, times the multiplier (NPCSpeedController.cs RecalculateMoveSpeed on "
            + "0.4.7f6), and every change is pushed to the NavMeshAgent (NPCMovement.cs:620, :1593)";

        internal const string Culling = "0.4.7 moved culling onto Avatar: every 0.1s InvokeRepeating(\"UpdateAnimationActive\") "
            + "decides it from the player camera and sets IsCulled, hiding BodyContainer and showing the impostor "
            + "(Avatar.cs:128, :220-250 on 0.4.7f6); AvatarAnimation has no AllowCulling of its own";

        internal const string Layers = "0.4.7 dresses avatars in prefab AvatarObjects through Avatar.Appearance and has "
            + "no texture body layers, clothing paths or combined layer (AvatarAppearance.cs on 0.4.7f6); the member "
            + "is put back empty";

        private const string Belt = "0.4.7's officer keeps a ScheduleOne.Law.PoliceBelt in PoliceOfficer.PoliceBelt, "
            + "found in Awake (PoliceOfficer.cs:128, :161 on 0.4.7f6); the AvatarFramework.PoliceBelt the old field "
            + "held is no longer on an officer";

        private const string PlayerType = "Il2CppScheduleOne.PlayerScripts.Player";
        private const string ParkingSpot = "Il2CppScheduleOne.Map.ParkingSpot";
        private const string TrashItem = "Il2CppScheduleOne.Trash.TrashItem";

        private const string CanGoInContainer = "renamed: 0.4.7's TrashItem keeps the flag in "
            + "_canGoInTrashContainer, serialized under the old name, and reads it where the bag, the bin and "
            + "the grabber read the field (TrashItem.cs:52, :164, :185 on 0.4.6f13; :33-34, :71-73 on 0.4.7f6)";

        private const string DraggableType = "Il2CppScheduleOne.Dragging.Draggable";

        private const string Interactable = "renamed: 0.4.6's draggable held its InteractableObject in IntObj "
            + "(Draggable.cs:34, :84-87 on 0.4.6f13); 0.4.7 keeps it in _interactable and fills it itself in Awake "
            + "when it is empty (Draggable.cs:30, :88-102 on 0.4.7f7)";

        private const string CentreOfMass = "0.4.6's draggable read CreateCoM once, in Awake, to add a CenterOfMass "
            + "child it was then dragged by (Draggable.cs:39, :89-96 on 0.4.6f13); 0.4.7's draggable adds no such "
            + "child and is dragged by its own position or its serialized DragOrigin (Draggable.cs:34, :88-108, "
            + ":159-163 on 0.4.7f7), so the flag reads false and a value written to it has no reader";

        private const string Grabber = "Il2CppScheduleOne.Equipping.Equippable_TrashGrabber";

        private const string EquippedGrabber = "0.4.6's grabber kept the equipped one in a static Instance, set in "
            + "Equip, and IsEquipped was Instance != null (Equippable_TrashGrabber.cs:47-49, :62 on 0.4.6f13); 0.4.7 "
            + "has no static and asks the local inventory: isAnythingEquipped and Equippable is "
            + "Equippable_TrashGrabber (TrashItemDraggable.cs:65-78 on 0.4.7f6)";

        private const string ParentLot = "renamed: 0.4.7's ParkingSpot keeps its lot in _parentParentLot, read and "
            + "filled by the same Awake and Init that used ParentLot (ParkingSpot.cs:8, :20-38 on 0.4.6f13; "
            + ":12, :21-39 on 0.4.7f6)";

        private const string CrimeData = "Il2CppScheduleOne.PlayerScripts.PlayerCrimeData";

        private const string NearestOfficer = "renamed: 0.4.7's PlayerCrimeData keeps the closest aware officer in "
            + "NearestActivePoliceOfficer, the field 0.4.6f13 called NearestOfficer, and CheckNearestOfficer still "
            + "writes it every 0.2 s (PlayerCrimeData.cs:71, :541-547, :763 on 0.4.7f12)";

        internal override IEnumerable<Bridge> Declare() => new[]
        {
            // ---- NPC movement speeds ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "get_WalkSpeed", ParameterCount = 0,
                Because = SpeedStack + "; the walk speed is NPCData.Movement.WalkSpeed, which NPCMovement "
                        + "exposes as DefaultWalkSpeed (NPCMovement.cs:205)",
                Emit = EmitWalkSpeed,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "set_WalkSpeed", ParameterCount = 1,
                Because = SpeedStack + "; 0.4.5's WalkSpeed was a field on NPCMovement the agent speed was lerped "
                        + "from (NPCMovement.cs:99, :424 on 0.4.5f2). 0.4.7 sets the walk speed with "
                        + "SpeedController.SetDefaultSpeed, the call NPC.cs:553 makes with NPCData.Movement.WalkSpeed, "
                        + "and the getter above reads it back. The 0.4.5 step's bridge goes through npc.NPCData, "
                        + "and 0.4.7's NPCMovement keeps its NPC in _npc",
                Emit = EmitSetWalkSpeed,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "get_RunSpeed", ParameterCount = 0,
                Because = SpeedStack + "; the top speed is the controller's _maxSpeed (NPCData.Movement.MaxSpeed, "
                        + "7 by default beside a 1.8 walk), which a normalized control of 1 runs at",
                Emit = EmitRunSpeed,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "set_RunSpeed", ParameterCount = 1,
                Because = SpeedStack + "; the top speed is the controller's _maxSpeed, set with SetMaxSpeed "
                        + "(NPCSpeedController.cs:35 on 0.4.7f12), which the getter above reads back. The 0.4.5 step's "
                        + "bridge goes through npc.NPCData, and 0.4.7's NPCMovement keeps its NPC in _npc",
                Emit = EmitSetRunSpeed,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "get_MovementSpeedScale", ParameterCount = 0,
                Because = SpeedStack + "; 0.4.5's MovementSpeedScale was the walk-to-run position the agent speed was "
                        + "lerped with. 0.4.7 has the resulting speed as MoveSpeed between DefaultSpeed and _maxSpeed "
                        + "(NPCSpeedController.cs:17-19, :109-121 on 0.4.7f12), so the position is read back from those. "
                        + "The 0.4.5 step's bridge needs ActiveSpeedControl, which 0.4.7 does not have",
                Emit = EmitGetSpeedScale,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "set_MovementSpeedScale", ParameterCount = 1,
                Because = SpeedStack + "; writing the scale wrote the base speed, and 0.4.7's base speed is the "
                        + "priority-0 \"default\" control SetDefaultSpeed writes (NPCSpeedController.cs:29-33 on 0.4.7f12). "
                        + "Every behaviour's control has priority 1 or more and still outranks it. The 0.4.5 step's "
                        + "bridge needs ActiveSpeedControl, which 0.4.7 does not have",
                Emit = EmitSetSpeedScale,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = SpeedControlType, OldName = ".ctor", ParameterCount = 3,
                ParameterTypes = new[] { "System.String", "System.Int32", "System.Single" },
                AllowOverload = true,   // beside 0.4.7's four-argument constructor
                Because = "0.4.6's NPCSpeedController.SpeedControl(id, priority, speed) took the speed as a "
                        + "fraction, the game's own default control being 0.08 (NPCSpeedController.cs:19-24, :27, "
                        + ":53 on 0.4.6f13); 0.4.7 moved the class to NPCs.SpeedControl and added a fourth "
                        + "parameter, type, that defaults to Normalized, a fraction of the top speed "
                        + "(SpeedControl.cs:35, NPCSpeedController.cs:46, :109-121 on 0.4.7f12). The old call is "
                        + "the new one with that default, which is what a rebuild of the old call against 0.4.7 "
                        + "compiles to",
                Emit = EmitSpeedControlWithoutType,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Health, OldName = "get_Invincible", ParameterCount = 0,
                Because = "0.4.7 copies NPCData.Health.Invincible into NPCHealth._invincible once and reads only the "
                        + "copy (NPCHealth.cs:35, :118, :232, :251, :270 on 0.4.7f12). The 0.4.5 step's bridge goes "
                        + "through npc.NPCData, and 0.4.7's NPCHealth keeps its NPC in _npc",
                Emit = (module, health) => EmitGetterRename(module, health, "get_Invincible", "_invincible"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Health, OldName = "set_Invincible", ParameterCount = 1,
                Because = "0.4.7 decides on NPCHealth._invincible alone (NPCHealth.cs:232, :251, :270 on 0.4.7f12), "
                        + "so the old setter writes that; writing NPCData.Health.Invincible after the NPC is up "
                        + "changes nothing",
                Emit = (module, health) => EmitSetterRename(module, health, "set_Invincible", "_invincible"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Movement, OldName = "UpdateSpeed", ParameterCount = 0,
                Because = SpeedStack + "; the controller recalculates on every change, so updating the speed is "
                        + "re-applying the current multiplier, which recalculates and pushes it to the agent",
                Emit = EmitUpdateSpeed,
            },

            // ---- behaviours and messaging ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.NPCs.Behaviour.NPCBehaviour",
                OldName = "ConsumeProduct", ParameterCount = 2,
                Because = "renamed: 0.4.7 has ConsumeProduct_Server(product, removeFromInventory) with the same "
                        + "arguments (NPCBehaviour.cs:163 on 0.4.7f6)",
                Emit = EmitConsumeProduct,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Messaging.MSGConversation",
                OldName = "set_contactName", ParameterCount = 1,
                Because = "0.4.7 reads a conversation's name from its MessageContactInfo (ContactName => _sender.Name, "
                        + "MSGConversation.cs:35, :79 on 0.4.7f6); renaming is writing _name into a copy of _sender and "
                        + "storing the copy back",
                Emit = EmitSetContactName,
            },

            // ---- panic and relationship (Section 97, built against interop older than 0.4.4) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.NPCs.NPC",
                OldName = "SetPanicked", ParameterCount = 0,
                Because = "renamed in 0.4.4: SetPanicked became the server RPC SetPanicked_Server, callable by a "
                        + "client, which panics the NPC on every peer (NPC.cs:1178-1190, :2925-2942 on 0.4.7f12); "
                        + "vanilla's own panic response calls exactly that (NPCResponses_Civilian.cs:208)",
                Emit = (module, npc) => EmitForward(module, npc, "SetPanicked", "SetPanicked_Server"),
            },
            Defaulted("Il2CppScheduleOne.NPCs.Relation.NPCRelationData", "SetRelationship", new[] { "System.Single" },
                      new object[] { true },
                      "SetRelationship took a network flag in 0.4.3, and the one-argument form sent the new value "
                    + "to every peer, which network = true does (NPCRelationData.cs:80-95 on 0.4.7f12)"),

            // ---- avatar culling and impostors (NetEye's security cameras) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Animation, OldName = "get_IsAvatarCulled", ParameterCount = 0,
                Because = Culling + "; culled is Avatar.IsCulled",
                Emit = EmitIsAvatarCulled,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Impostor, OldName = "DisableImpostor", ParameterCount = 0,
                Because = "0.4.7's impostor is Enable()/Disable() (AvatarImpostor.cs on 0.4.7f6)",
                Emit = (module, impostor) => EmitForward(module, impostor, "DisableImpostor", "Disable"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Impostor, OldName = "get_HasTexture", ParameterCount = 0,
                Because = "0.4.7's impostor records whether a texture was set in _impostorSet (SetTexture, "
                        + "AvatarImpostor.cs on 0.4.7f6)",
                Emit = (module, impostor) => EmitGetterRename(module, impostor, "get_HasTexture", "_impostorSet"),
            },
            NullGetter(AvatarType, "get_BodyMeshes", ReferenceArrayOf("UnityEngine.CoreModule", "UnityEngine", "SkinnedMeshRenderer")),
            NullGetter(AvatarType, "get_ShapeKeyMeshes", ReferenceArrayOf("UnityEngine.CoreModule", "UnityEngine", "SkinnedMeshRenderer")),
            NullGetter(AvatarType, "get_FaceMesh", module => TypeIn(module, "UnityEngine.CoreModule", "UnityEngine", "SkinnedMeshRenderer")),

            // ---- clothing and the police belt (Police Response Overhaul) ----
            // 0.4.6 dressed avatars in texture layers - a clothing item named a texture by path and an
            // application type. 0.4.7 dresses them in prefab AvatarObjects through Avatar.Appearance
            // (ClothingDefinition.ClothingAvatarObject, AvatarAppearance.cs on 0.4.7f6), so no path is left to
            // answer. Every caller in the mod checks the path for null before painting. A mod that only reads
            // the catalogue through these names gets it from ModFixes/MoonRocksTouristWardrobe, which fills the
            // two slots; with the slots empty both answer as below.
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Clothing, OldName = "get_ClothingAssetPath", ParameterCount = 0,
                Because = Layers,
                Emit = (module, clothing) => Held.EmitHeldGetter(module, clothing, "get_ClothingAssetPath", module.TypeSystem.String),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Clothing, OldName = "get_ApplicationType", ParameterCount = 0,
                Creates = ApplicationType,
                Because = Layers + "; the enum is put back so the member can name it, and every item answers "
                        + "BodyLayer (0), the one kind a caller cannot paint without a path",
                Emit = (module, clothing) =>
                {
                    var type = ApplicationTypeEnum(module);
                    var method = new MethodDefinition("get_ApplicationType",
                        MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, type);
                    var slot = Held.GetterSlot(module, clothing, "<polyfill>get_ApplicationType");
                    var il = method.Body.GetILProcessor();
                    var asked = il.Create(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Ldsfld, slot);
                    il.Emit(OpCodes.Dup);
                    il.Emit(OpCodes.Brtrue_S, asked);
                    il.Emit(OpCodes.Pop);
                    il.Emit(OpCodes.Ldc_I4_0);
                    il.Emit(OpCodes.Ret);
                    il.Append(asked);
                    il.Emit(OpCodes.Callvirt, Held.GetterInvoke(module));
                    il.Emit(OpCodes.Unbox_Any, module.TypeSystem.Int32);
                    il.Emit(OpCodes.Ret);
                    return AsProperty(clothing, method);
                },
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.PlayerScripts.PlayerClothing",
                OldName = "InsertClothing", ParameterCount = 1,
                Because = "renamed: 0.4.7's PlayerClothing.InsertClothingItem(ClothingInstance) puts an item into the "
                        + "slot its definition names, as InsertClothing did (PlayerClothing.cs:47 on 0.4.7f6)",
                Emit = (module, clothing) => EmitForward1(module, clothing, "InsertClothing", "InsertClothingItem"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Police.PoliceOfficer", OldName = "get_belt",
                ParameterCount = 0,
                Because = Belt + "; the old field answers null, so a caller that fills it when empty does nothing",
                Emit = (module, officer) => AsProperty(officer, EmitEmpty(module, "get_belt", module.GetType(OldBelt))),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Police.PoliceOfficer", OldName = "set_belt",
                ParameterCount = 1,
                Because = Belt + "; the officer finds its own belt in Awake, so storing one has nothing to do",
                Emit = (module, officer) => AsProperty(officer, EmitEmpty(module, "set_belt", module.TypeSystem.Void, module.GetType(OldBelt))),
            },

            // ---- storage ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Storage.StorableItemInstance",
                OldName = "get_StoredItem", ParameterCount = 0,
                Because = "renamed on 0.4.7f7: the IL2CPP interop of 0.4.7f7 has StorableItemInstance.StoredItemPrefab "
                        + "(still virtual, overridden by ProductItemInstance) and no StoredItem. 0.4.7f6 still has "
                        + "StoredItem (StorableItemInstance.cs:11), so there the member is present and nothing is added",
                Emit = (module, item) => EmitGetterRename(module, item, "get_StoredItem", "StoredItemPrefab"),
            },

            // ---- the screens after a night's sleep ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.DailySummary",
                OldName = "get_IsOpen", ParameterCount = 0,
                Because = "renamed in place: 0.4.6's DailySummary.IsOpen was set in Open and cleared in Close "
                        + "(DailySummary.cs:55, 72 on 0.4.6f13); 0.4.7 calls it IsInProgress, set when the summary "
                        + "starts and cleared in Close (DailySummary.cs:54, 73-77, 117-127 on 0.4.7f12)",
                Emit = (module, summary) => EmitGetterRename(module, summary, "get_IsOpen", "IsInProgress"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.RankUpCanvas",
                OldName = "get_IsRunning", ParameterCount = 0,
                Because = "renamed in place: RankUpCanvas.IsRunning on 0.4.6f13 (RankUpCanvas.cs:52) is "
                        + "IsInProgress on 0.4.7f12 (RankUpCanvas.cs:52, set in StartEvent :70, cleared in EndEvent :145)",
                Emit = (module, canvas) => EmitGetterRename(module, canvas, "get_IsRunning", "IsInProgress"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.RegionUnlockedCanvas",
                OldName = "get_IsRunning", ParameterCount = 0,
                Because = "renamed in place: RegionUnlockedCanvas.IsRunning on 0.4.6f13 (RegionUnlockedCanvas.cs:27) "
                        + "is IsInProgress on 0.4.7f12 (RegionUnlockedCanvas.cs:28, set in StartEvent :38, cleared "
                        + "in EndEvent :76)",
                Emit = (module, canvas) => EmitGetterRename(module, canvas, "get_IsRunning", "IsInProgress"),
            },

            // ---- properties a mod builds itself (ChemicalPlant) ----
            Empty("Il2CppScheduleOne.Property.Property", "set_EmployeeContainer", 1, m => m.TypeSystem.Void,
                  "0.4.6's Property declared a public Transform EmployeeContainer and no game code read or wrote it "
                  + "(Property.cs:83 is its only mention in Assembly-CSharp on 0.4.6f13); 0.4.7 dropped the field "
                  + "(Property.cs on 0.4.7f6), so a mod that fills it in while it builds a property has nothing "
                  + "left to tell the game",
                  module => TypeIn(module, "UnityEngine.CoreModule", "UnityEngine", "Transform")),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = ParkingSpot, OldName = "set_ParentLot", ParameterCount = 1,
                Because = ParentLot,
                Emit = (module, spot) => EmitSetterRename(module, spot, "set_ParentLot", "_parentParentLot"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = ParkingSpot, OldName = "get_ParentLot", ParameterCount = 0,
                Because = ParentLot,
                Emit = (module, spot) => EmitGetterRename(module, spot, "get_ParentLot", "_parentParentLot"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = CrimeData, OldName = "get_NearestOfficer", ParameterCount = 0,
                Because = NearestOfficer,
                Emit = (module, data) => EmitGetterRename(module, data, "get_NearestOfficer", "NearestActivePoliceOfficer"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = CrimeData, OldName = "set_NearestOfficer", ParameterCount = 1,
                Because = NearestOfficer,
                Emit = (module, data) => EmitSetterRename(module, data, "set_NearestOfficer", "NearestActivePoliceOfficer"),
            },
            Empty(TrashItem, "set_CurrentProperty", 1, m => m.TypeSystem.Void,
                  "0.4.6's trash kept the owned property it lies in as a cache that only its own RecheckProperty "
                  + "read and refreshed (TrashItem.cs:66, :249-263 on 0.4.6f13); 0.4.7's trash records no property "
                  + "and the getter put back for it answers from the bounds each time, so a value written here "
                  + "has no reader",
                  module => module.GetType("Il2CppScheduleOne.Property.Property")),
            Empty(Movement, "WarpToNavMesh", 0, m => m.TypeSystem.Void,
                  "0.4.6's NPCMovement.WarpToNavMesh() had an empty body (NPCMovement.cs:964-966 on 0.4.6f13) and "
                  + "0.4.7 dropped the method (NPCMovement.cs on 0.4.7f6); the call did nothing and does nothing"),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "get_CanGoInContainer", ParameterCount = 0,
                Because = CanGoInContainer,
                Emit = (module, trash) => EmitGetterRename(module, trash, "get_CanGoInContainer", "_canGoInTrashContainer"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "set_CanGoInContainer", ParameterCount = 1,
                Because = CanGoInContainer,
                Emit = (module, trash) => EmitSetterRename(module, trash, "set_CanGoInContainer", "_canGoInTrashContainer"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.GameTime.TimeManager",
                OldName = "SetTimeAndSync", ParameterCount = 1,
                Because = "0.4.6's SetTimeAndSync(time) set the time on the host and sent it to everyone through "
                        + "SetTimeData_Client (TimeManager.cs:317-326 on 0.4.6f13); 0.4.7's SetTime_Server(time) makes "
                        + "the same host check and the same send, and that send runs on the host too and sets the "
                        + "time there (TimeManager.cs:196-198, :321-331, :614-623 on 0.4.7f6)",
                Emit = (module, time) => EmitForward1(module, time, "SetTimeAndSync", "SetTime_Server"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.PlayerScripts.Player",
                OldName = "SetVisibleToLocalPlayer", ParameterCount = 1,
                Because = "0.4.6's SetVisibleToLocalPlayer(vis) recorded the flag, moved the avatar to the Player or "
                        + "the Invisible layer and called SetThirdPersonMeshesVisibility(vis) (Player.cs:1231-1243 on "
                        + "0.4.6f13); 0.4.7's SetThirdPersonMeshesVisibility moves the avatar to that layer itself "
                        + "(Player.cs:1649-1669 on 0.4.7f6) and the flag is still on the player (Player.cs:446)",
                Emit = EmitSetVisibleToLocalPlayer,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Dialogue.DialogueController",
                OldName = "get_GenericDialogue", ParameterCount = 0,
                Because = "0.4.6's controller held the dialogue StartGenericDialogue opens in its GenericDialogue "
                        + "field (DialogueController.cs:82, :129-147 on 0.4.6f13); 0.4.7's controller opens the one "
                        + "the DialogueManager holds and reads it through _genericConversation "
                        + "(DialogueController.cs:112, :143-161 on 0.4.7f6)",
                Emit = EmitGenericDialogue,
            },

            // ---- trash ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Grabber, OldName = "get_Instance", ParameterCount = 0,
                Because = EquippedGrabber,
                Emit = (module, grabber) => EmitEquippedGrabber(module, grabber, "get_Instance", asFlag: false),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Grabber, OldName = "get_IsEquipped", ParameterCount = 0,
                Because = EquippedGrabber,
                Emit = (module, grabber) => EmitEquippedGrabber(module, grabber, "get_IsEquipped", asFlag: true),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "SetPhysicsActive", ParameterCount = 1,
                Because = "0.4.6's trash rested kinematic and SetPhysicsActive(true) woke it: called when it was dragged "
                        + "or hit, undone a minute later (TrashItem.cs:91-107, :265-292 on 0.4.6f13). 0.4.7's trash is "
                        + "never kinematic and rests asleep, so nothing would wake a body made kinematic "
                        + "(TrashItem.cs:48-60, Draggable.cs:224-240 on 0.4.7f6): true makes it non-kinematic and "
                        + "wakes it, false puts it to sleep, which a drag or a hit ends as it did on 0.4.6",
                Emit = EmitSetPhysicsActive,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "get_Draggable", ParameterCount = 0,
                Because = "0.4.6's trash item held its Draggable in a public field (TrashItem.cs:41 on 0.4.6f13); "
                        + "0.4.7 keeps a TrashItemDraggable, which is a Draggable, in _draggable "
                        + "(TrashItem.cs:38, :51, TrashItemDraggable.cs:9 on 0.4.7f6)",
                Emit = EmitTrashDraggable,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "get_colliders", ParameterCount = 0,
                Because = "0.4.6's trash item kept GetComponentsInChildren<Collider>() in its colliders field "
                        + "(TrashItem.cs:54, :133-136 on 0.4.6f13); 0.4.7 keeps no such list (TrashItem.cs on "
                        + "0.4.7f6), so the getter collects them when asked",
                Emit = EmitTrashColliders,
            },
            Empty(TrashItem, "set_colliders", 1, m => m.TypeSystem.Void,
                  "0.4.6's trash item kept its colliders in a field a mod could fill (TrashItem.cs:54 on 0.4.6f13); "
                  + "0.4.7 keeps no list (TrashItem.cs on 0.4.7f7) and the getter put back for it collects them "
                  + "each time, so a list written here has no reader",
                  ReferenceArrayOf("UnityEngine.PhysicsModule", "UnityEngine", "Collider")),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "SetCollidersEnabled", ParameterCount = 1,
                Because = "0.4.6's SetCollidersEnabled(enabled) set enabled on each collider in the item's list "
                        + "(TrashItem.cs:294-304 on 0.4.6f13); 0.4.7 keeps no list, so the switch is the body's "
                        + "detectCollisions: off takes all of the body's colliders out of the simulation, on puts "
                        + "back those that are enabled and leaves one a mod disabled itself disabled",
                Emit = EmitSetCollidersEnabled,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem,
                OldName = "SetContinuousCollisionDetection", ParameterCount = 0,
                Because = "0.4.6's SetContinuousCollisionDetection() made the body continuous and active and went "
                        + "back to discrete a minute later (TrashItem.cs:266-281 on 0.4.6f13); 0.4.7 makes a body "
                        + "continuous while it is dragged and gives it its own mode back on release "
                        + "(Draggable.cs:224-242, :266-275 on 0.4.7f7), so the body goes continuous, non-kinematic "
                        + "and awake here and the next drag puts its mode back",
                Emit = EmitSetContinuousCollisionDetection,
            },
            Empty(TrashItem, "InitializeSaveable", 0, m => m.TypeSystem.Void,
                  "0.4.6's trash item was a saveable of its own and InitializeSaveable() registered it with the "
                  + "SaveManager, from Start (TrashItem.cs:110-121 on 0.4.6f13); 0.4.7's trash is no saveable and "
                  + "the TrashManager writes every item on its list (TrashItem.cs:13, :105-108, "
                  + "TrashManager.cs:301-306 on 0.4.7f7), so there is nothing to register"),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = TrashItem, OldName = "set_Draggable", ParameterCount = 1,
                Because = "0.4.6's trash item held its Draggable in a public field a mod could write (TrashItem.cs:41 "
                        + "on 0.4.6f13); 0.4.7 holds a TrashItemDraggable in _draggable, finds it itself in Awake and "
                        + "only asks it whether it is being dragged (TrashItem.cs:38, :51, :80-83 on 0.4.7f7), so a "
                        + "draggable of that kind is stored and any other value leaves the one Awake found",
                Emit = EmitSetTrashDraggable,
            },

            // ---- the draggable a trash item is picked up by ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DraggableType, OldName = "get_IntObj", ParameterCount = 0,
                Because = Interactable,
                Emit = (module, draggable) => EmitGetterRename(module, draggable, "get_IntObj", "_interactable"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DraggableType, OldName = "set_IntObj", ParameterCount = 1,
                Because = Interactable,
                Emit = (module, draggable) => EmitSetterRename(module, draggable, "set_IntObj", "_interactable"),
            },
            Empty(DraggableType, "get_CreateCoM", 0, m => m.TypeSystem.Boolean, CentreOfMass),
            Empty(DraggableType, "set_CreateCoM", 1, m => m.TypeSystem.Void, CentreOfMass, m => m.TypeSystem.Boolean),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Trash.TrashManager",
                OldName = "get_TRASH_ITEM_LIMIT", ParameterCount = 0,
                Because = "renamed: the 2000 item limit is TrashItemLimit on 0.4.7 (TrashManager.cs:33 on 0.4.6f13; "
                        + ":34 on 0.4.7f6)",
                Emit = EmitTrashItemLimit,
            },

            // ---- two renames (Tweakables) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.PlayerScripts.PlayerMovement",
                OldName = "SetPlayerRotation", ParameterCount = 1,
                Because = "renamed: 0.4.6's SetPlayerRotation(Quaternion) turned the player to the rotation's yaw "
                        + "with the controller off (PlayerMovement.cs:683-689 on 0.4.6f13); 0.4.7f12 has "
                        + "SetRotation(Quaternion) in its place, beside the same LerpPlayerRotation",
                Emit = (module, movement) => EmitForward1(module, movement, "SetPlayerRotation", "SetRotation"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Product.ProductIconManager",
                OldName = "GenerateIcons", ParameterCount = 1,
                Because = "renamed: 0.4.6's GenerateIcons(productID) made one icon per packaging and returned the "
                        + "product's own sprite (ProductIconManager.cs:64-94 on 0.4.6f13); 0.4.7f12 calls it "
                        + "GenerateRuntimeIcons(productID), with the same return",
                Emit = (module, icons) => EmitForward1(module, icons, "GenerateIcons", "GenerateRuntimeIcons"),
            },

            // ---- the joining player's saved data (Ndrangheta) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = PlayerType,
                OldName = "get_playerDataRetrieveReturned", ParameterCount = 0,
                Because = "renamed: 0.4.6's player raised playerDataRetrieveReturned once its saved data had been "
                        + "applied (Player.cs:447, :1476, :2746 on 0.4.6f13); 0.4.7 raises PlayerLoaded at the same "
                        + "point, the end of SetPlayerData_Client (Player.cs:448, :715-717, :2809 on 0.4.7f7)",
                Emit = (module, player) => EmitGetterRename(module, player, "get_playerDataRetrieveReturned", "PlayerLoaded"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = PlayerType,
                OldName = "RequestPlayerData", ParameterCount = 1, ParameterTypes = new[] { "System.String" },
                Because = "0.4.6's RequestPlayerData(playerCode) asked the server for the player's saved data "
                        + "(Player.cs:694, :810 on 0.4.6f13); 0.4.7's RequestPlayerData_Server(playerCode, isHost) "
                        + "asks the same and is told whether the asker is the host, which the game reads from "
                        + "InstanceFinder.IsHost (Player.cs:687, :823 on 0.4.7f7)",
                Emit = EmitRequestPlayerData,
            },

            // ---- the enforcer's look (Cartel Enforcer, NACops) ----
            Empty(AvatarType, "SetAdditionalWeight", 1, m => m.TypeSystem.Void,
                  "0.4.6's AvatarEffects wrote its own additional weight back into the avatar every frame the "
                + "avatar was not culled (AvatarEffects.cs:107-114 on 0.4.6f13), so a mod's value lasted until "
                + "the next frame; 0.4.7 keeps that weight in AvatarEffects alone and has no setter on the avatar",
                  m => m.TypeSystem.Single),
            Empty(AvatarType, "get_onSettingsLoaded", 0,
                  m => TypeIn(m, "UnityEngine.CoreModule", "UnityEngine.Events", "UnityEvent"),
                  "0.4.6 raised onSettingsLoaded after a look was applied (Avatar.cs:111, :350, :394 on "
                + "0.4.6f13); 0.4.7 raises AvatarAppearance.OnNakedAppearanceChanged instead "
                + "(AvatarAppearance.cs:112 on 0.4.7f12), and the event reads as null, which every caller "
                + "checks for before raising it"),
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Impostor, OldName = "EnableImpostor", ParameterCount = 0,
                Because = "0.4.7's impostor is Enable()/Disable(), and Enable also moves it to the hips first "
                        + "(AvatarImpostor.cs:42-46 on 0.4.7f12; EnableImpostor, AvatarImpostor.cs:25-28 on 0.4.6f13)",
                Emit = (module, impostor) => EmitForward(module, impostor, "EnableImpostor", "Enable"),
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Impostor, OldName = "SetAvatarSettings", ParameterCount = 1,
                Because = "0.4.6's SetAvatarSettings(settings) put the settings' impostor texture on the impostor "
                        + "(AvatarImpostor.cs:11-23 on 0.4.6f13); 0.4.7's SetTexture(texture) does the same with "
                        + "the texture alone (AvatarImpostor.cs:22-33 on 0.4.7f12)",
                Emit = EmitSetAvatarSettings,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Health, OldName = "set_Health", ParameterCount = 1,
                Because = "0.4.6's Health setter wrote the synced value as the server (NPCHealth.cs:48-60, :84-101 "
                        + "on 0.4.6f13); 0.4.7 keeps it in _currentHealth with no setter, and its own writes set "
                        + "the field and the SyncVar the same way (NPCHealth.cs:29-43, :73-90 on 0.4.7f12). 0.4.6 "
                        + "also read MaxHealth live from NPCData.Health, which 0.4.7 copies once in SetHealthData "
                        + "(NPCHealth.cs:71, :115-121), so the write takes the NPC data's current maximum along",
                Emit = EmitSetHealth,
            },

            // ---- the active speed (NACops) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.NPCs.NPCSpeedController",
                OldName = "get_ActiveSpeedControl", ParameterCount = 0,
                Because = "0.4.6 kept the top of the speed control stack as ActiveSpeedControl "
                        + "(NPCSpeedController.cs:99-105 on 0.4.6f13); 0.4.7 sorts the stack by priority and moves "
                        + "by its first entry (NPCSpeedController.cs:109-128 on 0.4.7f12)",
                Emit = EmitActiveSpeedControl,
            },
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = SpeedControlType, OldName = "get_speed", ParameterCount = 0,
                Because = "0.4.6's speed field is 0.4.7's Speed, the same number for a control made with the old "
                        + "constructor (SpeedControl.cs:15, :27 on 0.4.7f12); the two controls 0.4.7 sets in metres "
                        + "per second, default and rainy, were 0.08 on 0.4.6 (NPCSpeedController.cs:27, :53, "
                        + "NPCActions.cs:113 on 0.4.6f13); standing still is a negative number on 0.4.6 and 0 on "
                        + "0.4.7 (NPCMovement.cs:403-408 on 0.4.6f13, SpeedControl.cs:149-157 on 0.4.7f12)",
                Emit = EmitControlSpeed,
            },

            // ---- the Benzies logo (Cartel Enforcer) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.NPCs.NPC",
                OldName = "GetMessagingIcon", ParameterCount = 0,
                Because = "0.4.6 answered the mugshot, and Thomas his MessagingIcon (NPC.cs:410-413, Thomas.cs:28-31 "
                        + "on 0.4.6f13); 0.4.7 dropped both methods and kept the field and the mugshot "
                        + "(Thomas.cs:20, NPC.cs:206 on 0.4.7f12)",
                Emit = EmitGetMessagingIcon,
            },

            // ---- the dock's parking spot (DeliverySpotsRevived) ----
            Empty(ParkingSpot, "set_OccupantVehicle_Readonly", 1, m => m.TypeSystem.Void,
                  "0.4.6's OccupantVehicle_Readonly mirrored OccupantVehicle for the inspector and nothing read it "
                + "(ParkingSpot.cs:14-15, :41-45 on 0.4.6f13); 0.4.7 dropped it (ParkingSpot.cs on 0.4.7f12)",
                  m => m.GetType("Il2CppScheduleOne.Vehicles.LandVehicle")),

            // ---- the road graph's name (DaffysHills) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Vehicles.AI.VehicleAgent",
                OldName = "get_RoadGraphName", ParameterCount = 0,
                Because = "renamed: 0.4.6's RoadGraphName is 0.4.7's RoadNodesGraphName, both \"Road Nodes\" "
                        + "(VehicleAgent.cs:50 on 0.4.6f13 and on 0.4.7f12)",
                Emit = EmitRoadGraphName,
            },

            // ---- stack limit (CustomStackSizes 1.3.5, built against interop older than 0.4.4) ----
            new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.ItemFramework.ItemDefinition",
                OldName = "get_DEFAULT_STACK_LIMIT", ParameterCount = 0,
                Because = "moved in 0.4.4: the const ItemDefinition.DEFAULT_STACK_LIMIT (ItemFramework/ItemDefinition.cs:11 "
                        + "on 0.4.3f3) is BaseItemDefinition.DefaultStackLimit in ScheduleOne.Core, the base class of "
                        + "ItemDefinition (BaseItemDefinition.cs:37 in the 0.4.7f12 interop)",
                Emit = EmitDefaultStackLimit,
            },
        };

        // ---------------------------------------------------------------- the enforcer, the speed, the dock

        /// <summary><c>impostor.SetAvatarSettings(settings)</c>: <c>impostor.SetTexture(settings.ImpostorTexture)</c>.</summary>
        /// <remarks>0.4.6 threw on null settings; here they change nothing.</remarks>
        private static MethodDefinition EmitSetAvatarSettings(ModuleDefinition module, TypeDefinition impostor)
        {
            var settings = module.GetType("Il2CppScheduleOne.AvatarFramework.AvatarSettings");
            var texture = Getter(settings, "ImpostorTexture");
            var setTexture = Method(impostor, "SetTexture", 1);
            if (texture == null || setTexture == null || setTexture.IsStatic) return null;

            var method = new MethodDefinition("SetAvatarSettings", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("settings", ParameterAttributes.None,
                                                          module.ImportReference(settings)));
            var il = method.Body.GetILProcessor();
            var end = il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse, end);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, module.ImportReference(texture));
            il.Emit(OpCodes.Call, module.ImportReference(setTexture));
            il.Append(end);
            return method;
        }

        /// <summary><c>health.Health = value</c>, as 0.4.6's setter did it.</summary>
        /// <remarks>
        /// <code>
        /// var data = _npc?.NPCData?.Health; if (data != null) MaxHealth = data.MaxHealth;
        /// _currentHealth = value; syncVar____currentHealth?.SetValue(value, true);
        /// </code>
        /// The two writes are 0.4.7's own set-as-server (NPCHealth.cs:73-90 on 0.4.7f12). Its interop
        /// property <c>SyncAccessor__currentHealth</c> would be shorter, but that setter hands the wrapper's
        /// bool argument a pointer into the float (Il2CppScheduleOne.NPCs/NPCHealth.cs:722-728 in the interop),
        /// so the host would skip the write for most values.
        /// </remarks>
        private static MethodDefinition EmitSetHealth(ModuleDefinition module, TypeDefinition health)
        {
            var setField = Method(health, "set__currentHealth", 1);
            var getSync = Getter(health, "syncVar____currentHealth");
            var setMax = Method(health, "set_MaxHealth", 1);
            var getNpc = Getter(health, "_npc");
            if (setField == null || getSync == null || setMax == null || getNpc == null) return null;

            var getData = Getter(getNpc.ReturnType.Resolve(), "NPCData");
            var getDataHealth = getData == null ? null : Getter(getData.ReturnType.Resolve(), "Health");
            var healthData = getDataHealth?.ReturnType.Resolve();
            var getMax = healthData == null || healthData.IsValueType ? null : Getter(healthData, "MaxHealth");
            if (getMax == null) return null;

            if (getSync.ReturnType is not GenericInstanceType syncInstance) return null;
            var setValueDefinition = Method(syncInstance.Resolve(), "SetValue", 2);
            if (setValueDefinition == null) return null;
            var setValue = Against(module, setValueDefinition, module.ImportReference(syncInstance));

            var method = new MethodDefinition("set_Health",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Single));
            var data = new VariableDefinition(module.ImportReference(getDataHealth.ReturnType));
            var sync = new VariableDefinition(module.ImportReference(syncInstance));
            method.Body.Variables.Add(data);
            method.Body.Variables.Add(sync);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var write = il.Create(OpCodes.Ldarg_0);
            var end = il.Create(OpCodes.Ret);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, module.ImportReference(getNpc));
            il.Emit(OpCodes.Dup);
            var noNpc = il.Create(OpCodes.Pop);
            il.Emit(OpCodes.Brfalse, noNpc);
            il.Emit(OpCodes.Call, module.ImportReference(getData));
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse, noNpc);
            il.Emit(OpCodes.Call, module.ImportReference(getDataHealth));
            il.Emit(OpCodes.Stloc, data);
            il.Emit(OpCodes.Ldloc, data);
            il.Emit(OpCodes.Brfalse, write);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, data);
            il.Emit(OpCodes.Call, module.ImportReference(getMax));
            il.Emit(OpCodes.Call, module.ImportReference(setMax));
            il.Emit(OpCodes.Br, write);
            il.Append(noNpc);

            il.Append(write);                                   // ldarg.0
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, module.ImportReference(setField));
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, module.ImportReference(getSync));
            il.Emit(OpCodes.Stloc, sync);
            il.Emit(OpCodes.Ldloc, sync);
            il.Emit(OpCodes.Brfalse, end);
            il.Emit(OpCodes.Ldloc, sync);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Call, setValue);
            il.Append(end);
            return AsProperty(health, method);
        }

        /// <summary><c>controller.ActiveSpeedControl</c>: the first entry of the sorted stack, or null.</summary>
        private static MethodDefinition EmitActiveSpeedControl(ModuleDefinition module, TypeDefinition controller)
        {
            var getStack = Getter(controller, "_speedControlStack");
            if (getStack?.ReturnType is not GenericInstanceType listInstance) return null;
            var list = listInstance.Resolve();
            var countDefinition = Getter(list, "Count");
            var itemDefinition = Method(list, "get_Item", 1);
            if (countDefinition == null || itemDefinition == null) return null;
            var count = Against(module, countDefinition, module.ImportReference(listInstance));
            var item = Against(module, itemDefinition, module.ImportReference(listInstance));

            var method = new MethodDefinition("get_ActiveSpeedControl",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(listInstance.GenericArguments[0]));
            var stack = new VariableDefinition(module.ImportReference(listInstance));
            method.Body.Variables.Add(stack);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Ldnull);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, module.ImportReference(getStack));
            il.Emit(OpCodes.Stloc, stack);
            il.Emit(OpCodes.Ldloc, stack);
            il.Emit(OpCodes.Brfalse, none);
            il.Emit(OpCodes.Ldloc, stack);
            il.Emit(OpCodes.Callvirt, count);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ble, none);
            il.Emit(OpCodes.Ldloc, stack);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Callvirt, item);
            il.Emit(OpCodes.Ret);
            il.Append(none);
            il.Emit(OpCodes.Ret);
            AsProperty(controller, method);

            // A mod built on 0.4.6 asks for the nested NPCSpeedController.SpeedControl as the return type, and
            // the runtime matches that too: the plain form alone throws MissingMethodException in its face.
            var standIn = Core.ShadowTypes.Shadowing(module, listInstance.GenericArguments[0]);
            if (standIn == null) return method;
            controller.Methods.Add(method);

            var underOldName = new MethodDefinition("get_ActiveSpeedControl",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, standIn);
            var wrap = underOldName.Body.GetILProcessor();
            wrap.Emit(OpCodes.Ldarg_0);
            wrap.Emit(OpCodes.Call, method);
            return Core.ShadowTypes.EmitRewrap(module, wrap, standIn, out _) ? underOldName : null;
        }

        /// <summary>
        /// <c>control.speed</c>: the 0.4.6 number, a share of the way from walking to running.
        /// </summary>
        /// <remarks>
        /// A Normalized control still holds that share. An Absolute one holds metres per second, which a mod
        /// clamping to 0-1 reads as a full run. 0.4.7 makes only two of those, "default" and "rainy"
        /// (NPCSpeedController.cs:32, NPCActions.cs:116 on 0.4.7f12), and 0.4.6 made both with 0.08
        /// (NPCSpeedController.cs:27, :53, NPCActions.cs:113 on 0.4.6f13).
        ///
        /// A share of 0 is the walking pace on 0.4.6, which said "stand still" with a negative number
        /// (NPCMovement.cs:403-408 on 0.4.6f13). On 0.4.7 a share of 0 stands still and a negative one is clamped
        /// to it (SpeedControl.cs:149-157, NPCSpeedController.cs:109-116 on 0.4.7f12), so a control that holds an
        /// NPC in place reads negative here. A mod clamping to 0-1 still gets 0.
        /// </remarks>
        private static MethodDefinition EmitControlSpeed(ModuleDefinition module, TypeDefinition control)
        {
            var speed = Getter(control, "Speed");
            var kind = Getter(control, "Type");
            if (speed == null || speed.IsStatic || kind == null) return null;

            var method = new MethodDefinition("get_speed",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(speed.ReturnType));
            var il = method.Body.GetILProcessor();
            var normalized = il.Create(OpCodes.Ldarg_0);
            var moves = il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, kind);
            il.Emit(OpCodes.Brfalse, normalized);     // EType.Normalized is 0 (SpeedControl.cs:9-13 on 0.4.7f12)
            il.Emit(OpCodes.Ldc_R4, 0.08f);
            il.Emit(OpCodes.Ret);
            il.Append(normalized);
            il.Emit(OpCodes.Call, speed);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Bgt, moves);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ldc_R4, -1f);
            il.Emit(OpCodes.Ret);
            il.Append(moves);
            return AsProperty(control, method);
        }

        /// <summary>
        /// <c>npc.GetMessagingIcon()</c>: Thomas's MessagingIcon when it is set, otherwise the mugshot.
        /// </summary>
        private static MethodDefinition EmitGetMessagingIcon(ModuleDefinition module, TypeDefinition npc)
        {
            var thomas = module.GetType("Il2CppScheduleOne.NPCs.CharacterClasses.Thomas");
            var getIcon = Getter(thomas, "MessagingIcon");
            var getMugshot = Getter(npc, "MugshotSprite");
            var tryCast = thomas == null ? null : GenericUp(module, npc, "TryCast", thomas);
            if (getIcon == null || getMugshot == null || tryCast == null) return null;

            var method = new MethodDefinition("GetMessagingIcon", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(getMugshot.ReturnType));
            var il = method.Body.GetILProcessor();
            var mugshot = il.Create(OpCodes.Ldarg_0);
            var dropped = il.Create(OpCodes.Pop);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, tryCast);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse, dropped);
            il.Emit(OpCodes.Call, module.ImportReference(getIcon));
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse, dropped);
            il.Emit(OpCodes.Ret);
            il.Append(dropped);
            il.Append(mugshot);
            il.Emit(OpCodes.Call, module.ImportReference(getMugshot));
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary><c>VehicleAgent.RoadGraphName</c>: <c>VehicleAgent.RoadNodesGraphName</c>.</summary>
        private static MethodDefinition EmitRoadGraphName(ModuleDefinition module, TypeDefinition agent)
        {
            var target = Getter(agent, "RoadNodesGraphName");
            if (target == null || !target.IsStatic) return null;
            var method = new MethodDefinition("get_RoadGraphName",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(target.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Call, module.ImportReference(target));
            il.Emit(OpCodes.Ret);
            return AsProperty(agent, method);
        }

        /// <summary><c>ItemDefinition.DEFAULT_STACK_LIMIT</c>: <c>BaseItemDefinition.DefaultStackLimit</c>.</summary>
        private static MethodDefinition EmitDefaultStackLimit(ModuleDefinition module, TypeDefinition definition)
        {
            var target = MethodUp(definition, "get_DefaultStackLimit", 0);
            if (target == null || !target.IsStatic) return null;
            var method = new MethodDefinition("get_DEFAULT_STACK_LIMIT",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(target.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Call, module.ImportReference(target));
            il.Emit(OpCodes.Ret);
            return AsProperty(definition, method);
        }

        // ---------------------------------------------------------------- speeds

        internal static MethodDefinition Controller(TypeDefinition movement, out TypeDefinition controller)
        {
            var get = Getter(movement, "SpeedController");
            controller = get?.ReturnType?.Resolve();
            return get;
        }

        /// <summary>
        /// <c>new SpeedControl(id, priority, speed)</c>: <c>new SpeedControl(id, priority, speed, Normalized)</c>.
        /// </summary>
        /// <remarks>
        /// A mod compiled against 0.4.6 names the old nested class, which Polyfill puts back as a class
        /// deriving from this one. A constructor is not inherited, so the injector gives that class the same
        /// constructor, chained to this one.
        /// </remarks>
        private static MethodDefinition EmitSpeedControlWithoutType(ModuleDefinition module, TypeDefinition control)
        {
            MethodDefinition full = null;
            foreach (var candidate in control.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 4
                    && candidate.Parameters[0].ParameterType.FullName == "System.String"
                    && candidate.Parameters[1].ParameterType.FullName == "System.Int32"
                    && candidate.Parameters[2].ParameterType.FullName == "System.Single"
                    && candidate.Parameters[3].ParameterType.FullName == SpeedControlType + "/EType")
                    full = candidate;
            if (full == null) return null;

            var method = new MethodDefinition(".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("id", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("priority", ParameterAttributes.None, module.TypeSystem.Int32));
            method.Parameters.Add(new ParameterDefinition("speed", ParameterAttributes.None, module.TypeSystem.Single));

            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Ldc_I4_0);   // SpeedControl.EType.Normalized
            il.Emit(OpCodes.Call, full);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitWalkSpeed(ModuleDefinition module, TypeDefinition movement)
        {
            var walk = Getter(movement, "DefaultWalkSpeed");
            if (walk == null) return null;
            var method = new MethodDefinition("get_WalkSpeed",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Single);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, walk);
            il.Emit(OpCodes.Ret);
            return AsProperty(movement, method);
        }

        private static MethodDefinition EmitSetWalkSpeed(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var set = Method(controller, "SetDefaultSpeed", 1);
            if (getController == null || set == null) return null;
            var method = new MethodDefinition("set_WalkSpeed",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Single));
            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Pop);
            // var c = SpeedController; if (c != null) c.SetDefaultSpeed(value);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse_S, none);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, set);
            il.Emit(OpCodes.Ret);
            il.Append(none);
            il.Emit(OpCodes.Ret);
            return AsProperty(movement, method);
        }

        private static MethodDefinition EmitRunSpeed(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var max = Getter(controller, "_maxSpeed");
            if (getController == null || max == null) return null;
            var method = new MethodDefinition("get_RunSpeed",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Single);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Call, max);
            // var c = SpeedController; return c == null ? 7f : c._maxSpeed;   (7 is the controller's own default)
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue_S, have);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ldc_R4, 7f);
            il.Emit(OpCodes.Ret);
            il.Append(have);
            il.Emit(OpCodes.Ret);
            return AsProperty(movement, method);
        }

        private static MethodDefinition EmitSetRunSpeed(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var set = Method(controller, "SetMaxSpeed", 1);
            if (getController == null || set == null) return null;
            var method = new MethodDefinition("set_RunSpeed",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Single));
            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Pop);
            // var c = SpeedController; if (c != null) c.SetMaxSpeed(value);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse_S, none);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, set);
            il.Emit(OpCodes.Ret);
            il.Append(none);
            il.Emit(OpCodes.Ret);
            return AsProperty(movement, method);
        }

        /// <summary>The walk-to-run position of the current speed, 0 at DefaultSpeed and 1 at _maxSpeed.</summary>
        private static MethodDefinition EmitGetSpeedScale(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var getWalk = Getter(controller, "DefaultSpeed");
            var getMax = Getter(controller, "_maxSpeed");
            var getSpeed = Getter(controller, "MoveSpeed");
            if (getController == null || getWalk == null || getMax == null || getSpeed == null) return null;
            var method = new MethodDefinition("get_MovementSpeedScale",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Single);
            var c = new VariableDefinition(module.ImportReference(controller));
            var walk = new VariableDefinition(module.TypeSystem.Single);
            var span = new VariableDefinition(module.TypeSystem.Single);
            var r = new VariableDefinition(module.TypeSystem.Single);
            method.Body.Variables.Add(c);
            method.Body.Variables.Add(walk);
            method.Body.Variables.Add(span);
            method.Body.Variables.Add(r);
            method.Body.InitLocals = true;
            var il = method.Body.GetILProcessor();
            var zero = il.Create(OpCodes.Ldc_R4, 0f);
            var notBelow = il.Create(OpCodes.Ldloc, r);
            var done = il.Create(OpCodes.Ldloc, r);

            // var c = SpeedController; if (c == null) return 0;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Stloc, c);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Brfalse, zero);

            // var walk = c.DefaultSpeed; var span = c._maxSpeed - walk; if (span <= 0) return 0;
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Call, getWalk);
            il.Emit(OpCodes.Stloc, walk);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Call, getMax);
            il.Emit(OpCodes.Ldloc, walk);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Stloc, span);
            il.Emit(OpCodes.Ldloc, span);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Ble_Un, zero);

            // var r = (c.MoveSpeed - walk) / span; return Mathf.Clamp01(r);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Call, getSpeed);
            il.Emit(OpCodes.Ldloc, walk);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldloc, span);
            il.Emit(OpCodes.Div);
            il.Emit(OpCodes.Stloc, r);
            il.Emit(OpCodes.Ldloc, r);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Bge_Un, notBelow);
            il.Emit(OpCodes.Br, zero);
            il.Append(notBelow);
            il.Emit(OpCodes.Ldc_R4, 1f);
            il.Emit(OpCodes.Ble_Un, done);
            il.Emit(OpCodes.Ldc_R4, 1f);
            il.Emit(OpCodes.Ret);
            il.Append(done);
            il.Emit(OpCodes.Ret);
            il.Append(zero);
            il.Emit(OpCodes.Ret);
            return AsProperty(movement, method);
        }

        /// <summary>
        /// Writes the base speed at the old walk-to-run position into the "default" control, the slot
        /// SetDefaultSpeed fills, so a behaviour's own control still wins over it.
        /// </summary>
        private static MethodDefinition EmitSetSpeedScale(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var getWalk = Getter(controller, "DefaultSpeed");
            var getMax = Getter(controller, "_maxSpeed");
            var add = Method(controller, "AddSpeedControl", 4);
            if (getController == null || getWalk == null || getMax == null || add == null) return null;
            var method = new MethodDefinition("set_MovementSpeedScale",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Single));
            var c = new VariableDefinition(module.ImportReference(controller));
            var v = new VariableDefinition(module.TypeSystem.Single);
            var walk = new VariableDefinition(module.TypeSystem.Single);
            method.Body.Variables.Add(c);
            method.Body.Variables.Add(v);
            method.Body.Variables.Add(walk);
            method.Body.InitLocals = true;
            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Ret);
            var notBelow = il.Create(OpCodes.Ldloc, v);
            var notAbove = il.Create(OpCodes.Ldloc, c);

            // var c = SpeedController; if (c == null) return;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Stloc, c);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Brfalse, none);

            // var v = Mathf.Clamp01(value);   (0.4.5 lerped with it, and Lerp clamps)
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Stloc, v);
            il.Emit(OpCodes.Ldloc, v);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Bge_Un, notBelow);
            il.Emit(OpCodes.Ldc_R4, 0f);
            il.Emit(OpCodes.Stloc, v);
            il.Append(notBelow);
            il.Emit(OpCodes.Ldc_R4, 1f);
            il.Emit(OpCodes.Ble_Un, notAbove);
            il.Emit(OpCodes.Ldc_R4, 1f);
            il.Emit(OpCodes.Stloc, v);

            // var walk = c.DefaultSpeed;
            // c.AddSpeedControl("default", walk + (c._maxSpeed - walk) * v, 0, SpeedControl.EType.Absolute);
            il.Append(notAbove);
            il.Emit(OpCodes.Call, getWalk);
            il.Emit(OpCodes.Stloc, walk);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Ldstr, "default");
            il.Emit(OpCodes.Ldloc, walk);
            il.Emit(OpCodes.Ldloc, c);
            il.Emit(OpCodes.Call, getMax);
            il.Emit(OpCodes.Ldloc, walk);
            il.Emit(OpCodes.Sub);
            il.Emit(OpCodes.Ldloc, v);
            il.Emit(OpCodes.Mul);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ldc_I4_1);   // SpeedControl.EType.Absolute
            il.Emit(OpCodes.Call, add);
            il.Append(none);
            return AsProperty(movement, method);
        }

        private static MethodDefinition EmitUpdateSpeed(ModuleDefinition module, TypeDefinition movement)
        {
            var getController = Controller(movement, out var controller);
            var set = Method(controller, "SetSpeedMultiplier", 1);
            var multiplier = Getter(controller, "_speedMultiplier");
            if (getController == null || set == null || multiplier == null) return null;
            var method = new MethodDefinition("UpdateSpeed",
                MethodAttributes.Public | MethodAttributes.HideBySig, module.TypeSystem.Void);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Dup);
            // var c = SpeedController; if (c == null) return; c.SetSpeedMultiplier(c._speedMultiplier);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getController);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue_S, have);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ret);
            il.Append(have);
            il.Emit(OpCodes.Call, multiplier);
            il.Emit(set.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, set);
            il.Emit(OpCodes.Ret);
            return method;
        }

        // ---------------------------------------------------------------- consume, messages

        private static MethodDefinition EmitConsumeProduct(ModuleDefinition module, TypeDefinition behaviour)
        {
            var target = Method(behaviour, "ConsumeProduct_Server", 2);
            if (target == null || target.IsStatic) return null;
            var method = new MethodDefinition("ConsumeProduct",
                MethodAttributes.Public | MethodAttributes.HideBySig, module.TypeSystem.Void);
            foreach (var p in target.Parameters)
                method.Parameters.Add(new ParameterDefinition(p.Name, ParameterAttributes.None,
                                                              module.ImportReference(p.ParameterType)));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg, method.Parameters[0]);
            il.Emit(OpCodes.Ldarg, method.Parameters[1]);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitSetContactName(ModuleDefinition module, TypeDefinition conversation)
        {
            var getSender = Getter(conversation, "_sender");
            var setSender = Method(conversation, "set__sender", 1);
            var info = getSender?.ReturnType?.Resolve();
            var setName = Method(info, "set__name", 1);
            if (getSender == null || setSender == null || setName == null) return null;

            var method = new MethodDefinition("set_contactName",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            var value = new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.String);
            method.Parameters.Add(value);
            var s = new VariableDefinition(module.ImportReference(getSender.ReturnType));
            method.Body.Variables.Add(s);
            method.Body.InitLocals = true;
            var il = method.Body.GetILProcessor();
            // var s = _sender; s._name = value; _sender = s;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getSender);
            il.Emit(OpCodes.Stloc, s);
            il.Emit(info.IsValueType ? OpCodes.Ldloca : OpCodes.Ldloc, s);
            il.Emit(OpCodes.Ldarg, value);
            il.Emit(OpCodes.Call, setName);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, s);
            il.Emit(OpCodes.Call, setSender);
            il.Emit(OpCodes.Ret);
            return AsProperty(conversation, method);
        }

        // ---------------------------------------------------------------- culling and impostors

        internal static MethodDefinition AvatarOf(TypeDefinition animation, out TypeDefinition avatar)
        {
            var get = Getter(animation, "avatar");
            avatar = get?.ReturnType?.Resolve();
            return get;
        }

        private static MethodDefinition EmitIsAvatarCulled(ModuleDefinition module, TypeDefinition animation)
        {
            var getAvatar = AvatarOf(animation, out var avatar);
            var culled = Getter(avatar, "IsCulled");
            if (getAvatar == null || culled == null) return null;
            var method = new MethodDefinition("get_IsAvatarCulled",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Boolean);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Call, culled);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, getAvatar);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue_S, have);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ret);
            il.Append(have);
            il.Emit(OpCodes.Ret);
            return AsProperty(animation, method);
        }

        /// <summary>
        /// <c>Player.SetVisibleToLocalPlayer(vis)</c>: the flag, then the meshes and their layer.
        /// </summary>
        /// <remarks>
        /// 0.4.7 has no writer left for <c>avatarVisibleToLocalPlayer</c>, so the flag is set here the way the
        /// 0.4.6 method set it: a mod that hides the player and reads the flag back gets what it wrote.
        /// </remarks>
        private static MethodDefinition EmitSetVisibleToLocalPlayer(ModuleDefinition module, TypeDefinition player)
        {
            var flag = Method(player, "set_avatarVisibleToLocalPlayer", 1);
            var meshes = Method(player, "SetThirdPersonMeshesVisibility", 1);
            if (flag == null || meshes == null || flag.IsStatic || meshes.IsStatic) return null;
            var method = new MethodDefinition("SetVisibleToLocalPlayer", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("vis", ParameterAttributes.None, module.TypeSystem.Boolean));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, flag);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(meshes.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, meshes);
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary>
        /// <c>Player.RequestPlayerData(playerCode)</c>: the 0.4.7 request, with the host flag the game passes.
        /// </summary>
        /// <remarks>
        /// InstanceFinder appears in no signature of this module, so the reference is built against the FishNet
        /// assembly the module already names.
        /// </remarks>
        private static MethodDefinition EmitRequestPlayerData(ModuleDefinition module, TypeDefinition player)
        {
            var request = Method(player, "RequestPlayerData_Server", 2);
            var finder = TypeIn(module, "Il2CppFishNet.Runtime", "Il2CppFishNet", "InstanceFinder");
            if (request == null || request.IsStatic || finder == null) return null;
            var isHost = new MethodReference("get_IsHost", module.TypeSystem.Boolean, finder);

            var method = new MethodDefinition("RequestPlayerData", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("playerCode", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, isHost);
            il.Emit(request.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, request);
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary>
        /// <c>DialogueController.GenericDialogue</c>, read: the conversation the controller opens, handed back
        /// under the name the type had.
        /// </summary>
        /// <remarks>
        /// A mod built for 0.4.6 asks for a getter that returns <c>DialogueContainer</c>, and a call matches on
        /// the return type too. The class put back under that name derives from <c>Conversation</c>, so the
        /// answer is rebuilt as that class around the same native object. Without that class there is nothing
        /// to return the answer as, and the getter is not written.
        ///
        /// 0.4.7 keeps one generic conversation for every controller, on the DialogueManager, so a value a mod
        /// writes for one NPC is kept beside that controller by Polyfill's mod (see <see cref="Held"/>). The
        /// getter asks for that value first and answers the shared conversation when there is none.
        /// </remarks>
        private static MethodDefinition EmitGenericDialogue(ModuleDefinition module, TypeDefinition controller)
        {
            var to = Getter(controller, "_genericConversation");
            if (to == null || to.IsStatic) return null;
            var container = Core.ShadowTypes.Shadowing(module, to.ReturnType);
            if (container == null) return null;
            var method = new MethodDefinition("get_GenericDialogue",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, container);
            var slot = Held.GetterSlot(module, controller, Held.GenericDialogueGet);
            var il = method.Body.GetILProcessor();
            var shared = il.Create(OpCodes.Pop);

            il.Emit(OpCodes.Ldsfld, slot);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse_S, shared);       // no slot: the null is popped below
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, Held.GetterInvoke(module));
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brfalse_S, shared);       // nothing kept for this controller
            il.Emit(OpCodes.Castclass, container);
            il.Emit(OpCodes.Ret);
            il.Append(shared);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, to);
            if (!Core.ShadowTypes.EmitRewrap(module, il, container, out _)) return null;
            return AsProperty(controller, method);
        }

        // ---------------------------------------------------------------- trash

        /// <summary>
        /// The trash grabber the local player holds, or whether there is one: the local inventory's equippable,
        /// when anything is equipped and it is a grabber.
        /// </summary>
        private static MethodDefinition EmitEquippedGrabber(ModuleDefinition module, TypeDefinition grabber,
                                                            string name, bool asFlag)
        {
            var inventory = module.GetType("Il2CppScheduleOne.PlayerScripts.PlayerInventory");
            var holder = module.GetType("Il2CppScheduleOne.DevUtilities.PlayerSingleton`1");
            var instance = Method(holder, "get_Instance", 0);
            var anything = Getter(inventory, "isAnythingEquipped");
            var equippable = Getter(inventory, "Equippable");
            var cast = GenericUp(module, grabber, "TryCast", grabber);
            if (instance == null || !instance.IsStatic || anything == null || equippable == null || cast == null)
                return null;

            var ofInventory = new GenericInstanceType(module.ImportReference(holder));
            ofInventory.GenericArguments.Add(module.ImportReference(inventory));

            var method = new MethodDefinition(name,
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                asFlag ? module.TypeSystem.Boolean : grabber);
            method.Body.InitLocals = true;
            var held = new VariableDefinition(inventory);
            var worn = new VariableDefinition(module.ImportReference(equippable.ReturnType));
            method.Body.Variables.Add(held);
            method.Body.Variables.Add(worn);

            var il = method.Body.GetILProcessor();
            var none = il.Create(asFlag ? OpCodes.Ldc_I4_0 : OpCodes.Ldnull);

            il.Emit(OpCodes.Call, Against(module, instance, ofInventory));
            il.Emit(OpCodes.Stloc, held);
            il.Emit(OpCodes.Ldloc, held);
            il.Emit(OpCodes.Brfalse, none);
            il.Emit(OpCodes.Ldloc, held);
            il.Emit(OpCodes.Callvirt, anything);
            il.Emit(OpCodes.Brfalse, none);
            il.Emit(OpCodes.Ldloc, held);
            il.Emit(OpCodes.Callvirt, equippable);
            il.Emit(OpCodes.Stloc, worn);
            il.Emit(OpCodes.Ldloc, worn);
            il.Emit(OpCodes.Brfalse, none);
            il.Emit(OpCodes.Ldloc, worn);
            il.Emit(OpCodes.Callvirt, cast);          // null when the equippable is something else
            if (asFlag)
            {
                il.Emit(OpCodes.Ldnull);
                il.Emit(OpCodes.Cgt_Un);
            }
            il.Emit(OpCodes.Ret);
            il.Append(none);
            il.Emit(OpCodes.Ret);
            return AsProperty(grabber, method);
        }

        private static MethodDefinition EmitSetPhysicsActive(ModuleDefinition module, TypeDefinition trash)
        {
            var body = Getter(trash, "_rigidbody");
            var rigidbody = body?.ReturnType?.Resolve();
            var kinematic = Method(rigidbody, "set_isKinematic", 1);
            var wake = Method(rigidbody, "WakeUp", 0);
            var sleep = Method(rigidbody, "Sleep", 0);
            if (body == null || body.IsStatic || kinematic == null || wake == null || sleep == null) return null;

            var method = new MethodDefinition("SetPhysicsActive", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("active", ParameterAttributes.None, module.TypeSystem.Boolean));
            var il = method.Body.GetILProcessor();
            var rest = il.Create(OpCodes.Ldarg_0);

            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse, rest);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Callvirt, module.ImportReference(kinematic));
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Callvirt, module.ImportReference(wake));
            il.Emit(OpCodes.Ret);
            il.Append(rest);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Callvirt, module.ImportReference(sleep));
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitTrashDraggable(ModuleDefinition module, TypeDefinition trash)
        {
            var to = Getter(trash, "_draggable");
            var draggable = module.GetType("Il2CppScheduleOne.Dragging.Draggable");
            if (to == null || to.IsStatic || draggable == null) return null;

            bool derives = false;
            for (var current = to.ReturnType.Resolve(); current != null && !derives; current = current.BaseType?.Resolve())
                derives = current == draggable;
            if (!derives) return null;

            var method = new MethodDefinition("get_Draggable",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, draggable);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, to);
            il.Emit(OpCodes.Ret);
            return AsProperty(trash, method);
        }

        private static MethodDefinition EmitTrashColliders(ModuleDefinition module, TypeDefinition trash)
        {
            var collider = TypeIn(module, "UnityEngine.PhysicsModule", "UnityEngine", "Collider");
            var array = ReferenceArrayOf("UnityEngine.PhysicsModule", "UnityEngine", "Collider")(module);
            var collect = collider == null ? null : GenericUp(module, trash, "GetComponentsInChildren", collider);
            if (array == null || collect == null) return null;

            var method = new MethodDefinition("get_colliders",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, array);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, collect);
            il.Emit(OpCodes.Castclass, array);        // the interop hands an array of objects back as this type
            il.Emit(OpCodes.Ret);
            return AsProperty(trash, method);
        }

        private static MethodDefinition EmitSetCollidersEnabled(ModuleDefinition module, TypeDefinition trash)
        {
            var body = Getter(trash, "_rigidbody");
            var detect = Method(body?.ReturnType?.Resolve(), "set_detectCollisions", 1);
            if (body == null || body.IsStatic || detect == null) return null;

            var method = new MethodDefinition("SetCollidersEnabled", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("enabled", ParameterAttributes.None, module.TypeSystem.Boolean));
            method.Body.InitLocals = true;
            var held = new VariableDefinition(module.ImportReference(body.ReturnType));
            method.Body.Variables.Add(held);

            var il = method.Body.GetILProcessor();
            var done = il.Create(OpCodes.Ret);

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Stloc, held);
            il.Emit(OpCodes.Ldloc, held);
            il.Emit(OpCodes.Brfalse, done);           // 0.4.6's list did not need the body, so its absence is no error
            il.Emit(OpCodes.Ldloc, held);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, module.ImportReference(detect));
            il.Append(done);
            return method;
        }

        private static MethodDefinition EmitSetContinuousCollisionDetection(ModuleDefinition module, TypeDefinition trash)
        {
            var body = Getter(trash, "_rigidbody");
            var rigidbody = body?.ReturnType?.Resolve();
            var kinematic = Method(rigidbody, "set_isKinematic", 1);
            var mode = Method(rigidbody, "set_collisionDetectionMode", 1);
            var wake = Method(rigidbody, "WakeUp", 0);
            if (body == null || body.IsStatic || kinematic == null || mode == null || wake == null) return null;

            var method = new MethodDefinition("SetContinuousCollisionDetection",
                MethodAttributes.Public | MethodAttributes.HideBySig, module.TypeSystem.Void);
            var il = method.Body.GetILProcessor();

            // Non-kinematic first: a kinematic body refuses the continuous mode.
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Callvirt, module.ImportReference(kinematic));
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Ldc_I4_1);                // CollisionDetectionMode.Continuous
            il.Emit(OpCodes.Callvirt, module.ImportReference(mode));
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, body);
            il.Emit(OpCodes.Callvirt, module.ImportReference(wake));
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitSetTrashDraggable(ModuleDefinition module, TypeDefinition trash)
        {
            var to = Method(trash, "set__draggable", 1);
            var draggable = module.GetType(DraggableType);
            if (to == null || to.IsStatic || draggable == null) return null;

            var own = to.Parameters[0].ParameterType;
            var cast = GenericUp(module, draggable, "TryCast", own);
            if (cast == null) return null;

            var method = new MethodDefinition("set_Draggable",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, draggable));
            method.Body.InitLocals = true;
            var fitting = new VariableDefinition(module.ImportReference(own));
            method.Body.Variables.Add(fitting);

            var il = method.Body.GetILProcessor();
            var done = il.Create(OpCodes.Ret);

            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse, done);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, cast);          // null when the draggable is of another kind
            il.Emit(OpCodes.Stloc, fitting);
            il.Emit(OpCodes.Ldloc, fitting);
            il.Emit(OpCodes.Brfalse, done);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, fitting);
            il.Emit(OpCodes.Call, to);
            il.Append(done);
            return AsProperty(trash, method);
        }

        private static MethodDefinition EmitTrashItemLimit(ModuleDefinition module, TypeDefinition manager)
        {
            var to = Getter(manager, "TrashItemLimit");
            if (to == null || !to.IsStatic) return null;
            var method = new MethodDefinition("get_TRASH_ITEM_LIMIT",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(to.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Call, to);
            il.Emit(OpCodes.Ret);
            return AsProperty(manager, method);
        }

        /// <summary>A getter that answers null: the member exists so callers compile, and they null-check it.</summary>
        /// <remarks>
        /// 0.4.7 holds no mesh arrays; an avatar's renderers live under BodyContainer, which is shown and hidden as a
        /// whole. NetEye null-checks all three and only used them to force renderers on, which activating
        /// BodyContainer - its own first step - already does.
        /// </remarks>
        private static Bridge NullGetter(string declaringType, string name, Func<ModuleDefinition, TypeReference> returns)
            => new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = declaringType, OldName = name, ParameterCount = 0,
                Because = "0.4.7 keeps an avatar's renderers under BodyContainer and has no mesh arrays; the member is put "
                        + "back answering null so callers compile, and callers that null-check it carry on",
                Emit = (module, type) =>
                {
                    var returnType = returns(module);
                    if (returnType == null) return null;
                    var method = new MethodDefinition(name,
                        MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, returnType);
                    var il = method.Body.GetILProcessor();
                    il.Emit(OpCodes.Ldnull);
                    il.Emit(OpCodes.Ret);
                    return AsProperty(type, method);
                },
            };

        // ---------------------------------------------------------------- shared shapes

        internal static MethodDefinition EmitForward(ModuleDefinition module, TypeDefinition type, string oldName, string target)
        {
            var to = Method(type, target, 0);
            if (to == null || to.IsStatic) return null;
            var method = new MethodDefinition(oldName, MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(to.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(to.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, to);
            il.Emit(OpCodes.Ret);
            return method;
        }

        internal static MethodDefinition EmitForward1(ModuleDefinition module, TypeDefinition type, string oldName, string target)
        {
            var to = Method(type, target, 1);
            if (to == null || to.IsStatic) return null;
            var method = new MethodDefinition(oldName, MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.ImportReference(to.ReturnType));
            method.Parameters.Add(new ParameterDefinition(to.Parameters[0].Name, ParameterAttributes.None,
                                                          module.ImportReference(to.Parameters[0].ParameterType)));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(to.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, to);
            il.Emit(OpCodes.Ret);
            return method;
        }

        internal static MethodDefinition EmitGetterRename(ModuleDefinition module, TypeDefinition type, string oldName, string member)
        {
            var to = Getter(type, member);
            if (to == null || to.IsStatic) return null;
            var method = new MethodDefinition(oldName,
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(to.ReturnType));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(to.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, to);   // an override answers for its own type
            il.Emit(OpCodes.Ret);
            return AsProperty(type, method);
        }

        internal static MethodDefinition EmitSetterRename(ModuleDefinition module, TypeDefinition type, string oldName, string member)
        {
            var method = EmitForward1(module, type, oldName, "set_" + member);
            if (method == null) return null;
            method.Attributes |= MethodAttributes.SpecialName;
            return AsProperty(type, method);
        }

        /// <summary>A member put back doing nothing: default of its return type, arguments ignored.</summary>
        internal static Bridge Empty(string declaringType, string name, int parameters, Func<ModuleDefinition, TypeReference> returns,
                                     string because, params Func<ModuleDefinition, TypeReference>[] parameterTypes)
            => new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = declaringType, OldName = name, ParameterCount = parameters,
                Because = because,
                Emit = (module, type) =>
                {
                    var args = new TypeReference[parameterTypes.Length];
                    for (int i = 0; i < args.Length; i++)
                        if ((args[i] = parameterTypes[i](module)) == null) return null;
                    return AsProperty(type, EmitEmpty(module, name, returns(module), args));
                },
            };

        internal static MethodDefinition EmitEmpty(ModuleDefinition module, string name, TypeReference returns,
                                                   params TypeReference[] parameters)
        {
            if (returns == null) return null;
            var attributes = MethodAttributes.Public | MethodAttributes.HideBySig;
            if (name.StartsWith("get_") || name.StartsWith("set_")) attributes |= MethodAttributes.SpecialName;
            var method = new MethodDefinition(name, attributes, module.ImportReference(returns));
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i] == null) return null;
                method.Parameters.Add(new ParameterDefinition("arg" + i, ParameterAttributes.None,
                                                              module.ImportReference(parameters[i])));
            }
            var il = method.Body.GetILProcessor();
            var r = returns.MetadataType;
            if (r == MetadataType.Boolean || r == MetadataType.Int32) il.Emit(OpCodes.Ldc_I4_0);
            else if (r == MetadataType.Single) il.Emit(OpCodes.Ldc_R4, 0f);
            else if (r != MetadataType.Void && !returns.IsValueType) il.Emit(OpCodes.Ldnull);
            else if (r != MetadataType.Void) return null;   // no struct defaults here
            il.Emit(OpCodes.Ret);
            return method;
        }

        /// <summary><c>Clothing.EClothingApplicationType</c>, as 0.4.6 had it, made once per module.</summary>
        private static TypeDefinition ApplicationTypeEnum(ModuleDefinition module)
        {
            var existing = module.GetType(ApplicationType);
            if (existing != null) return existing;
            var type = new TypeDefinition("Il2CppScheduleOne.Clothing", "EClothingApplicationType",
                TypeAttributes.Public | TypeAttributes.Sealed,
                new TypeReference("System", "Enum", module, module.TypeSystem.CoreLibrary));
            type.Fields.Add(new FieldDefinition("value__",
                FieldAttributes.Public | FieldAttributes.SpecialName | FieldAttributes.RTSpecialName, module.TypeSystem.Int32));
            string[] names = { "BodyLayer", "FaceLayer", "Accessory" };
            for (int value = 0; value < names.Length; value++)
                type.Fields.Add(new FieldDefinition(names[value],
                    FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault,
                    type) { Constant = value });
            module.Types.Add(type);
            return type;
        }

        /// <summary>
        /// Gives a bridged accessor its PropertyDefinition, so reflection by property name
        /// (<c>AccessTools.Property</c>) finds it as it found the 0.4.6 member. Null passes through.
        /// </summary>
        internal static MethodDefinition AsProperty(TypeDefinition type, MethodDefinition accessor)
        {
            if (accessor == null) return null;
            bool get = accessor.Name.StartsWith("get_", StringComparison.Ordinal);
            if (!get && !accessor.Name.StartsWith("set_", StringComparison.Ordinal)) return accessor;
            string name = accessor.Name.Substring(4);
            foreach (var existing in type.Properties)
                if (existing.Name == name)
                {
                    if (get) existing.GetMethod ??= accessor;
                    else existing.SetMethod ??= accessor;
                    return accessor;
                }
            var property = new PropertyDefinition(name, PropertyAttributes.None,
                                                  get ? accessor.ReturnType : accessor.Parameters[0].ParameterType);
            if (get) property.GetMethod = accessor;
            else property.SetMethod = accessor;
            type.Properties.Add(property);
            return accessor;
        }

        internal static TypeReference TypeIn(ModuleDefinition module, string assembly, string ns, string name)
        {
            foreach (var reference in module.AssemblyReferences)
                if (reference.Name == assembly) return new TypeReference(ns, name, module, reference);
            return null;
        }

        private static Func<ModuleDefinition, TypeReference> ReferenceArrayOf(string assembly, string ns, string name)
            => module =>
            {
                var element = TypeIn(module, assembly, ns, name);
                var array = ReferenceArray(module);
                if (element == null || array == null) return null;
                var instance = new GenericInstanceType(array);
                instance.GenericArguments.Add(element);
                return instance;
            };

        /// <summary>The interop's reference-array type, read off a member that already returns one.</summary>
        /// <remarks>
        /// Not named by its assembly: that name in Polyfill.Boot.dll fails the release guard, because the plugin
        /// loads before that assembly exists. Every interop module that hands back an array of objects returns
        /// this type, so the first such member carries a reference to it that is already resolved in this module.
        /// </remarks>
        internal static TypeReference ReferenceArray(ModuleDefinition module)
        {
            foreach (var type in module.GetTypes())
                foreach (var method in type.Methods)
                    if (method.ReturnType is GenericInstanceType returned
                        && returned.ElementType.Name == "Il2CppReferenceArray`1")
                        return returned.ElementType;
            return null;
        }
    }
}

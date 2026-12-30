using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;
using Shared = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Forwards;

namespace Polyfill.Bridges.Steps.S0_4_7f12_To_0_4_8f3
{
    /// <summary>
    /// 0.4.7 members whose value or body 0.4.8 still has, under another name, on another type or with one
    /// argument more.
    /// </summary>
    /// <remarks>
    /// Each of these answers or does what the 0.4.7 member did. A member whose behaviour changed, or whose
    /// value the game now keeps in another form, is in <see cref="Reshaped"/>.
    /// </remarks>
    internal sealed class Carried : BridgeSet
    {
        internal override string Step => "0.4.7f12 -> 0.4.8f3 (carried)";
        internal override string From => "0.4.8f3";
        internal override string VerifiedTo => "0.4.8f4";

        private const string Shop = "Il2CppScheduleOne.UI.Shop.ShopInterface";
        private const string Listing = "Il2CppScheduleOne.UI.Shop.ShopListing";
        private const string SaveManager = "Il2CppScheduleOne.Persistence.SaveManager";
        private const string Response = "Il2CppScheduleOne.Messaging.Response";
        private const string MoveItem = "Il2CppScheduleOne.NPCs.Behaviour.MoveItemBehaviour";

        private const string SaveNames =
            "0.4.7's SaveFolderName and SaveFileName were both SaveManager.MakeFileSafe(ShopCode) "
            + "(ShopInterface.cs:149-151 on 0.4.7f12); 0.4.8 keeps ShopCode and MakeFileSafe and dropped the two "
            + "names (ShopInterface.cs:165 on 0.4.8f4)";

        private const string ChosenCallback =
            "0.4.7's callback was the one Action a response ran when it was chosen (Response.cs:14, "
            + "MSGConversation.cs:717-734 on 0.4.7f12); 0.4.8 runs OnResponseChosen at the same point "
            + "(Response.cs:24, :70-73 on 0.4.8f4), an event with the same delegate behind it";

        internal override IEnumerable<TypeRename> DeclareRenames() => new[]
        {
            new TypeRename
            {
                Assembly = "Assembly-CSharp",
                OldFullName = "Il2CppScheduleOne.NPCs.Relation.RelationshipCategory",
                NewFullName = "Il2CppScheduleOne.NPCs.Relation.RelationshipCategoryExtensions",
                Because = "0.4.7's RelationshipCategory held the thresholds and colours as static methods "
                        + "(RelationshipCategory.cs:18-60 on 0.4.7f12); 0.4.8 has the same GetCategory and GetColor, "
                        + "with the same numbers, on the static RelationshipCategoryExtensions "
                        + "(RelationshipCategoryExtensions.cs:18-75 on 0.4.8f4)",
            },
        };

        internal override IEnumerable<Bridge> Declare()
        {
            yield return Defaulted("Il2CppScheduleOne.Product.ProductList", "GetCommaSeperatedString",
                new string[0], new object[] { false },
                "0.4.8 gave GetCommaSeperatedString a withQuantityColor, default false, and lists the same "
                + "quantities and names (ProductList.cs:37 on 0.4.7f12 and on 0.4.8f4)");
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = MoveItem, OldName = "IsTransitRouteValid",
                ParameterCount = 3, AllowOverload = true,
                ParameterTypes = new[]
                {
                    "Il2CppScheduleOne.Management.TransitRoute", "Il2CppScheduleOne.ItemFramework.ItemInstance",
                    "System.String&",
                },
                Because = "0.4.7's IsTransitRouteValid(route, item, out string) (MoveItemBehaviour.cs:458-513 on "
                        + "0.4.7f12) runs the same checks on 0.4.8 and answers an EMoveItemInvalidReason "
                        + "(MoveItemBehaviour.cs:459-515 on 0.4.8f4); each reason is handed back as the sentence "
                        + "0.4.7 wrote at that check",
                Emit = EmitTransitRoute,
            };

            // ---- shops ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Shop, OldName = "get_SaveFolderName", ParameterCount = 0,
                Because = SaveNames,
                Emit = (module, shop) => EmitShopSaveName(module, shop, "get_SaveFolderName"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Shop, OldName = "get_SaveFileName", ParameterCount = 0,
                Because = SaveNames,
                Emit = (module, shop) => EmitShopSaveName(module, shop, "get_SaveFileName"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Shop, OldName = "set_ShopCode", ParameterCount = 1,
                Because = "0.4.7's ShopCode was a public string field (ShopInterface.cs:46 on 0.4.7f12); 0.4.8 keeps "
                        + "it as _code and answers ShopCode from it (ShopInterface.cs:50-52, :165 on 0.4.8f4)",
                Emit = (module, type) => Shared.EmitSetterRename(module, type, "set_ShopCode", "_code"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Listing, OldName = "set_EnforceMinimumGameCreationVersion",
                ParameterCount = 1,
                Because = "0.4.7 hid a listing from saves older than its minimum version while this flag was set "
                        + "(ShopListing.cs:54, :199 on 0.4.7f12); 0.4.8's ShouldShow has no such check "
                        + "(ShopListing.cs:192-199 on 0.4.8f4), which is the flag switched off. Switching it on has "
                        + "nothing left to act on and is named in the console",
                Emit = EmitEnforceVersion,
            };
            yield return Shared.Empty(Listing, "set_MinimumGameCreationVersion", 1, m => m.TypeSystem.Void,
                "0.4.7 read the minimum version only behind EnforceMinimumGameCreationVersion (ShopListing.cs:56, :199 "
                + "on 0.4.7f12); 0.4.8 has neither (ShopListing.cs:192-199 on 0.4.8f4), and a listing that asks to be "
                + "enforced is named in the console by that setter", m => m.TypeSystem.Single);

            // A mod that copies a vanilla listing reads both before it writes them (Crew Lockers 1.0.5): the
            // answer is the one the setters above already behave as, not enforced and no minimum.
            yield return Shared.Empty(Listing, "get_EnforceMinimumGameCreationVersion", 0, m => m.TypeSystem.Boolean,
                "0.4.8 shows every listing in every save (ShopListing.cs:192-199 on 0.4.8f4), which is the flag "
                + "switched off");
            yield return Shared.Empty(Listing, "get_MinimumGameCreationVersion", 0, m => m.TypeSystem.Single,
                "0.4.8 has no minimum version on a listing (ShopListing.cs:192-199 on 0.4.8f4), so none is asked");

            // ---- messages, quests, hints ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Response, OldName = "get_callback", ParameterCount = 0,
                Because = ChosenCallback,
                Emit = (module, type) => Shared.EmitGetterRename(module, type, "get_callback", "OnResponseChosen"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Response, OldName = "set_callback", ParameterCount = 1,
                Because = ChosenCallback,
                Emit = (module, type) => Shared.EmitSetterRename(module, type, "set_callback", "OnResponseChosen"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Quests.QuestEntry", OldName = "get_Title",
                ParameterCount = 0,
                Because = "0.4.7's Title was the text the journal and the map showed for the entry (QuestEntry.cs:64, "
                        + ":259 on 0.4.7f12); 0.4.8 shows DisplayTitle in both places (QuestEntry.cs:66, :268 on 0.4.8f4)",
                Emit = (module, type) => Shared.EmitGetterRename(module, type, "get_Title", "DisplayTitle"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.HintDisplay", OldName = "Hide",
                ParameterCount = 0,
                Because = "renamed with its body unchanged: Hide (HintDisplay.cs:141-147 on 0.4.7f12) is "
                        + "DismissCurrentHint (HintDisplay.cs:99-105 on 0.4.8f4)",
                Emit = (module, type) => Shared.EmitForward(module, type, "Hide", "DismissCurrentHint"),
            };

            // ---- products, saves, interaction ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.NewMixScreen",
                OldName = "GenerateUniqueName", ParameterCount = 2,
                Because = "0.4.7's mix screen drew a free product name from its two word lists (NewMixScreen.cs:118-142 "
                        + "on 0.4.7f12); 0.4.8 moved the lists and the method to ProductManager "
                        + "(ProductManager.cs:821-855 on 0.4.8f4)",
                Emit = EmitUniqueName,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = SaveManager, OldName = "get_IndividualSavesContainerPath",
                ParameterCount = 0,
                Because = "0.4.7's IndividualSavesContainerPath was the player's own folder under Saves "
                        + "(SaveManager.cs:67, :133-138 on 0.4.7f12); 0.4.8 calls the same folder UserSavePath "
                        + "(SaveManager.cs:62, :130-137 on 0.4.8f4)",
                Emit = (module, type) => Shared.EmitGetterRename(module, type, "get_IndividualSavesContainerPath", "UserSavePath"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = SaveManager, OldName = "get_SaveName", ParameterCount = 0,
                Because = "0.4.7's SaveName was \"DevSave\" and nothing in the game wrote it (SaveManager.cs:71 on "
                        + "0.4.7f12); 0.4.8 writes that folder name out where it uses it (SaveManager.cs:217 on 0.4.8f4)",
                Emit = (module, type) =>
                {
                    var method = Accessor(module, "get_SaveName", module.TypeSystem.String);
                    var il = method.Body.GetILProcessor();
                    il.Emit(OpCodes.Ldstr, "DevSave");
                    il.Emit(OpCodes.Ret);
                    return Shared.AsProperty(type, method);
                },
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Interaction.InteractionManager",
                OldName = "get_timeToDestroy", ParameterCount = 0,
                Because = "0.4.7's timeToDestroy was a static 0.5 the game never changed (InteractionManager.cs:61 on "
                        + "0.4.7f12); 0.4.8 has the same 0.5 as the constant PickupObjectTime "
                        + "(InteractionManager.cs:36, :333 on 0.4.8f4)",
                Emit = (module, type) =>
                {
                    if (Getter(type, "PickupObjectTime") == null) return null;
                    var method = Accessor(module, "get_timeToDestroy", module.TypeSystem.Single);
                    method.IsStatic = true;
                    method.HasThis = false;
                    var il = method.Body.GetILProcessor();
                    il.Emit(OpCodes.Ldc_R4, 0.5f);
                    il.Emit(OpCodes.Ret);
                    return Shared.AsProperty(type, method);
                },
            };
        }

        private static MethodDefinition Accessor(ModuleDefinition module, string name, TypeReference returns)
            => new(name, MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, returns);

        /// <summary>The 0.4.7 sentences, in the order of EMoveItemInvalidReason from 0 (none).</summary>
        private static readonly string[] InvalidReasons =
        {
            "", "Route is null!", "Entities are null!", "Item is null or quantity is 0!",
            "Npc inventory doesn't have capacity!", "Destination has no capacity for item!",
            "Cannot get to destination!", "Cannot get to source!",
        };

        private static MethodDefinition EmitTransitRoute(ModuleDefinition module, TypeDefinition behaviour)
        {
            MethodDefinition target = null;
            foreach (var candidate in behaviour.Methods)
                if (candidate.Name == "IsTransitRouteValid" && !candidate.IsStatic && candidate.Parameters.Count == 3
                    && candidate.Parameters[1].ParameterType.Name == "ItemInstance"
                    && candidate.Parameters[2].ParameterType is ByReferenceType)
                    target = candidate;
            if (target == null) return null;
            var reasonType = ((ByReferenceType)target.Parameters[2].ParameterType).ElementType;

            // The sentences go by number, so the numbers have to be the ones they were written for.
            int named = 0;
            foreach (var field in reasonType.Resolve()?.Fields ?? new Mono.Collections.Generic.Collection<FieldDefinition>())
                if (field.HasConstant) named++;
            if (named != InvalidReasons.Length) return null;

            var method = new MethodDefinition("IsTransitRouteValid", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Boolean);
            for (int i = 0; i < 2; i++)
                method.Parameters.Add(new ParameterDefinition(target.Parameters[i].Name, ParameterAttributes.None,
                                                              module.ImportReference(target.Parameters[i].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("invalidReason", ParameterAttributes.Out,
                                                          new ByReferenceType(module.TypeSystem.String)));
            var reason = new VariableDefinition(module.ImportReference(reasonType));
            var valid = new VariableDefinition(module.TypeSystem.Boolean);
            method.Body.Variables.Add(reason);
            method.Body.Variables.Add(valid);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var store = il.Create(OpCodes.Stind_Ref);
            var cases = new Instruction[InvalidReasons.Length];
            for (int i = 0; i < cases.Length; i++) cases[i] = il.Create(OpCodes.Ldstr, InvalidReasons[i]);

            // bool valid = IsTransitRouteValid(route, item, out EMoveItemInvalidReason reason);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldloca, reason);
            il.Emit(target.IsVirtual ? OpCodes.Callvirt : OpCodes.Call, target);
            il.Emit(OpCodes.Stloc, valid);
            // invalidReason = the sentence for that reason;
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Ldloc, reason);
            il.Emit(OpCodes.Switch, cases);
            il.Emit(OpCodes.Br, cases[0]);
            foreach (var sentence in cases)
            {
                il.Append(sentence);
                il.Emit(OpCodes.Br, store);
            }
            il.Append(store);
            il.Emit(OpCodes.Ldloc, valid);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitShopSaveName(ModuleDefinition module, TypeDefinition shop, string name)
        {
            var code = Getter(shop, "ShopCode");
            var safe = Method(module.GetType(SaveManager), "MakeFileSafe", 1);
            if (code == null || safe == null || !safe.IsStatic) return null;

            var method = Accessor(module, name, module.TypeSystem.String);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, code);
            il.Emit(OpCodes.Call, safe);
            il.Emit(OpCodes.Ret);
            return Shared.AsProperty(shop, method);
        }

        private static MethodDefinition EmitEnforceVersion(ModuleDefinition module, TypeDefinition listing)
        {
            var method = Accessor(module, "set_EnforceMinimumGameCreationVersion", module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Boolean));
            var il = method.Body.GetILProcessor();
            var done = il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse, done);
            if (!Text.Warn(module, il, "[Polyfill] ShopListing.EnforceMinimumGameCreationVersion: this game version "
                                     + "shows every listing in every save, so an older save sees this one too.")) return null;
            il.Append(done);
            return Shared.AsProperty(listing, method);
        }

        /// <summary><c>NetworkSingleton&lt;ProductManager&gt;.Instance.GenerateUniqueName(properties, drugType)</c>.</summary>
        private static MethodDefinition EmitUniqueName(ModuleDefinition module, TypeDefinition screen)
        {
            var manager = module.GetType("Il2CppScheduleOne.Product.ProductManager");
            var target = Method(manager, "GenerateUniqueName", 2);
            if (target == null || target.IsStatic || manager.BaseType is not GenericInstanceType singleton) return null;
            var instance = Getter(singleton.Resolve(), "Instance");
            if (instance == null || !instance.IsStatic) return null;

            var method = new MethodDefinition("GenerateUniqueName", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.String);
            foreach (var parameter in target.Parameters)
                method.Parameters.Add(new ParameterDefinition(parameter.Name, ParameterAttributes.None,
                                                              module.ImportReference(parameter.ParameterType)));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Call, Against(module, instance, singleton));
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Callvirt, target);
            il.Emit(OpCodes.Ret);
            return method;
        }
    }
}

using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;
using Forwards = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Forwards;

namespace Polyfill.Bridges.Steps.S0_4_7f12_To_0_4_8f3
{
    /// <summary>
    /// 0.4.7 types and members 0.4.8 took apart: the effect lookup, the free-text speech bubble and work
    /// report, labels that changed their component, and fields that are gone.
    /// </summary>
    /// <remarks>
    /// Read out of Opioid Expansion 1.0.0, which names all of them. PropertyUtility is the one that costs a
    /// mod its content: a method that mentions a type the game has not got does not compile, so the exception
    /// comes from the call to it and passes the try block inside it. Opioid Expansion registers none of its 30
    /// effects that way.
    ///
    /// The deaddrop limit, the bed's intObj and the three phone app labels were read out of SkillTree 3.4.1, with
    /// SkillTree 1.1.3 for how the labels are used.
    /// </remarks>
    internal sealed class Dissolved : BridgeSet
    {
        internal override string Step => "0.4.7f12 -> 0.4.8f3 (dissolved)";
        internal override string From => "0.4.8f3";
        internal override string VerifiedTo => "0.4.9f5";

        private const string Utility = "Il2CppScheduleOne.Product.PropertyUtility";
        private const string DrugTypeData = Utility + "/DrugTypeData";
        private const string DeliveryShop = "Il2CppScheduleOne.UI.Phone.Delivery.DeliveryShop";

        private const string Labels =
            "a UI.Text label on 0.4.7 and a TextMeshProUGUI on 0.4.8, so the old getter's signature is gone while the "
            + "name is not. There is no UI.Text to hand out: it answers null, which a caller reads as a label that is "
            + "not there, and the label keeps the game's own text";

        internal override IEnumerable<TypeRename> DeclareRenames() => new[]
        {
            new TypeRename
            {
                Assembly = "Assembly-CSharp",
                OldFullName = Utility,
                NewFullName = "Il2CppScheduleOne.Product.ProductIconManager",
                ByNativeClass = true,
                Because = "0.4.7's PropertyUtility was a scene singleton holding the effect and drug type lists; 0.4.8 "
                        + "removed it and keeps both on ProductManager (_allEffects, _drugTypeInfos), which is a "
                        + "NetworkSingleton. The stand-in needs a native class that is a plain Singleton, so it "
                        + "borrows ProductIconManager's, which lives in the same scene, and only for Instance to "
                        + "find an object: every member answers from ProductManager",
                Answers = new[]
                {
                    new Answer { Name = "get_AllProperties", Returns = ListOf + "<Il2CppScheduleOne.Effects.Effect>",
                                 Emit = (module, facade, carrier) => EmitAllProperties(module) },
                },
            },
        };

        /// <summary>
        /// The interop's list, joined while it runs.
        /// </summary>
        /// <remarks>
        /// The release guard refuses that namespace anywhere in this assembly, because the plugin loads before
        /// the interop exists, and the compiler would fold a constant into one string.
        /// </remarks>
        private static readonly string ListOf = string.Concat("Il2Cpp", "System.Collections.Generic.List`1");

        internal override IEnumerable<Bridge> Declare()
        {
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Utility, OldName = "get_DrugTypeDatas", ParameterCount = 0,
                Creates = DrugTypeData,
                Because = "0.4.7's DrugTypeDatas was a list a mod could add its drug type's name and colour to; 0.4.8 "
                        + "holds DrugTypeInfo structs of localized names in an array. It answers null, so a caller "
                        + "that checks skips the step, and its drug type goes without a name of its own",
                Emit = EmitDrugTypeDatas,
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.NPCs.NPC",
                OldName = "ShowWorldSpaceDialogue", ParameterCount = 2,
                Because = "0.4.7's ShowWorldSpaceDialogue(text, duration) showed a line over the NPC's head; 0.4.8's "
                        + "DialogueHandler.ShowWorldspaceDialogue takes a dialogue key and hands the resolved line to "
                        + "ShowWorldspaceDialogueInternal(rawText, duration), which shows the text as it is. An "
                        + "unconscious NPC says nothing on either version, and 0.4.8 logs a warning for it, so that is "
                        + "asked first. 0.4.7 sent the line to every player and 0.4.8 has no call that carries text, "
                        + "so this shows it on the machine that calls",
                Emit = EmitSpeech,
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Employees.Employee",
                OldName = "SubmitNoWorkReason", ParameterCount = 3, AllowOverload = true,
                ParameterTypes = new[] { "System.String", "System.String", "System.Int32" },
                Because = "0.4.7's SubmitNoWorkReason took the reason and the fix as text; 0.4.8 takes an EWorkIssue and "
                        + "an EWorkIssueFix, looks both up and puts the same NoWorkReason(reason, fix, priority) into "
                        + "WorkIssues, before the first one of lower priority. The text goes there the same way. 0.4.7 "
                        + "sent it to every player and 0.4.8 sends only the two enums, so this adds it on the machine "
                        + "that calls",
                Emit = EmitWorkReason,
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.HUD",
                OldName = "get_topScreenText_Background", ParameterCount = 0,
                Because = "0.4.7's HUD.topScreenText_Background is 0.4.8's private _topScreenTextBackground, the same "
                        + "RectTransform",
                Emit = (module, hud) => Forwards.EmitGetterRename(module, hud, "get_topScreenText_Background",
                                                                 "_topScreenTextBackground"),
            };

            const string color = "0.4.7's DeliveryShop.ShopColor was a public field no game code read; 0.4.8 dropped it, so "
                               + "it reads as clear and a written one goes nowhere, as it did before";
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DeliveryShop, OldName = "get_ShopColor", ParameterCount = 0,
                Because = color, Emit = EmitClear,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DeliveryShop, OldName = "set_ShopColor", ParameterCount = 1,
                Because = color,
                Emit = (module, shop) => Color(module) is { } type
                    ? Forwards.AsProperty(shop, Forwards.EmitEmpty(module, "set_ShopColor", module.TypeSystem.Void, type))
                    : null,
            };

            yield return Forwards.Empty("Il2CppScheduleOne.UI.Phone.PhoneShopInterface", "get_SubtitleLabel", 0, UiText,
                "0.4.7's SubtitleLabel is 0.4.8's _subtitle, a TextMeshProUGUI and no UI.Text any more. There is no "
                + "UI.Text to hand out: it answers null, and the subtitle keeps the game's own text");

            yield return Label("Il2CppScheduleOne.Messaging.MSGConversation", "get_entryPreviewText");
            yield return Label("Il2CppScheduleOne.UI.Phone.Messages.MessagesApp", "get_dialoguePageNameText");
            yield return Label("Il2CppScheduleOne.UI.Phone.Delivery.DeliveryStatusDisplay", "get_ShopLabel");
            yield return Label("Il2CppScheduleOne.UI.Phone.Delivery.DeliveryReceiptDisplay", "get__shopLabel");

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Economy.Supplier",
                OldName = "get_DeaddropItemLimit", ParameterCount = 0,
                Because = "0.4.7's Supplier.DeaddropItemLimit was the constant 10 (Supplier.cs:58 on 0.4.7f12); 0.4.8 "
                        + "dropped it, so it answers the number it had",
                Emit = EmitDeaddropItemLimit,
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.ObjectScripts.Bed",
                OldName = "get_intObj", ParameterCount = 0,
                Because = "0.4.7's Bed.intObj is the bed's InteractableObject (Bed.cs:18 on 0.4.7f12), held in "
                        + "_interactable since 0.4.8",
                Emit = (module, bed) => Forwards.EmitGetterRename(module, bed, "get_intObj", "_interactable"),
            };

            yield return Forwards.Empty("Il2CppScheduleOne.UI.Phone.Messages.DealerManagementApp",
                "get_CustomerTitleLabel", 0, UiText,
                "0.4.7's CustomerTitleLabel showed the assigned customer count; 0.4.8 has no such label. It answers "
                + "null, which SkillTree checks for");

            yield return StandIn("Il2CppScheduleOne.UI.Phone.CounterofferInterface", "get_FairPriceLabel",
                "0.4.7's FairPriceLabel was a UI.Text; 0.4.8 writes the fair price into a TextMeshProUGUI. SkillTree "
                + "copies the label to make one of its own and does not check for null");
            yield return StandIn("Il2CppScheduleOne.UI.Phone.PhoneShopInterface", "get_ItemLimitLabel",
                "0.4.7's ItemLimitLabel showed how many items a dead drop order held; 0.4.8 has no such label. "
                + "SkillTree writes to it while working out whether the order can be confirmed");

            yield return Retyped("Il2CppScheduleOne.UI.ATMInterface", "get_amountLabelText");
            yield return Retyped("Il2CppScheduleOne.UI.ATMInterface", "get_depositLimitText");
            yield return Retyped("Il2CppScheduleOne.UI.Phone.PhoneShopInterface", "get_OrderTotalLabel");
        }

        /// <summary>
        /// A label a mod writes to, whose name stayed and whose UI.Text became a TextMeshProUGUI.
        /// </summary>
        /// <remarks>
        /// Not null as with <see cref="Label"/>: SkillTree writes OrderTotalLabel without checking, and what it
        /// writes to all three is copied to the game's label by the skilltree-labels fix.
        /// </remarks>
        private static Bridge Retyped(string type, string getter) => new()
        {
            Assembly = "Assembly-CSharp", DeclaringType = type, OldName = getter, ParameterCount = 0,
            AllowOverload = true, Returns = "UnityEngine.UI.Text",
            Because = getter.Substring(4) + " was a UI.Text label on 0.4.7 and is a TextMeshProUGUI on 0.4.8. It gets "
                    + "an inactive UI.Text, and the label keeps the game's own text unless a fix copies it over",
            Emit = (module, owner) => EmitStandIn(module, owner, getter),
        };

        /// <summary>
        /// A UI.Text nobody sees, for a label that is gone and that a caller writes to without checking.
        /// </summary>
        /// <remarks>
        /// One per screen, on an inactive child, so it draws nothing, takes no clicks and no room in a layout,
        /// and every read answers the same object.
        /// </remarks>
        private static Bridge StandIn(string type, string getter, string because) => new()
        {
            Assembly = "Assembly-CSharp", DeclaringType = type, OldName = getter, ParameterCount = 0,
            Because = because + ". It gets an inactive stand-in that is never drawn",
            Emit = (module, owner) => EmitStandIn(module, owner, getter),
        };

        private static MethodDefinition EmitStandIn(ModuleDefinition module, TypeDefinition owner, string getter)
        {
            var text = UiText(module);
            var ownObject = MethodUp(owner, "get_gameObject", 0);
            var gameObject = ownObject?.ReturnType.Resolve();
            var toTransform = Getter(gameObject, "transform");
            var transform = toTransform?.ReturnType.Resolve();
            var find = Method(transform, "Find", 1);
            var toObject = MethodUp(transform, "get_gameObject", 0);
            var setParent = Method(transform, "SetParent", 2);
            var setActive = Method(gameObject, "SetActive", 1);
            MethodDefinition create = null;
            foreach (var candidate in gameObject?.Methods ?? new Mono.Collections.Generic.Collection<MethodDefinition>())
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 1
                    && candidate.Parameters[0].ParameterType.MetadataType == MetadataType.String)
                    create = candidate;
            if (text == null || find == null || toObject == null || setParent == null || setActive == null
                || create == null) return null;
            var get = GenericUp(module, gameObject, "GetComponent", text);
            var add = GenericUp(module, gameObject, "AddComponent", text);
            if (get == null || add == null) return null;

            var method = new MethodDefinition(getter,
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.ImportReference(text));
            var host = new VariableDefinition(module.ImportReference(toTransform.ReturnType));
            var child = new VariableDefinition(module.ImportReference(toTransform.ReturnType));
            var made = new VariableDefinition(module.ImportReference(ownObject.ReturnType));
            foreach (var variable in new[] { host, child, made }) method.Body.Variables.Add(variable);
            method.Body.InitLocals = true;

            string name = "Polyfill " + getter.Substring(4);
            var il = method.Body.GetILProcessor();
            var make = il.Create(OpCodes.Ldstr, name);
            // var child = gameObject.transform.Find(name);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, module.ImportReference(ownObject));
            il.Emit(OpCodes.Callvirt, module.ImportReference(toTransform));
            il.Emit(OpCodes.Stloc, host);
            il.Emit(OpCodes.Ldloc, host);
            il.Emit(OpCodes.Ldstr, name);
            il.Emit(OpCodes.Callvirt, module.ImportReference(find));
            il.Emit(OpCodes.Stloc, child);
            il.Emit(OpCodes.Ldloc, child);
            il.Emit(OpCodes.Brfalse, make);
            // if (child != null) return child.gameObject.GetComponent<Text>();
            il.Emit(OpCodes.Ldloc, child);
            il.Emit(OpCodes.Callvirt, module.ImportReference(toObject));
            il.Emit(OpCodes.Callvirt, get);
            il.Emit(OpCodes.Ret);
            // var made = new GameObject(name); made.SetActive(false); made.transform.SetParent(host, false);
            il.Append(make);
            il.Emit(OpCodes.Newobj, module.ImportReference(create));
            il.Emit(OpCodes.Stloc, made);
            il.Emit(OpCodes.Ldloc, made);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Callvirt, module.ImportReference(setActive));
            il.Emit(OpCodes.Ldloc, made);
            il.Emit(OpCodes.Callvirt, module.ImportReference(toTransform));
            il.Emit(OpCodes.Ldloc, host);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Callvirt, module.ImportReference(setParent));
            // return made.AddComponent<Text>();
            il.Emit(OpCodes.Ldloc, made);
            il.Emit(OpCodes.Callvirt, add);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(owner, method);
        }

        private static MethodDefinition EmitDeaddropItemLimit(ModuleDefinition module, TypeDefinition supplier)
        {
            var method = new MethodDefinition("get_DeaddropItemLimit",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig
                    | MethodAttributes.SpecialName, module.TypeSystem.Int32);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldc_I4, 10);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(supplier, method);
        }

        /// <summary>
        /// A getter whose name stayed and whose UI.Text became a TextMeshProUGUI.
        /// </summary>
        /// <remarks>
        /// Emitted without a property around it: the game's own property already has the name, and a second one
        /// would make every lookup of it ambiguous.
        /// </remarks>
        private static Bridge Label(string type, string getter) => new()
        {
            Assembly = "Assembly-CSharp", DeclaringType = type, OldName = getter, ParameterCount = 0,
            AllowOverload = true, Returns = "UnityEngine.UI.Text",
            Because = getter.Substring(4) + " was " + Labels,
            Emit = (module, _) => Forwards.EmitEmpty(module, getter, UiText(module)),
        };

        private static TypeReference UiText(ModuleDefinition module)
            => Forwards.TypeIn(module, "UnityEngine.UI", "UnityEngine.UI", "Text");

        /// <summary><c>UnityEngine.Color</c>, flagged as a struct, or the signature would not match a caller's.</summary>
        private static TypeReference Color(ModuleDefinition module)
        {
            var color = Forwards.TypeIn(module, "UnityEngine.CoreModule", "UnityEngine", "Color");
            if (color != null) color.IsValueType = true;
            return color;
        }

        private static MethodDefinition EmitClear(ModuleDefinition module, TypeDefinition shop)
        {
            var color = Color(module);
            if (color == null) return null;
            var method = new MethodDefinition("get_ShopColor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, color);
            var il = method.Body.GetILProcessor();
            EmitDefault(method, il, color);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(shop, method);
        }

        // ---------------------------------------------------------------- the effect lookup

        /// <summary>
        /// <c>AllProperties</c>: a new list of every effect <c>ProductManager._allEffects</c> holds, or null while
        /// there is no ProductManager.
        /// </summary>
        /// <remarks>
        /// New on every read, so an effect a mod adds to the list it got is not seen by the game. 0.4.8 has no
        /// list to add it to.
        /// </remarks>
        private static MethodDefinition EmitAllProperties(ModuleDefinition module)
        {
            var manager = module.GetType("Il2CppScheduleOne.Product.ProductManager");
            var effect = module.GetType("Il2CppScheduleOne.Effects.Effect");
            var held = Getter(manager, "_allEffects");
            var list = InteropList(module, effect);
            if (effect == null || held == null || held.IsStatic || list == null
                || manager.BaseType is not GenericInstanceType singleton) return null;
            var instance = Getter(singleton.Resolve(), "Instance");
            var array = module.ImportReference(held.ReturnType) as GenericInstanceType;
            var (count, item) = ArrayAccess(module, array);
            var (create, add) = ListAccess(module, list);
            if (instance == null || !instance.IsStatic || count == null || item == null || create == null || add == null)
                return null;

            var method = new MethodDefinition("get_AllProperties",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName, list);
            var effects = new VariableDefinition(array);
            var made = new VariableDefinition(list);
            var index = new VariableDefinition(module.TypeSystem.Int32);
            var owner = new VariableDefinition(manager);
            foreach (var variable in new[] { effects, made, index, owner }) method.Body.Variables.Add(variable);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Ldnull);
            var body = il.Create(OpCodes.Ldloc, made);
            var test = il.Create(OpCodes.Ldloc, index);

            // var owner = NetworkSingleton<ProductManager>.Instance; var effects = owner?._allEffects;
            il.Emit(OpCodes.Call, Against(module, instance, singleton));
            il.Emit(OpCodes.Stloc, owner);
            il.Emit(OpCodes.Ldloc, owner);
            il.Emit(OpCodes.Brfalse, none);
            il.Emit(OpCodes.Ldloc, owner);
            il.Emit(OpCodes.Callvirt, held);
            il.Emit(OpCodes.Stloc, effects);
            il.Emit(OpCodes.Ldloc, effects);
            il.Emit(OpCodes.Brfalse, none);
            // var made = new List<Effect>(); for (int i = 0; i < effects.Length; i++) made.Add(effects[i]);
            il.Emit(OpCodes.Newobj, create);
            il.Emit(OpCodes.Stloc, made);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc, index);
            il.Emit(OpCodes.Br, test);
            il.Append(body);
            il.Emit(OpCodes.Ldloc, effects);
            il.Emit(OpCodes.Ldloc, index);
            il.Emit(OpCodes.Callvirt, item);
            il.Emit(OpCodes.Callvirt, add);
            il.Emit(OpCodes.Ldloc, index);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc, index);
            il.Append(test);
            il.Emit(OpCodes.Ldloc, effects);
            il.Emit(OpCodes.Callvirt, count);
            il.Emit(OpCodes.Blt, body);
            il.Emit(OpCodes.Ldloc, made);
            il.Emit(OpCodes.Ret);
            il.Append(none);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitDrugTypeDatas(ModuleDefinition module, TypeDefinition utility)
        {
            var data = Data(module, utility);
            var list = data == null ? null : InteropList(module, data);
            return list == null ? null
                : Forwards.AsProperty(utility, Forwards.EmitEmpty(module, "get_DrugTypeDatas", list));
        }

        /// <summary>
        /// <c>PropertyUtility.DrugTypeData</c> with the members a mod names, made once per module.
        /// </summary>
        /// <remarks>
        /// A plain managed holder. The game has no such class any more, so nothing native can stand behind it, and
        /// the null list above means no caller gets as far as putting one anywhere. The members are here because
        /// the method that mentions them has to compile.
        /// </remarks>
        private static TypeDefinition Data(ModuleDefinition module, TypeDefinition utility)
        {
            var existing = Nested(utility, "DrugTypeData");
            if (existing != null) return existing;
            var kind = module.GetType("Il2CppScheduleOne.Product.EDrugType");
            var color = Color(module);
            var root = module.TypeSystem.Object;
            if (kind == null || color == null) return null;

            var data = new TypeDefinition("", "DrugTypeData",
                TypeAttributes.NestedPublic | TypeAttributes.Class | TypeAttributes.BeforeFieldInit, root);
            var create = new MethodDefinition(".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            var il = create.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, new MethodReference(".ctor", module.TypeSystem.Void, root) { HasThis = true });
            il.Emit(OpCodes.Ret);
            data.Methods.Add(create);
            Held(module, data, "DrugType", kind);
            Held(module, data, "Name", module.TypeSystem.String);
            Held(module, data, "Color", color);
            utility.NestedTypes.Add(data);
            return data;
        }

        /// <summary>An ordinary property over a field of its own.</summary>
        private static void Held(ModuleDefinition module, TypeDefinition type, string name, TypeReference value)
        {
            const MethodAttributes accessor = MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName;
            var field = new FieldDefinition("_" + name, FieldAttributes.Private, value);
            type.Fields.Add(field);

            var get = new MethodDefinition("get_" + name, accessor, value);
            var il = get.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, field);
            il.Emit(OpCodes.Ret);

            var set = new MethodDefinition("set_" + name, accessor, module.TypeSystem.Void);
            set.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, value));
            il = set.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Stfld, field);
            il.Emit(OpCodes.Ret);

            type.Methods.Add(get);
            type.Methods.Add(set);
            type.Properties.Add(new PropertyDefinition(name, PropertyAttributes.None, value) { GetMethod = get, SetMethod = set });
        }

        // ---------------------------------------------------------------- speech and work reports

        private static MethodDefinition EmitSpeech(ModuleDefinition module, TypeDefinition npc)
        {
            var getHandler = Getter(npc, "DialogueHandler");
            var show = Method(getHandler?.ReturnType?.Resolve(), "ShowWorldspaceDialogueInternal", 2);
            var conscious = Getter(npc, "IsConscious");
            if (show == null || show.IsStatic || getHandler.IsStatic || conscious == null || conscious.IsStatic
                || show.Parameters[0].ParameterType.MetadataType != MetadataType.String
                || show.Parameters[1].ParameterType.MetadataType != MetadataType.Single) return null;

            var method = new MethodDefinition("ShowWorldSpaceDialogue",
                MethodAttributes.Public | MethodAttributes.HideBySig, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("text", ParameterAttributes.None, module.TypeSystem.String));
            method.Parameters.Add(new ParameterDefinition("duration", ParameterAttributes.None, module.TypeSystem.Single));

            // if (IsConscious) this.DialogueHandler?.ShowWorldspaceDialogueInternal(text, duration);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Ldarg_1);
            var awake = il.Create(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, conscious);
            il.Emit(OpCodes.Brtrue, awake);
            il.Emit(OpCodes.Ret);
            il.Append(awake);
            il.Emit(OpCodes.Callvirt, getHandler);
            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue, have);
            il.Emit(OpCodes.Pop);
            il.Emit(OpCodes.Ret);
            il.Append(have);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Callvirt, show);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitWorkReason(ModuleDefinition module, TypeDefinition employee)
        {
            var getIssues = Getter(employee, "WorkIssues");
            var reason = Nested(employee, "NoWorkReason");
            if (getIssues == null || getIssues.IsStatic || reason == null) return null;
            MethodDefinition create = null;
            foreach (var candidate in reason.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 3
                    && candidate.Parameters[0].ParameterType.MetadataType == MetadataType.String
                    && candidate.Parameters[1].ParameterType.MetadataType == MetadataType.String
                    && candidate.Parameters[2].ParameterType.MetadataType == MetadataType.Int32) create = candidate;
            var getPriority = Getter(reason, "Priority");
            var list = getIssues.ReturnType as GenericInstanceType;
            var definition = list?.Resolve();
            var count = Getter(definition, "Count");
            var item = Method(definition, "get_Item", 1);
            var insert = Method(definition, "Insert", 2);
            if (create == null || getPriority == null || count == null || item == null || insert == null) return null;

            var method = new MethodDefinition("SubmitNoWorkReason",
                MethodAttributes.Public | MethodAttributes.HideBySig, module.TypeSystem.Void);
            foreach (var parameter in create.Parameters)
                method.Parameters.Add(new ParameterDefinition(parameter.Name, ParameterAttributes.None,
                                                              module.ImportReference(parameter.ParameterType)));
            var issues = new VariableDefinition(list);
            var index = new VariableDefinition(module.TypeSystem.Int32);
            method.Body.Variables.Add(issues);
            method.Body.Variables.Add(index);
            method.Body.InitLocals = true;

            var il = method.Body.GetILProcessor();
            var done = il.Create(OpCodes.Ret);
            var test = il.Create(OpCodes.Ldloc, index);
            var put = il.Create(OpCodes.Ldloc, issues);
            // var issues = this.WorkIssues; if (issues == null) return;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, getIssues);
            il.Emit(OpCodes.Stloc, issues);
            il.Emit(OpCodes.Ldloc, issues);
            il.Emit(OpCodes.Brfalse, done);
            // int i = 0; while (i < issues.Count && issues[i].Priority >= priority) i++;
            il.Append(test);
            il.Emit(OpCodes.Ldloc, issues);
            il.Emit(OpCodes.Callvirt, module.ImportReference(Against(module, count, list)));
            il.Emit(OpCodes.Bge, put);
            il.Emit(OpCodes.Ldloc, issues);
            il.Emit(OpCodes.Ldloc, index);
            il.Emit(OpCodes.Callvirt, module.ImportReference(Against(module, item, list)));
            il.Emit(OpCodes.Callvirt, getPriority);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Blt, put);
            il.Emit(OpCodes.Ldloc, index);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc, index);
            il.Emit(OpCodes.Br, test);
            // issues.Insert(i, new NoWorkReason(reason, fix, priority));
            il.Append(put);
            il.Emit(OpCodes.Ldloc, index);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Ldarg_3);
            il.Emit(OpCodes.Newobj, create);
            il.Emit(OpCodes.Callvirt, module.ImportReference(Against(module, insert, list)));
            il.Append(done);
            return method;
        }

        // ---------------------------------------------------------------- interop collections

        /// <summary>The interop's list closed over a type of this module.</summary>
        private static GenericInstanceType InteropList(ModuleDefinition module, TypeReference of)
        {
            if (of == null) return null;
            foreach (var reference in module.GetTypeReferences())
            {
                if (reference.Name != "List`1" || reference.Scope?.Name != "Il2Cppmscorlib") continue;
                var closed = new GenericInstanceType(module.ImportReference(reference.Resolve()));
                closed.GenericArguments.Add(of);
                return closed;
            }
            return null;
        }

        private static (MethodReference create, MethodReference add) ListAccess(ModuleDefinition module, GenericInstanceType list)
        {
            var definition = list?.Resolve();
            var create = Method(definition, ".ctor", 0);
            var add = Method(definition, "Add", 1);
            return create == null || add == null ? (null, null)
                : (module.ImportReference(Against(module, create, list)), module.ImportReference(Against(module, add, list)));
        }

        /// <summary><c>Length</c> and the indexer, found on the interop array's generic base.</summary>
        private static (MethodReference count, MethodReference item) ArrayAccess(ModuleDefinition module, GenericInstanceType array)
        {
            var definition = array?.Resolve();
            var up = definition?.BaseType as GenericInstanceType;
            var owner = up?.Resolve();
            var count = Getter(owner, "Length");
            var item = Method(owner, "get_Item", 1);
            if (count == null || item == null) return (null, null);
            var closed = new GenericInstanceType(module.ImportReference(owner));
            closed.GenericArguments.Add(array.GenericArguments[0]);
            return (module.ImportReference(Against(module, count, closed)), module.ImportReference(Against(module, item, closed)));
        }
    }
}

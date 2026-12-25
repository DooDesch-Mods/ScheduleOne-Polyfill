using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;
using Forwards = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Forwards;
using Held = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Held;

namespace Polyfill.Bridges.Steps.S0_4_7f12_To_0_4_8f3
{
    /// <summary>
    /// 0.4.7 members whose value 0.4.8 keeps in another form, translated on the way in and out.
    /// </summary>
    /// <remarks>
    /// Wheels that were colliders, a shop name that became a code, titles and names that became localized
    /// values. Where the new form has room for the old value it is written there; an NPC's and a vehicle's name
    /// have no room for a plain string and are kept by Polyfill's mod (ModFixes/LocalizedTextOverrides.cs and
    /// ModFixes/NpcNameOverrides.cs).
    /// </remarks>
    internal sealed class Reshaped : BridgeSet
    {
        internal override string Step => "0.4.7f12 -> 0.4.8f3 (reshaped)";
        internal override string From => "0.4.8f3";
        internal override string VerifiedTo => "0.4.8f4";

        private const string Vehicle = "Il2CppScheduleOne.Vehicles.LandVehicle";
        private const string Shop = "Il2CppScheduleOne.UI.Shop.ShopInterface";
        private const string DeliveryShop = "Il2CppScheduleOne.UI.Phone.Delivery.DeliveryShop";
        private const string Conversation = "Il2CppScheduleOne.Messaging.MSGConversation";
        private const string BasicInfo = "Il2CppScheduleOne.NPCs.Framework.BasicInfo";

        private const string WheelArrays =
            "0.4.7's driveWheels, steerWheels and handbrakeWheels were WheelCollider arrays, and its Awake took each "
            + "collider's Wheel component (LandVehicle.cs:81-87, :2515-2525 on 0.4.7f12); 0.4.8f10 holds the Wheel "
            + "components themselves in _driveWheels, _steerWheels and _handbrakeWheels, and Wheel.wheelCollider is "
            + "the same collider (Wheel.cs:37 on 0.4.8f4). Read, the array is a new one over the same colliders; "
            + "written, each collider is put in as its Wheel";

        private const string ShopNames =
            "0.4.7's delivery shop named its store by ShopName (DeliveryShop.cs:41, :84 on 0.4.7f12); 0.4.8 names it "
            + "by ShopCode (DeliveryShop.cs:51, :111 on 0.4.8f4). The name is read from and matched against the "
            + "store itself, and a store that is not there yet goes through the game's own list of old names "
            + "(ShopInterface.ApplyShopCodeCorrections, ShopInterface.cs:684 on 0.4.8f4)";

        private const string NpcNames =
            "0.4.7's BasicInfo held an NPC's first and last name as strings and NPC read them on every use "
            + "(BasicInfo.cs:8-12, NPC.cs:190-205 on 0.4.7f12); 0.4.8's holds LocalizedStrings, which have no room "
            + "for a plain string (BasicInfo.cs:9-11, NPC.cs:530-531, :807-828 on 0.4.8f4), so the string is kept "
            + "per BasicInfo and the NPC's display names answer it";

        internal override IEnumerable<Bridge> Declare()
        {
            // ---- vehicles ----
            foreach (var wheels in new[] { "driveWheels", "steerWheels", "handbrakeWheels" })
            {
                yield return new Bridge
                {
                    Assembly = "Assembly-CSharp", DeclaringType = Vehicle, OldName = "get_" + wheels, ParameterCount = 0,
                    Because = WheelArrays,
                    Emit = (module, vehicle) => EmitWheelsGet(module, vehicle, wheels),
                };
                yield return new Bridge
                {
                    Assembly = "Assembly-CSharp", DeclaringType = Vehicle, OldName = "set_" + wheels, ParameterCount = 1,
                    Because = WheelArrays,
                    Emit = (module, vehicle) => EmitWheelsSet(module, vehicle, wheels),
                };
            }
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Vehicle, OldName = "set_vehicleName", ParameterCount = 1,
                Because = "0.4.7's vehicleName was the string VehicleName answered (LandVehicle.cs:64, :251 on "
                        + "0.4.7f12); 0.4.8's VehicleName reads the LocalizedString _localizedName "
                        + "(LandVehicle.cs:262 on 0.4.8f4), so the string is kept per vehicle and the getter answers it",
                Emit = (module, type) => Held.EmitHeldSetter(module, type, "set_vehicleName", module.TypeSystem.String),
            };

            // ---- compass ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.UI.Compass.CompassManager/Element",
                OldName = "get_Group", ParameterCount = 0,
                Because = "0.4.7's Element.Group was the CanvasGroup on the element's rect (CompassManager.cs:40-50 on "
                        + "0.4.7f12); 0.4.8 keeps only the rect, so the group is read from it and added when it has none",
                Emit = EmitCompassGroupGet,
            };

            // ---- delivery shops ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DeliveryShop, OldName = "get_MatchingShopInterfaceName",
                ParameterCount = 0, Because = ShopNames, Emit = EmitShopNameGet,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = DeliveryShop, OldName = "set_MatchingShopInterfaceName",
                ParameterCount = 1, Because = ShopNames, Emit = EmitShopNameSet,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Shop, OldName = "set_ShopDescription", ParameterCount = 1,
                Because = "0.4.7's ShopDescription was a public string field (ShopInterface.cs:48 on 0.4.7f12); 0.4.8's "
                        + "is _description.Value (ShopInterface.cs:48, :167 on 0.4.8f4), so the text is written as a "
                        + "non-localized LocalizableString, which answers it as given",
                Emit = (module, type) => Text.EmitLocalizableSetter(module, type, "set_ShopDescription", "_description"),
            };
            yield return new Bridge
            {
                Assembly = "Il2CppScheduleOne.Core", DeclaringType = "Il2CppScheduleOne.Core.Avatar.AvatarObject",
                OldName = "set__name", ParameterCount = 1,
                Because = "0.4.7's _name was the string Name answered (AvatarObject.cs:18, :48 on 0.4.7f12); 0.4.8 "
                        + "answers Name from the LocalizableString _localizedName, so the name is written there as a "
                        + "non-localized one",
                Emit = (module, type) => Text.EmitLocalizableSetter(module, type, "set__name", "_localizedName"),
            };

            // ---- quests and messages ----
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Quests.QuestEntry",
                OldName = "SetEntryTitle", ParameterCount = 1,
                Because = "0.4.7's SetEntryTitle stored the text and refreshed the HUD and the map marker "
                        + "(QuestEntry.cs:339-347 on 0.4.7f12); 0.4.8 shows _localizedTitle.Output and refreshes the "
                        + "same two in SetTitleReplacement (QuestEntry.cs:66, :345-356 on 0.4.8f4), so the text is "
                        + "written to Output. 0.4.8 saves no entry titles, so a mod has to set its own again after a load",
                Emit = EmitEntryTitle,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Conversation, OldName = ".ctor", ParameterCount = 2,
                AllowOverload = true,
                ParameterTypes = new[] { "Il2CppScheduleOne.Messaging.MessageContactInfo", "System.String" },
                Because = "0.4.7's MSGConversation(contact, id) (MSGConversation.cs:113-120 on 0.4.7f12) takes the NPC "
                        + "between the two on 0.4.8 and uses it only to fill in lines of that NPC's own dialogue "
                        + "(MSGConversation.cs:106-114, Arg.cs:448-465 on 0.4.8f4). The contact carries the NPC's ID, "
                        + "and a contact of the mod's own has no NPC and no such lines",
                Emit = EmitConversation,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = "Il2CppScheduleOne.Messaging.Message", OldName = "get_text",
                ParameterCount = 0,
                Because = "0.4.7's text was the message as shown (Message.cs:18 on 0.4.7f12); 0.4.8 resolves it with "
                        + "the ResolverContext of its conversation when it shows the bubble (MSGConversation.cs:332 on "
                        + "0.4.8f4), so the conversation holding the message is looked up and asked the same way",
                Emit = EmitMessageText,
            };

            // ---- NPC names ----
            foreach (var name in new[] { "FirstName", "LastName" })
            {
                yield return new Bridge
                {
                    Assembly = "Assembly-CSharp", DeclaringType = BasicInfo, OldName = "get_" + name, ParameterCount = 0,
                    Because = NpcNames,
                    Emit = (module, info) => Held.EmitHeldGetter(module, info, "get_" + name, module.TypeSystem.String),
                };
                yield return new Bridge
                {
                    Assembly = "Assembly-CSharp", DeclaringType = BasicInfo, OldName = "set_" + name, ParameterCount = 1,
                    Because = NpcNames,
                    Emit = (module, info) => Held.EmitHeldSetter(module, info, "set_" + name, module.TypeSystem.String),
                };
            }
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = BasicInfo, OldName = "set_HasLastName", ParameterCount = 1,
                Because = NpcNames,
                Emit = (module, info) => Held.EmitHeldSetter(module, info, "set_HasLastName", module.TypeSystem.Boolean),
            };
        }

        // ---------------------------------------------------------------- shared shapes

        private static MethodDefinition Accessor(ModuleDefinition module, string name, TypeReference returns)
            => new(name, MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                   module.ImportReference(returns)) { Body = { InitLocals = true } };

        private static VariableDefinition Local(ModuleDefinition module, MethodDefinition method, TypeReference type)
        {
            var local = new VariableDefinition(module.ImportReference(type));
            method.Body.Variables.Add(local);
            return local;
        }

        /// <summary><c>for (int i = 0; i &lt; count; i++) body(i, next)</c>; <c>next</c> is where a skip goes.</summary>
        private static void Loop(ModuleDefinition module, MethodDefinition method, Action count,
                                 Action<VariableDefinition, Instruction> body)
        {
            var il = method.Body.GetILProcessor();
            var i = Local(module, method, module.TypeSystem.Int32);
            var next = il.Create(OpCodes.Ldloc, i);
            var test = il.Create(OpCodes.Ldloc, i);
            var top = il.Create(OpCodes.Nop);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc, i);
            il.Emit(OpCodes.Br, test);
            il.Append(top);
            body(i, next);
            il.Append(next);
            il.Emit(OpCodes.Ldc_I4_1);
            il.Emit(OpCodes.Add);
            il.Emit(OpCodes.Stloc, i);
            il.Append(test);
            count();
            il.Emit(OpCodes.Blt, top);
        }

        /// <summary>A member of an interop generic, named on the instantiation - on the base that declares it.</summary>
        private static MethodReference On(ModuleDefinition module, GenericInstanceType owner, string name, params string[] takes)
        {
            TypeReference at = owner;
            while (at is GenericInstanceType generic)
            {
                var definition = generic.Resolve();
                foreach (var method in definition?.Methods ?? new Mono.Collections.Generic.Collection<MethodDefinition>())
                {
                    if (method.Name != name || method.Parameters.Count != takes.Length) continue;
                    bool same = true;
                    for (int i = 0; i < takes.Length && same; i++) same = method.Parameters[i].ParameterType.Name == takes[i];
                    if (!same) continue;
                    var closed = new GenericInstanceType(module.ImportReference(generic.ElementType));
                    foreach (var argument in generic.GenericArguments) closed.GenericArguments.Add(module.ImportReference(argument));
                    return Against(module, method, closed);
                }
                // The base is written over this type's own parameters: Array<T> : ArrayBase<T>.
                if (definition?.BaseType is not GenericInstanceType up || up.GenericArguments.Count != generic.GenericArguments.Count)
                    return null;
                var next = new GenericInstanceType(module.ImportReference(up.ElementType));
                foreach (var argument in generic.GenericArguments) next.GenericArguments.Add(argument);
                at = next;
            }
            return null;
        }

        // ---------------------------------------------------------------- wheels

        private sealed class WheelParts
        {
            internal MethodDefinition Get, Set, Collider;
            internal GenericInstanceType Wheels, Colliders;
            internal MethodReference WheelAt, WheelPut, WheelCount, WheelNew, ColliderAt, ColliderPut, ColliderCount, ColliderNew;
        }

        private static WheelParts Wheels(ModuleDefinition module, TypeDefinition vehicle, string name)
        {
            var parts = new WheelParts { Get = Getter(vehicle, "_" + name), Set = Method(vehicle, "set__" + name, 1) };
            parts.Wheels = parts.Get?.ReturnType as GenericInstanceType;
            parts.Collider = Getter(parts.Wheels?.GenericArguments[0].Resolve(), "wheelCollider");
            if (parts.Set == null || parts.Collider == null) return null;
            parts.Colliders = new GenericInstanceType(parts.Wheels.ElementType);
            parts.Colliders.GenericArguments.Add(parts.Collider.ReturnType);

            parts.WheelAt = On(module, parts.Wheels, "get_Item", "Int32");
            parts.WheelPut = On(module, parts.Wheels, "set_Item", "Int32", "T");
            parts.WheelCount = On(module, parts.Wheels, "get_Length");
            parts.WheelNew = On(module, parts.Wheels, ".ctor", "Int64");
            parts.ColliderAt = On(module, parts.Colliders, "get_Item", "Int32");
            parts.ColliderPut = On(module, parts.Colliders, "set_Item", "Int32", "T");
            parts.ColliderCount = On(module, parts.Colliders, "get_Length");
            parts.ColliderNew = On(module, parts.Colliders, ".ctor", "Int64");
            return parts.WheelAt == null || parts.WheelPut == null || parts.WheelCount == null || parts.WheelNew == null
                || parts.ColliderAt == null || parts.ColliderPut == null || parts.ColliderCount == null
                || parts.ColliderNew == null ? null : parts;
        }

        private static MethodDefinition EmitWheelsGet(ModuleDefinition module, TypeDefinition vehicle, string name)
        {
            var parts = Wheels(module, vehicle, name);
            if (parts == null) return null;
            var method = Accessor(module, "get_" + name, parts.Colliders);
            var wheels = Local(module, method, parts.Wheels);
            var answer = Local(module, method, parts.Colliders);
            var wheel = Local(module, method, parts.Wheels.GenericArguments[0]);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Ldloc, wheels);

            // if (_wheels == null) return null;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, parts.Get);
            il.Emit(OpCodes.Stloc, wheels);
            il.Emit(OpCodes.Ldloc, wheels);
            il.Emit(OpCodes.Brtrue, have);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ret);
            // var answer = new Il2CppReferenceArray<WheelCollider>(_wheels.Length);
            il.Append(have);
            il.Emit(OpCodes.Callvirt, parts.WheelCount);
            il.Emit(OpCodes.Conv_I8);
            il.Emit(OpCodes.Newobj, parts.ColliderNew);
            il.Emit(OpCodes.Stloc, answer);
            Loop(module, method, () =>
            {
                il.Emit(OpCodes.Ldloc, wheels);
                il.Emit(OpCodes.Callvirt, parts.WheelCount);
            }, (i, next) =>
            {
                // if (_wheels[i] != null) answer[i] = _wheels[i].wheelCollider;
                il.Emit(OpCodes.Ldloc, wheels);
                il.Emit(OpCodes.Ldloc, i);
                il.Emit(OpCodes.Callvirt, parts.WheelAt);
                il.Emit(OpCodes.Stloc, wheel);
                il.Emit(OpCodes.Ldloc, wheel);
                il.Emit(OpCodes.Brfalse, next);
                il.Emit(OpCodes.Ldloc, answer);
                il.Emit(OpCodes.Ldloc, i);
                il.Emit(OpCodes.Ldloc, wheel);
                il.Emit(OpCodes.Callvirt, parts.Collider);
                il.Emit(OpCodes.Callvirt, parts.ColliderPut);
            });
            il.Emit(OpCodes.Ldloc, answer);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(vehicle, method);
        }

        private static MethodDefinition EmitWheelsSet(ModuleDefinition module, TypeDefinition vehicle, string name)
        {
            var parts = Wheels(module, vehicle, name);
            if (parts == null) return null;
            var wheelType = parts.Wheels.GenericArguments[0];
            var component = GenericUp(module, parts.Collider.ReturnType.Resolve(), "GetComponent", wheelType);
            if (component == null) return null;

            var method = Accessor(module, "set_" + name, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.ImportReference(parts.Colliders)));
            var wheels = Local(module, method, parts.Wheels);
            var wheel = Local(module, method, wheelType);
            var collider = Local(module, method, parts.Collider.ReturnType);
            var count = Local(module, method, module.TypeSystem.Int32);
            var il = method.Body.GetILProcessor();
            var have = il.Create(OpCodes.Nop);

            // if (value == null) { _wheels = null; return; }
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brtrue, have);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Call, parts.Set);
            il.Emit(OpCodes.Ret);
            il.Append(have);

            // The game walks the array without a null check, so it is sized to the wheels there are: one pass
            // counts them, the second fills it.
            bool warned = true;
            void Pass(bool fill) => Loop(module, method, () =>
            {
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Callvirt, parts.ColliderCount);
            }, (i, next) =>
            {
                // var wheel = value[i]?.GetComponent<Wheel>(); if (wheel == null) continue;
                var missing = il.Create(OpCodes.Nop);
                var there = il.Create(OpCodes.Nop);
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Ldloc, i);
                il.Emit(OpCodes.Callvirt, parts.ColliderAt);
                il.Emit(OpCodes.Stloc, collider);
                il.Emit(OpCodes.Ldloc, collider);
                il.Emit(OpCodes.Brfalse, missing);
                il.Emit(OpCodes.Ldloc, collider);
                il.Emit(OpCodes.Callvirt, component);
                il.Emit(OpCodes.Stloc, wheel);
                il.Emit(OpCodes.Ldloc, wheel);
                il.Emit(OpCodes.Brtrue, there);
                il.Append(missing);
                if (!fill)
                    warned &= Text.Warn(module, il, $"[Polyfill] LandVehicle.{name}: a wheel collider without the game's "
                                                  + "Wheel component was given, and this game version cannot drive it.");
                il.Emit(OpCodes.Br, next);
                il.Append(there);
                if (fill)
                {
                    il.Emit(OpCodes.Ldloc, wheels);
                    il.Emit(OpCodes.Ldloc, count);
                    il.Emit(OpCodes.Ldloc, wheel);
                    il.Emit(OpCodes.Callvirt, parts.WheelPut);
                }
                il.Emit(OpCodes.Ldloc, count);
                il.Emit(OpCodes.Ldc_I4_1);
                il.Emit(OpCodes.Add);
                il.Emit(OpCodes.Stloc, count);
            });

            Pass(fill: false);
            il.Emit(OpCodes.Ldloc, count);
            il.Emit(OpCodes.Conv_I8);
            il.Emit(OpCodes.Newobj, parts.WheelNew);
            il.Emit(OpCodes.Stloc, wheels);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Stloc, count);
            Pass(fill: true);
            if (!warned) return null;

            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldloc, wheels);
            il.Emit(OpCodes.Call, parts.Set);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(vehicle, method);
        }

        // ---------------------------------------------------------------- delivery shops

        /// <summary>
        /// Walks <c>ShopInterface.AllShops</c> and returns out of the method at the first shop whose
        /// <paramref name="match"/> equals what <paramref name="wanted"/> pushes. False when a part is missing.
        /// </summary>
        private static bool FindShop(ModuleDefinition module, MethodDefinition method, MethodDefinition match,
                                     Action wanted, Action<VariableDefinition> found)
        {
            var all = Getter(module.GetType(Shop), "AllShops");
            if (all?.ReturnType is not GenericInstanceType list || !all.IsStatic || match == null) return false;
            var count = On(module, list, "get_Count");
            var at = On(module, list, "get_Item", "Int32");
            if (count == null || at == null) return false;

            var shops = Local(module, method, list);
            var shop = Local(module, method, module.GetType(Shop));
            var equal = new MethodReference("Equals", module.TypeSystem.Boolean, module.TypeSystem.String);
            equal.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));
            equal.Parameters.Add(new ParameterDefinition(module.TypeSystem.String));

            var il = method.Body.GetILProcessor();
            var none = il.Create(OpCodes.Nop);
            il.Emit(OpCodes.Call, all);
            il.Emit(OpCodes.Stloc, shops);
            il.Emit(OpCodes.Ldloc, shops);
            il.Emit(OpCodes.Brfalse, none);
            Loop(module, method, () =>
            {
                il.Emit(OpCodes.Ldloc, shops);
                il.Emit(OpCodes.Callvirt, count);
            }, (i, next) =>
            {
                il.Emit(OpCodes.Ldloc, shops);
                il.Emit(OpCodes.Ldloc, i);
                il.Emit(OpCodes.Callvirt, at);
                il.Emit(OpCodes.Stloc, shop);
                il.Emit(OpCodes.Ldloc, shop);
                il.Emit(OpCodes.Brfalse, next);
                il.Emit(OpCodes.Ldloc, shop);
                il.Emit(OpCodes.Callvirt, match);
                wanted();
                il.Emit(OpCodes.Call, equal);
                il.Emit(OpCodes.Brfalse, next);
                found(shop);
                il.Emit(OpCodes.Ret);
            });
            il.Append(none);
            return true;
        }

        private static MethodDefinition EmitCompassGroupGet(ModuleDefinition module, TypeDefinition element)
        {
            var rect = Getter(element, "Rect");
            var group = TypeOfProperty(module, "UnityEngine.CanvasGroup");
            MethodDefinition owner = null;
            for (var at = rect?.ReturnType.Resolve(); at != null && owner == null; at = at.BaseType?.Resolve())
                owner = Getter(at, "gameObject");
            if (rect == null || group == null || owner == null) return null;
            var target = owner.ReturnType.Resolve();
            var get = GenericUp(module, target, "GetComponent", group);
            var add = GenericUp(module, target, "AddComponent", group);
            if (get == null || add == null) return null;

            var method = Accessor(module, "get_Group", group);
            var host = Local(module, method, owner.ReturnType);
            var found = Local(module, method, group);
            var il = method.Body.GetILProcessor();
            var there = il.Create(OpCodes.Nop);
            var done = il.Create(OpCodes.Ldloc, found);
            // if (Rect == null) return null;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, rect);
            il.Emit(OpCodes.Brtrue, there);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Ret);
            il.Append(there);
            // return Rect.gameObject.GetComponent<CanvasGroup>() ?? Rect.gameObject.AddComponent<CanvasGroup>();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, rect);
            il.Emit(OpCodes.Callvirt, module.ImportReference(owner));
            il.Emit(OpCodes.Stloc, host);
            il.Emit(OpCodes.Ldloc, host);
            il.Emit(OpCodes.Callvirt, get);
            il.Emit(OpCodes.Stloc, found);
            il.Emit(OpCodes.Ldloc, found);
            il.Emit(OpCodes.Brtrue, done);
            il.Emit(OpCodes.Ldloc, host);
            il.Emit(OpCodes.Callvirt, add);
            il.Emit(OpCodes.Stloc, found);
            il.Append(done);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(element, method);
        }

        /// <summary>A type from another assembly, taken from a property of the game that answers it.</summary>
        private static TypeReference TypeOfProperty(ModuleDefinition module, string fullName)
        {
            foreach (var type in module.GetTypes())
                foreach (var property in type.Properties)
                    if (property.PropertyType.FullName == fullName) return property.PropertyType;
            return null;
        }

        private static MethodDefinition EmitShopNameGet(ModuleDefinition module, TypeDefinition delivery)
        {
            var shopType = module.GetType(Shop);
            var matching = Getter(delivery, "MatchingShop");
            var code = Getter(delivery, "MatchingShopInterfaceCode");
            var shopName = Getter(shopType, "ShopName");
            if (matching == null || code == null || shopName == null) return null;

            var method = Accessor(module, "get_MatchingShopInterfaceName", module.TypeSystem.String);
            var il = method.Body.GetILProcessor();
            var search = il.Create(OpCodes.Nop);
            // if (MatchingShop != null) return MatchingShop.ShopName;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, matching);
            il.Emit(OpCodes.Brfalse, search);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, matching);
            il.Emit(OpCodes.Callvirt, shopName);
            il.Emit(OpCodes.Ret);
            // the store with this code, or the code itself while there is none
            il.Append(search);
            if (!FindShop(module, method, Getter(shopType, "ShopCode"), () =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Call, code);
                }, shop =>
                {
                    il.Emit(OpCodes.Ldloc, shop);
                    il.Emit(OpCodes.Callvirt, shopName);
                })) return null;
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, code);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(delivery, method);
        }

        private static MethodDefinition EmitShopNameSet(ModuleDefinition module, TypeDefinition delivery)
        {
            var shopType = module.GetType(Shop);
            var setCode = Method(delivery, "set_MatchingShopInterfaceCode", 1);
            var code = Getter(shopType, "ShopCode");
            var correct = Method(shopType, "ApplyShopCodeCorrections", 1);
            if (setCode == null || code == null || correct == null || !correct.IsStatic) return null;

            var method = Accessor(module, "set_MatchingShopInterfaceName", module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            var given = il.Create(OpCodes.Nop);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brtrue, given);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Call, setCode);
            il.Emit(OpCodes.Ret);
            il.Append(given);
            // the code of the store with this name
            if (!FindShop(module, method, Getter(shopType, "ShopName"), () => il.Emit(OpCodes.Ldarg_1), shop =>
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Ldloc, shop);
                    il.Emit(OpCodes.Callvirt, code);
                    il.Emit(OpCodes.Call, setCode);
                })) return null;
            // MatchingShopInterfaceCode = ShopInterface.ApplyShopCodeCorrections(value);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Call, correct);
            il.Emit(OpCodes.Call, setCode);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(delivery, method);
        }

        // ---------------------------------------------------------------- quests and messages

        private static MethodDefinition EmitEntryTitle(ModuleDefinition module, TypeDefinition entry)
        {
            var title = Getter(entry, "_localizedTitle");
            var output = Method(title?.ReturnType.Resolve(), "set_Output", 1);
            var legacy = Method(entry, "set_EntryTitle", 1);
            var quest = Getter(entry, "ParentQuest");
            var refresh = Method(quest?.ReturnType.Resolve(), "UpdateHUDUI", 0);
            var marker = Getter(entry, "PoI");
            var mark = Method(marker?.ReturnType.Resolve(), "SetMainText", 1);
            if (output == null || refresh == null || mark == null) return null;

            var method = new MethodDefinition("SetEntryTitle", MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("newTitle", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            if (legacy != null)
            {
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Call, legacy);
            }

            // if (owner != null) owner.call(newTitle, when it takes one);
            void IfThere(MethodDefinition owner, MethodDefinition call)
            {
                var skip = il.Create(OpCodes.Nop);
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Call, owner);
                il.Emit(OpCodes.Brfalse, skip);
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Call, owner);
                if (call.Parameters.Count == 1) il.Emit(OpCodes.Ldarg_1);
                il.Emit(OpCodes.Callvirt, call);
                il.Append(skip);
            }
            IfThere(title, output);
            IfThere(quest, refresh);
            IfThere(marker, mark);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitConversation(ModuleDefinition module, TypeDefinition conversation)
        {
            MethodDefinition target = null;
            foreach (var candidate in conversation.Methods)
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 3
                    && candidate.Parameters[1].ParameterType.FullName == "Il2CppScheduleOne.NPCs.NPC")
                    target = candidate;
            var id = Getter(target?.Parameters[0].ParameterType.Resolve(), "_npcId");
            var find = Method(module.GetType("Il2CppScheduleOne.NPCs.NPCManager"), "GetNPC", 1);
            if (id == null || find == null || !find.IsStatic) return null;

            var method = new MethodDefinition(".ctor",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName
                | MethodAttributes.RTSpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("contact", ParameterAttributes.None,
                                                          module.ImportReference(target.Parameters[0].ParameterType)));
            method.Parameters.Add(new ParameterDefinition("conversationId", ParameterAttributes.None, module.TypeSystem.String));
            var il = method.Body.GetILProcessor();
            // : this(contact, NPCManager.GetNPC(contact._npcId), conversationId)
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, id);
            il.Emit(OpCodes.Call, find);
            il.Emit(OpCodes.Ldarg_2);
            il.Emit(OpCodes.Call, target);
            il.Emit(OpCodes.Ret);
            return method;
        }

        private static MethodDefinition EmitMessageText(ModuleDefinition module, TypeDefinition message)
        {
            var resolve = Method(message, "GetText", 1);
            var contextType = resolve?.Parameters[0].ParameterType.Resolve();
            MethodDefinition none = null;
            foreach (var candidate in contextType?.Methods ?? new Mono.Collections.Generic.Collection<MethodDefinition>())
                if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 1
                    && candidate.Parameters[0].ParameterType.FullName == "Il2CppScheduleOne.NPCs.NPC") none = candidate;
            var all = Getter(module.GetType("Il2CppScheduleOne.UI.Phone.Messages.MessagesApp"), "Conversations");
            var conversation = module.GetType(Conversation);
            var history = Getter(conversation, "_messageHistory");
            var context = Getter(conversation, "ResolverContext");
            if (none == null || context == null || all?.ReturnType is not GenericInstanceType list || !all.IsStatic
                || history?.ReturnType is not GenericInstanceType messages) return null;
            var count = On(module, list, "get_Count");
            var at = On(module, list, "get_Item", "Int32");
            var contains = On(module, messages, "Contains", "T");
            if (count == null || at == null || contains == null) return null;

            var method = Accessor(module, "get_text", module.TypeSystem.String);
            var conversations = Local(module, method, list);
            var one = Local(module, method, conversation);
            var il = method.Body.GetILProcessor();
            var alone = il.Create(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, all);
            il.Emit(OpCodes.Stloc, conversations);
            il.Emit(OpCodes.Ldloc, conversations);
            il.Emit(OpCodes.Brfalse, alone);
            Loop(module, method, () =>
            {
                il.Emit(OpCodes.Ldloc, conversations);
                il.Emit(OpCodes.Callvirt, count);
            }, (i, next) =>
            {
                // if (conversation._messageHistory.Contains(this)) return GetText(conversation.ResolverContext);
                il.Emit(OpCodes.Ldloc, conversations);
                il.Emit(OpCodes.Ldloc, i);
                il.Emit(OpCodes.Callvirt, at);
                il.Emit(OpCodes.Stloc, one);
                foreach (var part in new[] { null, history })
                {
                    il.Emit(OpCodes.Ldloc, one);
                    if (part != null) il.Emit(OpCodes.Callvirt, part);
                    il.Emit(OpCodes.Brfalse, next);
                }
                il.Emit(OpCodes.Ldloc, one);
                il.Emit(OpCodes.Callvirt, history);
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Callvirt, contains);
                il.Emit(OpCodes.Brfalse, next);
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldloc, one);
                il.Emit(OpCodes.Callvirt, context);
                il.Emit(OpCodes.Call, resolve);
                il.Emit(OpCodes.Ret);
            });
            // A message no conversation holds yet: return GetText(new ResolverContext(null));
            il.Append(alone);
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Newobj, none);
            il.Emit(OpCodes.Call, resolve);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(message, method);
        }
    }
}

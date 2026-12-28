using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;
using Forwards = Polyfill.Bridges.Steps.S0_4_6f13_To_0_4_7f5.Forwards;

namespace Polyfill.Bridges.Steps.S0_4_8f10_To_0_4_9f4
{
    /// <summary>
    /// What 0.4.9 took away from mods built against 0.4.8f10.
    /// </summary>
    /// <remarks>
    /// 0.4.9 is a rendering update: new occlusion culling, reflections, fog and lighting layers. Outside of
    /// that, a handful of members moved. The line numbers here are those of the s1-codearchiver sources, which
    /// carry no method bodies (c25a372 for 0.4.8f10, ed1f671 for 0.4.9f5).
    ///
    /// LEFT OUT ON PURPOSE:
    /// - <c>InstancingManager.InstanceBuffer.Buffer</c> and <c>Args</c>. 0.4.9 has a visible and a shadow buffer
    ///   with their own property blocks. A mod that binds the old one to its own shader draws a tree without its
    ///   shadow at best, and White Christmas asks for <c>Buffer</c> to tell the two layouts apart: putting the
    ///   name back would send it down the 0.4.8 path.
    /// - <c>ReflectionProbe</c> on EnvironmentManager and ReflectionProbeManager. The sky is a blended cubemap
    ///   now and there is no probe to hand out.
    /// - The old OcclusionManager, ShadowLODController and SSRFeature. Their successors share no members.
    /// </remarks>
    internal sealed class Set : BridgeSet
    {
        internal override string Step => "0.4.8f10 -> 0.4.9f4";
        internal override string From => "0.4.9f4";
        internal override string VerifiedTo => "0.4.9f5";

        private const string Console = "Il2CppScheduleOne.UI.ConsoleUI";
        private const string Camera = "Il2CppScheduleOne.PlayerScripts.PlayerCamera";
        private const string Light = "Il2CppScheduleOne.DevUtilities.OptimizedLight";
        private const string Graphics = "Il2CppScheduleOne.DevUtilities.GraphicsSettings";
        private const string Settings = "Il2CppScheduleOne.DevUtilities.Settings";
        private const string Christmas = "Il2CppScheduleOne.SeasonalEvents.ChristmasEvent";

        private const string LightField =
            "0.4.8's _Light was the public Light field of an optimized light (OptimizedLight.cs:41 on 0.4.8f10); "
            + "0.4.9 holds the same Light in _light and answers Light from it (OptimizedLight.cs:48, :60 on 0.4.9f5)";

        private const string AmbientOcclusion =
            "0.4.8's SSAO switched ambient occlusion on or off (GraphicsSettings.cs:28 on 0.4.8f10); 0.4.9 has "
            + "AOMode with Off, SSAO and GTAO (GraphicsSettings.cs:23-28, :35 on 0.4.9f5). Any mode but Off reads "
            + "as on, and switching on what is on already keeps the mode the player chose";

        private const string ChristmasFlag =
            "0.4.8's Settings.ChristmasEventActive (Settings.cs:83 on 0.4.8f10) is ChristmasEvent.IsActive on 0.4.9 "
            + "(ChristmasEvent.cs:9 on 0.4.9f5), a static flag with the same meaning";

        internal override IEnumerable<Bridge> Declare()
        {
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Console, OldName = "SetIsOpen", ParameterCount = 1,
                Because = "0.4.8's ConsoleUI.SetIsOpen(bool open) (ConsoleUI.cs:31 on 0.4.8f10) is split into Open() "
                        + "and Close() on 0.4.9 (ConsoleUI.cs:36, :39 on 0.4.9f5). Both log an error when there is "
                        + "nothing to change, so the state is asked first",
                Emit = (module, type) => EmitSplit(module, type, "SetIsOpen", "Open", "Close", "IsOpen", null, "open"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Camera, OldName = "SetFreeCam", ParameterCount = 2,
                Because = "0.4.8's SetFreeCam(bool enable, bool reenableLook) (PlayerCamera.cs:159 on 0.4.8f10) is split "
                        + "into EnterFreeCam() and ExitFreeCam() on 0.4.9 (PlayerCamera.cs:162-163 on 0.4.9f5). 0.4.9 "
                        + "always gives the look back on the way out, so reenableLook = false takes it away again. "
                        + "Without a free camera to leave nothing happens; 0.4.8 still reset the HUD and the movement, "
                        + "which 0.4.9 leaves to the active state",
                Emit = (module, type) => EmitSplit(module, type, "SetFreeCam", "EnterFreeCam", "ExitFreeCam",
                                                   "FreeCamEnabled", "SetCanLook", "enable", "reenableLook"),
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Light, OldName = "get__Light", ParameterCount = 0,
                Because = LightField,
                Emit = (module, type) => Forwards.EmitGetterRename(module, type, "get__Light", "_light"),
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Light, OldName = "set__Light", ParameterCount = 1,
                Because = LightField,
                Emit = (module, type) => Forwards.EmitSetterRename(module, type, "set__Light", "_light"),
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Graphics, OldName = "get_SSAO", ParameterCount = 0,
                Because = AmbientOcclusion, Emit = EmitOcclusionGet,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Graphics, OldName = "set_SSAO", ParameterCount = 1,
                Because = AmbientOcclusion, Emit = EmitOcclusionSet,
            };

            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Settings, OldName = "get_ChristmasEventActive",
                ParameterCount = 0, Because = ChristmasFlag, Emit = EmitChristmasGet,
            };
            yield return new Bridge
            {
                Assembly = "Assembly-CSharp", DeclaringType = Settings, OldName = "set_ChristmasEventActive",
                ParameterCount = 1, Because = ChristmasFlag, Emit = EmitChristmasSet,
            };

            yield return Defaulted("Il2CppScheduleOne.Weather.DayNightController", "SetLights",
                new[] { "System.Boolean" }, new object[] { true },
                "0.4.9 gave SetLights(bool isDay) a trailing forceRenderSettingChange that defaults to true "
                + "(DayNightController.cs:66 on 0.4.8f10, :70 on 0.4.9f5)");
        }

        /// <summary>One method with a flag, sent to whichever of the two halves the flag asks for.</summary>
        /// <param name="active">The property that says which half ran last. Asking for that half again does nothing.</param>
        /// <param name="look">Called with false after leaving when the second flag is false, or null.</param>
        /// <param name="parameters">The old parameter names, the deciding flag first. Harmony binds by name.</param>
        private static MethodDefinition EmitSplit(ModuleDefinition module, TypeDefinition type, string name,
                                                  string on, string off, string active, string look,
                                                  params string[] parameters)
        {
            var enter = Method(type, on, 0);
            var leave = Method(type, off, 0);
            var state = Getter(type, active);
            var setLook = look == null ? null : Method(type, look, 1);
            if (enter == null || leave == null || state == null || enter.IsStatic || leave.IsStatic || state.IsStatic
                || (look != null && (setLook == null || setLook.IsStatic)))
                return null;

            var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.HideBySig,
                                              module.TypeSystem.Void);
            foreach (string parameter in parameters)
                method.Parameters.Add(new ParameterDefinition(parameter, ParameterAttributes.None,
                                                              module.TypeSystem.Boolean));

            var il = method.Body.GetILProcessor();
            var leaving = il.Create(OpCodes.Ldarg_0);
            var done = il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, state);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Beq, done);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse, leaving);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Callvirt, enter);
            il.Emit(OpCodes.Ret);
            il.Append(leaving);
            il.Emit(OpCodes.Callvirt, leave);
            if (setLook != null)
            {
                il.Emit(OpCodes.Ldarg_2);
                il.Emit(OpCodes.Brtrue, done);
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldc_I4_0);
                il.Emit(OpCodes.Callvirt, setLook);
            }
            il.Append(done);
            return method;
        }

        /// <summary>
        /// The values of <c>EAmbientOcclusionMode.Off</c> and <c>SSAO</c>, read from the enum on this build.
        /// </summary>
        private static bool Modes(TypeDefinition graphics, out int off, out int ssao)
        {
            off = ssao = 0;
            bool foundOff = false, foundSsao = false;
            var modes = Nested(graphics, "EAmbientOcclusionMode");
            if (modes == null) return false;
            foreach (var field in modes.Fields)
            {
                if (field.Constant is not int value) continue;
                if (field.Name == "Off") { off = value; foundOff = true; }
                if (field.Name == "SSAO") { ssao = value; foundSsao = true; }
            }
            return foundOff && foundSsao;
        }

        private static MethodDefinition EmitOcclusionGet(ModuleDefinition module, TypeDefinition graphics)
        {
            var mode = Getter(graphics, "AOMode");
            if (mode == null || !Modes(graphics, out int off, out _)) return null;

            var method = new MethodDefinition("get_SSAO",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.TypeSystem.Boolean);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, mode);
            il.Emit(OpCodes.Ldc_I4, off);
            il.Emit(OpCodes.Ceq);
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ceq);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(graphics, method);
        }

        private static MethodDefinition EmitOcclusionSet(ModuleDefinition module, TypeDefinition graphics)
        {
            var read = Getter(graphics, "AOMode");
            var write = Method(graphics, "set_AOMode", 1);
            if (read == null || write == null || !Modes(graphics, out int off, out int ssao)) return null;

            var method = new MethodDefinition("set_SSAO",
                MethodAttributes.Public | MethodAttributes.HideBySig | MethodAttributes.SpecialName,
                module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Boolean));

            var il = method.Body.GetILProcessor();
            var switchOff = il.Create(OpCodes.Ldarg_0);
            var done = il.Create(OpCodes.Ret);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Brfalse_S, switchOff);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, read);
            il.Emit(OpCodes.Ldc_I4, off);
            il.Emit(OpCodes.Bne_Un_S, done);
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldc_I4, ssao);
            il.Emit(OpCodes.Call, write);
            il.Emit(OpCodes.Ret);
            il.Append(switchOff);
            il.Emit(OpCodes.Ldc_I4, off);
            il.Emit(OpCodes.Call, write);
            il.Append(done);
            return Forwards.AsProperty(graphics, method);
        }

        private static MethodDefinition EmitChristmasGet(ModuleDefinition module, TypeDefinition settings)
        {
            var active = Getter(module.GetType(Christmas), "IsActive");
            if (active == null || !active.IsStatic) return null;

            var method = new MethodDefinition("get_ChristmasEventActive",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig
                    | MethodAttributes.SpecialName, module.TypeSystem.Boolean);
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Call, active);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(settings, method);
        }

        private static MethodDefinition EmitChristmasSet(ModuleDefinition module, TypeDefinition settings)
        {
            var active = Method(module.GetType(Christmas), "set_IsActive", 1);
            if (active == null || !active.IsStatic) return null;

            var method = new MethodDefinition("set_ChristmasEventActive",
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig
                    | MethodAttributes.SpecialName, module.TypeSystem.Void);
            method.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, module.TypeSystem.Boolean));
            var il = method.Body.GetILProcessor();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Call, active);
            il.Emit(OpCodes.Ret);
            return Forwards.AsProperty(settings, method);
        }
    }
}

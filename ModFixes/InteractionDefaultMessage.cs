using System.Reflection;
using HarmonyLib;
using Il2CppScheduleOne.Interaction;
using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>An interaction prompt a mod adds to an object starts up instead of staying switched off.</summary>
    /// <remarks>
    /// From 0.4.8 on <c>InteractableObject.Awake</c> reads <c>_defaultMessage</c>, which only objects authored in the
    /// editor carry. On a component added at runtime it is null, Awake throws, and Unity leaves the component
    /// disabled: the prompt never shows. This gives such a component a default before Awake reads it - the prompt the
    /// mod already set, or an empty one, which is what a new component had on 0.4.7.
    ///
    /// The members are looked up by name because the build references are older than 0.4.8.
    /// </remarks>
    internal sealed class InteractionDefaultMessage : Fix
    {
        internal override string Id => "interaction-default-message";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.8";
        internal override bool Armed => true;
        internal override string What => "interaction prompts that mods add in the running game work";
        internal override string StandsDownBecause => "prompts that mods add to objects can stay switched off";

        private static MelonLogger.Instance _log;
        private static PropertyInfo _default, _current;
        private static MethodInfo _write;

        internal override bool Apply(MelonLogger.Instance log)
        {
            var awake = AccessTools.Method(typeof(InteractableObject), "Awake");
            _default = AccessTools.Property(typeof(InteractableObject), "_defaultMessage");
            _current = AccessTools.Property(typeof(InteractableObject), "_currentMessage");
            _write = _default == null ? null
                : AccessTools.Method(_default.PropertyType, "SetNonLocalizedString", new[] { typeof(string) });
            if (awake == null || _write == null)
            {
                log.Warning("[fix] interaction-default-message: InteractableObject.Awake or its default message is not "
                          + "there; the game's own code is left as it is.");
                return false;
            }

            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(awake, prefix: new HarmonyMethod(typeof(InteractionDefaultMessage), nameof(BeforeAwake)));
            return true;
        }

        private static void BeforeAwake(InteractableObject __instance)
        {
            try
            {
                if (_default.GetValue(__instance) != null) return;
                var message = Activator.CreateInstance(_default.PropertyType);
                _write.Invoke(message, new object[] { _current?.GetValue(__instance) as string ?? "" });
                _default.SetValue(__instance, message);
                Fixes.Acted("interaction-default-message", _log);
            }
            catch (Exception e)
            {
                _log.Error($"[fix] interaction-default-message: a prompt may stay off: {e}");
                Fixes.Record("interaction-default-message", "setting the default message failed: " + e.GetBaseException().Message);
            }
        }
    }
}

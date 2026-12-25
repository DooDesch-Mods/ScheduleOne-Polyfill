using HarmonyLib;
using Il2CppScheduleOne.Interaction;
using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>StreetVend's vending machines show their "E" prompt again.</summary>
    /// <remarks>
    /// On 0.4.8 <c>InteractableObject.Awake</c> throws for a component added at runtime, because its default message
    /// is not set yet, and Unity leaves the component disabled. StreetVend creates all its prompts that way through
    /// one method and sets the message right after, so switching the result on is enough.
    /// </remarks>
    internal sealed class StreetVendPrompts : Fix
    {
        internal override string Id => "streetvend-prompts";
        internal override string Mod => "StreetVend";
        internal override string ModVersions => "1.0.5";
        internal override string GameVersions => ">=0.4.8";
        internal override string What => "StreetVend's machines show their prompt and can be opened";
        internal override string StandsDownBecause => "StreetVend's prompts stay switched on";

        private static MelonLogger.Instance _log;
        private static bool _said;

        internal override bool Apply(MelonLogger.Instance log)
        {
            var create = AccessTools.Method(AccessTools.TypeByName("StreetVend.Core.Interact"), "Create");
            if (create == null)
            {
                log.Warning("[fix] streetvend-prompts: StreetVend.Core.Interact.Create is not there; its prompts are left as they are.");
                return false;
            }

            _log = log;
            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(create, postfix: new HarmonyMethod(typeof(StreetVendPrompts), nameof(AfterCreate)));
            return true;
        }

        private static void AfterCreate(InteractableObject __result)
        {
            try
            {
                if (__result == null || __result.enabled) return;
                __result.enabled = true;
                if (_said) return;
                _said = true;
                _log.Msg($"[fix] streetvend-prompts: switched the prompt on \"{__result.gameObject.name}\" back on.");
            }
            catch (Exception e)
            {
                _log.Error($"[fix] streetvend-prompts: a prompt stays off: {e}");
                Fixes.Record("streetvend-prompts", "enabling the prompt failed: " + e.GetBaseException().Message);
            }
        }
    }
}

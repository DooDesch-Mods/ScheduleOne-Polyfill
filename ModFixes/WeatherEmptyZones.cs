using HarmonyLib;
using Il2CppScheduleOne.Weather;
using MelonLoader;
using Il2CppList = Il2CppSystem.Collections.Generic.List<Il2CppScheduleOne.Weather.WeatherVolume>;

namespace Polyfill.ModFixes
{
    /// <summary>
    /// A weather zone that never got its data is left out instead of throwing every frame.
    /// </summary>
    /// <remarks>
    /// A client fills each WeatherVolume from one message of the host (WeatherVolume.Initialise). Without it the
    /// zone has no profile and no effects, and both WeatherVolume.UpdateVolume and MaskController.RunWetMaskShader
    /// throw on it in every frame. The zone is checked each time, so one that is filled later runs as usual.
    /// </remarks>
    internal sealed class WeatherEmptyZones : Fix
    {
        internal override string Id => "weather-empty-zones";
        internal override string Mod => "*";
        internal override string ModVersions => "*";
        internal override string GameVersions => ">=0.4.7";

        internal override string What => "a weather zone without data no longer throws every frame";

        internal override string StandsDownBecause
            => "a co-op client whose weather zones got no data from the host logs a NullReferenceException every frame.";

        private static MelonLogger.Instance _log;
        private static bool _said;

        internal override bool Apply(MelonLogger.Instance log)
        {
            _log = log;
            var volume = AccessTools.DeclaredMethod(typeof(WeatherVolume), "UpdateVolume");
            var mask = AccessTools.DeclaredMethod(typeof(MaskController), "RunWetMaskShader");
            if (volume == null || mask == null)
            {
                log.Warning("[fix] weather-empty-zones: the weather methods are not where they were, so an empty "
                          + "weather zone still throws every frame.");
                return false;
            }

            var harmony = new HarmonyLib.Harmony("doodesch.polyfill.fixes");
            harmony.Patch(volume, prefix: new HarmonyMethod(typeof(WeatherEmptyZones), nameof(SkipEmpty)));
            harmony.Patch(mask, prefix: new HarmonyMethod(typeof(WeatherEmptyZones), nameof(DropEmpty)));
            return true;
        }

        private static bool SkipEmpty(WeatherVolume __instance)
        {
            if (__instance._isInitialized) return true;
            Say();
            return false;
        }

        // The game hands this method a copy of its zone list, so removing from it changes nothing else.
        private static void DropEmpty(Il2CppList weatherVolumes)
        {
            for (var i = weatherVolumes.Count - 1; i >= 0; i--)
            {
                var volume = weatherVolumes[i];
                if (volume != null && volume._isInitialized) continue;
                weatherVolumes.RemoveAt(i);
                Say();
            }
        }

        private static void Say()
        {
            if (_said) return;
            _said = true;
            _log?.Warning("[fix] weather-empty-zones: a weather zone got no data from the host and is left out. "
                        + "Weather there can be missing; rejoining may bring it back.");
        }
    }
}

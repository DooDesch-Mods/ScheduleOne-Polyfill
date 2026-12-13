using MelonLoader;

// "Polyfill.Boot" so the companion mod in Mods/ can be plain "Polyfill" - MelonLoader looks melons up by
// name, so two carrying the same one would shadow each other. Same split as SideHustle / SideHustle.Boot.
[assembly: MelonInfo(typeof(Polyfill.Boot.Plugin), "Polyfill.Boot", DooDesch.ModVersion.Current, "DooDesch",
    "https://github.com/DooDesch-Mods/ScheduleOne-Polyfill")]
[assembly: MelonGame("TVGS", "Schedule I")]

// First in, so the repairs are in place before anything can bind to the game - including a plugin that
// loads mods itself. It does not take the Mods pass away from anyone; see ModScan.
[assembly: MelonPriority(int.MinValue)]

namespace Polyfill.Boot
{
    /// <summary>
    /// Keep mods working across game updates by supplying what an update took away.
    /// </summary>
    /// <remarks>
    /// A mod compiled against an older Schedule I asks for names that no longer exist: a type that moved
    /// into another assembly, a member that was renamed, a FishNet RPC whose hash changed with its
    /// signature. Nothing about the mod is wrong; the game moved.
    ///
    /// Polyfill sits between the two. It never edits anyone's mod - the file on disk stays byte for byte
    /// what its author shipped. Instead it puts the missing names back into MelonLoader's own generated
    /// interop assemblies, pointing at wherever the thing lives today, and it answers reflection lookups
    /// that would otherwise return null.
    ///
    /// This phase does neither yet. It reads every mod and says what it cannot find. Nothing is loaded,
    /// deferred or changed by Polyfill - whoever loads the mods today keeps loading them. That report is
    /// what decides which repairs are worth building.
    ///
    /// The timing is not adjustable. OnPreModsLoaded is the only point where the interop assemblies are
    /// final (the generator has run) and no mod has bound to them yet - plugin construction and
    /// OnPreInitialization are both too early, and on the first launch after a game update the files are
    /// literally being rewritten then.
    /// </remarks>
    public sealed class Plugin : MelonPlugin
    {
        internal static MelonLogger.Instance Log { get; private set; }

        /// <summary>The same logger, behind the interface the analysis speaks. See MelonLog.</summary>
        internal static Contract.ILog Say { get; private set; }

        /// <summary>Master switch. Off means MelonLoader's own behaviour, untouched.</summary>
        internal static bool Enabled { get; private set; } = true;

        /// <summary>Report what would be repaired, and repair nothing. The mode to point a doubtful
        /// player at: it answers "what would you do to my game" without doing any of it.</summary>
        internal static bool DryRun { get; private set; }

        /// <summary>
        /// The one layer that sits in front of somebody else's code, and therefore the one with a switch.
        /// </summary>
        /// <remarks>
        /// Everything else Polyfill does is additive and confined to the game's own assemblies. This is
        /// not: it patches Harmony's own lookup, so every patch every mod registers passes through it. That
        /// is worth doing - a patch aimed at a renamed type reaches nothing otherwise - and it is also the
        /// first thing to rule out when a mod that used to work stops working, which needs a switch rather
        /// than a downgrade.
        ///
        /// The repairs are independent of it: turning this off leaves every name Polyfill put back exactly
        /// where it is, and only stops the lookup being helped.
        /// </remarks>
        internal static bool HelpHarmonyFind { get; private set; } = true;

        /// <summary>Leave MelonLoader's runtimeconfig alone. See TieredCompilationOff.</summary>
        internal static bool KeepTieredCompilation { get; private set; }

        public override void OnPreInitialization()
        {
            Log = LoggerInstance;
            Say = new MelonLog(LoggerInstance);
            MelonConsentStore.Install();
            ReadPreferences();
            // Nothing that touches Il2CppAssemblies belongs here: on the first launch after a game update
            // the generator has not run yet and the folder is stale or absent.

            // The one thing that belongs HERE and nowhere later: the sharing question. A modal dialog
            // raised once the game is up can land behind a fullscreen surface and freeze it; at this
            // point the process has no game window at all, so the dialog is the only window there is.
            if (Enabled) FirstAsk.Once(LoggerInstance);

            // Before any mod runs, so a player who crashed at start once is protected from the next launch.
            if (Enabled && !DryRun && !DebugOff("jit")) TieredCompilationOff.Apply(LoggerInstance, KeepTieredCompilation);
        }

        public override void OnPreModsLoaded()
        {
            Log = LoggerInstance;
            Say = new MelonLog(LoggerInstance);
            if (!Enabled)
            {
                LoggerInstance.Msg("switched off in MelonPreferences; your game is exactly as it would be "
                                 + "without Polyfill installed.");
                return;
            }

            try
            {
                Diagnostics.RecordInteropLoadState(LoggerInstance);
                if (RestoreIfAsked()) return;
                Core.AliasDb.Load(Say);
                ModScan.Run(LoggerInstance);

                // After the writing, before the first mod's PatchAll - the only window where both halves
                // of a renamed type can be dealt with. See DeclaredMethodFallback for why the stand-in
                // class alone leaves every Harmony patch on that name unregistered.
                if (!DryRun && HelpHarmonyFind && !DebugOff("declared")) DeclaredMethodFallback.Install(LoggerInstance);
                else if (!HelpHarmonyFind)
                    LoggerInstance.Msg("[harmony] the lookup help is off in MelonPreferences, so a patch "
                                     + "aimed at a type this game renamed will not find it.");

                // Not behind HelpHarmonyFind: that switch is about putting Polyfill in front of another
                // mod's LOOKUP. This changes nothing about what a patch resolves to - it only stops one
                // class that will not bind from ending the mod's whole registration.
                if (!DryRun && !DebugOff("isolation")) PatchClassIsolation.Install(LoggerInstance);
                // Before the first mod patches a game method: every patch from here on goes through it.
                if (!DryRun && !DebugOff("native")) InteropPatchesStayNative.Install(LoggerInstance);
                if (!DryRun && !DebugOff("bulk")) BulkTargetsSkipBridges.Install(LoggerInstance);

                // Beside the isolation, and earlier in the failure: this makes an argument bind that
                // Harmony could not place, so the class the isolation would have caught never fails.
                if (!DryRun && !DebugOff("shape")) PatchArgumentByShape.Install(LoggerInstance);
                if (!DryRun && !DebugOff("result")) PatchNeedsAResult.Install(LoggerInstance);

                // Layer 2. Off under DryRun like everything else: it answers the same questions the same way,
                // but it is still a change to a running game, and "repair nothing" has to mean nothing.
                if (DryRun)
                    LoggerInstance.Msg("[reflect] not installed - DryRun is on.");
                else if (!DebugOff("reflect"))
                    Dynamic.ReflectionFallback.Install(LoggerInstance, Core.InteropIndex.LocateDirectory());
            }
            catch (Exception e)
            {
                // Nothing here owns anything, so standing down costs the player nothing at all: the Mods
                // pass has not been touched and runs exactly as it would without this plugin installed.
                LoggerInstance.Error("[boot] Polyfill failed and stood down; your mods load normally: " + e);
            }
        }

        /// <summary>
        /// The one moment where every mod assembly is loaded and none of them has run yet.
        /// </summary>
        /// <remarks>
        /// A guard around another mod's startup code can only be installed here. OnPreModsLoaded is too
        /// early - the assembly is not loaded, so its type cannot be found - and a ModFix is far too late,
        /// because those run on the first frame the game can answer them and the call being guarded happens
        /// during OnInitializeMelon. Plugins are melons too, and they are initialised before mods.
        /// </remarks>
        public override void OnInitializeMelon()
        {
            if (!Enabled || DryRun) return;
            // Here and not in OnPreModsLoaded: it reads the game's method pointers, which needs the runtime up,
            // and it has to be in place before the first mod patches.
            if (!DebugOff("folded")) FoldedTargetsShareOneDetour.Install(LoggerInstance);
            if (!DebugOff("chemtile")) ChemicalPlantTileHook.Install(LoggerInstance);
            if (!DebugOff("sweep")) try { InteropTypeSweep.Install(LoggerInstance, Core.InteropIndex.LocateDirectory()); }
            catch (Exception e) { LoggerInstance.Warning("[sweep] " + e.Message); }
        }

        /// <summary>
        /// A boot layer left out on purpose, for narrowing a crash down to one of them. Debug builds only:
        /// POLYFILL_DEBUG_OFF holds comma separated ids (declared, isolation, native, bulk, shape, result,
        /// reflect, folded, chemtile, sweep, jit).
        /// </summary>
        internal static bool DebugOff(string id)
        {
#if DEBUG
            string list = Environment.GetEnvironmentVariable("POLYFILL_DEBUG_OFF");
            if (string.IsNullOrEmpty(list)) return false;
            foreach (string one in list.Split(','))
                if (string.Equals(one.Trim(), id, StringComparison.OrdinalIgnoreCase))
                {
                    Log?.Warning($"[debug] boot layer '{id}' left out (POLYFILL_DEBUG_OFF).");
                    return true;
                }
#endif
            return false;
        }

        /// <summary>
        /// Carry out an undo the player asked for from inside the game, and repair nothing this launch.
        /// </summary>
        /// <remarks>
        /// The in-game command cannot do it itself - the assemblies are loaded and Windows will not let
        /// them be replaced - so it leaves a marker and this picks it up in the one window where the files
        /// are free. Nothing is repaired afterwards on the same launch, or the undo would be undone
        /// immediately and the player would see no change at all.
        /// </remarks>
        private static bool RestoreIfAsked()
        {
            string marker = Core.InteropAugmentor.PendingMarker(
                MelonLoader.Utils.MelonEnvironment.UserDataDirectory);
            if (!File.Exists(marker)) return false;

            try { File.Delete(marker); } catch { }

            string interop = Core.InteropIndex.LocateDirectory();
            int restored = interop == null ? 0 : Core.InteropAugmentor.Restore(interop, Say);

            // Nothing the stamp records is true after this: the assemblies it describes are gone and the
            // ones in their place are MelonLoader's own again.
            Core.StampFile.Clear();

            Log.Msg(restored == 0
                ? "restore was requested but nothing had been changed."
                : $"{restored} assembly/assemblies restored as requested. Nothing was repaired this launch - "
                  + "switch Polyfill off in MelonPreferences if you want it to stay that way.");
            return true;
        }

        /// <summary>
        /// Read the switches. MelonPreferences.Load() runs before plugins, so a saved value is already in
        /// memory and a category created here picks it up.
        /// </summary>
        private static void ReadPreferences()
        {
            try
            {
                var category = MelonPreferences.GetCategory("Polyfill")
                               ?? MelonPreferences.CreateCategory("Polyfill");

                Enabled = (category.GetEntry<bool>("Enabled")
                           ?? category.CreateEntry("Enabled", true, "Repair old mods",
                               "Put names an older Schedule I had back into the game, so mods built against "
                               + "it keep working. Off means nothing is read and nothing is changed.")).Value;

                DryRun = (category.GetEntry<bool>("DryRun")
                          ?? category.CreateEntry("DryRun", false, "Report only, repair nothing",
                              "Work out what is missing and write the report, but leave the game untouched. "
                              + "Type `polyfill` in the console to read it.")).Value;

                HelpHarmonyFind = (category.GetEntry<bool>("HelpHarmonyFind")
                                   ?? category.CreateEntry("HelpHarmonyFind", true,
                                       "Point old patches at the right method",
                                       "Lets a mod's patch find a method whose type this game renamed. Off "
                                       + "if a mod misbehaves and you want to rule this out; the repairs "
                                       + "themselves are unaffected.")).Value;

                KeepTieredCompilation = (category.GetEntry<bool>("KeepTieredCompilation")
                                         ?? category.CreateEntry("KeepTieredCompilation", false,
                                             "Keep .NET tiered compilation",
                                             "Off: Polyfill turns tiered compilation off in MelonLoader's "
                                             + "runtimeconfig, which stops a random crash at game start "
                                             + "(MelonLoader#1241). On: the file is left as it is.")).Value;
            }
            catch (Exception e)
            {
                Enabled = true; DryRun = false; HelpHarmonyFind = true; KeepTieredCompilation = false;
                Log?.Warning("[boot] MelonPreferences could not be read, using defaults: " + e.Message);
            }
        }
    }
}

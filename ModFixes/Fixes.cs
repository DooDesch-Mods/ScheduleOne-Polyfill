using MelonLoader;

namespace Polyfill.ModFixes
{
    /// <summary>
    /// Runs the mod fixes, and says what it ran.
    /// </summary>
    /// <remarks>
    /// On by default and never silent. A player is not asked to opt in, because a player does not know
    /// their mod is broken - the whole reason the mod is broken is that nothing told them. But nothing
    /// happens here that they cannot see in the log, list with `polyfillfixes`, and switch back off.
    /// </remarks>
    internal static class Fixes
    {
        /// <summary>
        /// Findings a fix repaired after the report was written, as "&lt;mod assembly&gt;|&lt;symbol&gt;".
        /// </summary>
        /// <remarks>
        /// The report is made while the game loads and these fixes run once the world exists, so a finding
        /// one of them repaired is still recorded as unrepaired. <see cref="Report.Reconcile"/> corrects
        /// that from here.
        ///
        /// The symbol is the OLD one - what the finding names - and not what the patch ended up on. For a
        /// method that only grew an argument the two read the same; for one that moved to another type they
        /// do not, and matching on the new name would find no row to correct.
        ///
        /// Here rather than on one fix because more than one fix now records into it, and a second private
        /// copy is how the two would drift apart.
        /// </remarks>
        internal static readonly HashSet<string> Repaired = new(StringComparer.Ordinal);

        /// <summary>
        /// Clones a fix repaired after the report was written: "&lt;mod assembly&gt;|&lt;site&gt;", and
        /// the sentence the finding gets.
        /// </summary>
        /// <remarks>
        /// A second list because the key is a different thing. A patch is identified by the method it
        /// sits on, which is the finding's symbol. A cloned piece of interface is identified by where in
        /// the mod it is made, which is the finding's site - its symbol is the game app it borrowed, and
        /// two mods borrow the same one.
        ///
        /// The sentence comes with it because it names the fix, and the report has no other way to learn
        /// which one acted.
        /// </remarks>
        internal static readonly Dictionary<string, string> RepairedAt = new(StringComparer.Ordinal);

        internal sealed class Outcome
        {
            internal Fix Fix;
            internal string Mod;          // the version actually installed, or null when the mod is absent
            internal string State;        // applied | armed | off | not installed | wrong version | did nothing
        }

        internal static readonly List<Outcome> Results = new();

        // The lookup goes first: it is the one that widens where a name is searched for, and the rename
        // pass below it should only ever have to deal with what is genuinely called something else now.
        private static readonly List<Fix> All = new()
        {
            new S1MapiPrefabLookup(),
            new S1MapiClonedDoors(),
            new S1MapiPrefabs(),
            new S1MapiInstancedTrees(),
            new S1MapiClearSparesNetworked(),
            new OverTheCounterNetworkLib(),
            new OverTheCounterDrifterPrefab(),
            new OverTheCounterSpawnedIdentity(),
            new OverTheCounterAdoptsOnlyClones(),
            new OverTheCounterButtonCodes(),
            new OverTheCounterClipboard(),
            new OverTheCounterStalePanel(),
            new OverTheCounterSmartFill(),
            new OverTheCounterHandover(),
            new MeetPointsLobbyChat(),
            new SmartEmployeesLobbyChat(),
            new MoreRealisticSleepingPhoneFonts(),
            new DeepPocketsEarlyBroadcast(),
            new MulesPrefsReloadOnAWorker(),
            new SupplierMeetingNeverStarts(),
            new OverTheCounterSupplierMeetup(),
            new PhoneAppIconWithoutFile(),
            new S1ApiPortraitFraming(),
            new S1ApiCustomCustomersSave(),
            new S1ApiDealerRestore(),
            new OverTheCounterMugshots(),
            new ChemicalPlantListingPoster(),
            new CashStackLimitSlotRefresh(),
            new ThmButtonCodes(),
            new BiggerTreesScale(),
            new GraphicsModSunToggle(),
            new ScheduleActionsSurviveDeath(),
            new MoreFootPatrolsOfficerPool(),
            new GuiDrawTexture(),
            new BorrowedAppLayout(),
            new NpcInteract360TalkAngle(),
            new EmptyDeadDropSearch(),
            new AmountChangedAfterOverride(),
            new ProduceMoreDryingRack(),
            new AutoRestockOscarLookup(),
            new AutoRestockMenuInitialize(),
            new AdvancedDealingSelectorTitle(),
            new MoreEmployeeAssignmentsWrappedRoutes(),
            new CurfewPlusOfficerClones(),
            new InstantDeliverySupplierSearch(),
            new TimeNeverStopsSleep(),
            new TrackerFixKeepsSavedTracking(),
            new Section97DealPopup(),
            new SavesPlusButtonLabels(),
            new SkillTreeTextMeshPro(),
            new StreetVendPrompts(),
            new InteractionDefaultMessage(),
            new UntitledQuestLookup(),
            new VisualAssetsSweepSurvivesSceneChange(),
            new GenericDialoguePerNpc(),
            new ConsumeDoneEvent(),
            new LocalizedTextOverrides(),
            new NpcNameOverrides(),
            new WeatherLostEnclosures(),
            new WeatherEmptyZones(),
            new PostOfficeLostSave(),
            new SpeedControlUpdatesById(),
            new ClonedAvatarAttachments(),
            new DaffysHillsRoadLink(),
            new DaffysHillsCabinProperty(),
            new MoonRocksRagdollGravity(),
            new MoonRocksClonesNoPhone(),
            new MoonRocksTouristWardrobe(),
            new MoonRocksMaxHealth(),
            new MoonRocksHeavyFlinch(),
            new HarderWorkingEmployeesSleep(),
            new HarderWorkingEmployeesStutter(),
            new HarderWorkingEmployeesChemistStandstill(),

            // Last, and that is not cosmetic: these read what other mods have patched, so they have to run
            // after every one of them has had its turn.
            new StorageMenuClosedEvent(),
            new PatchesOnGrownOverloads(),
            new PatchesOnSplitMethods(),
            new PatchesOnNarrowedOverloads(),
            new PatchesOnResultTurnedArgument(),
            new SplitScreenPatches(),
            new PatchesOnReplacedMethods(),
            new PatchesOnInputPrompts(),
            new PlayerLoadRelay(),
            new AvatarSettingsBridge(),
            new PatchesOnDroppedArguments(),
            new PatchesOnFoldedCode(),
        };

        private static MelonPreferences_Entry<string> _disabled;

        /// <summary>The fixes that have to be installed before other mods start. See Fix.Early.</summary>
        internal static void RunEarly(MelonLogger.Instance log) => Run(log, early: true);

        internal static void Run(MelonLogger.Instance log) => Run(log, early: false);

        private static void Run(MelonLogger.Instance log, bool early)
        {
            ReadPreference();
            string game = GameVersion();

            foreach (var fix in All)
            {
                if (fix.Early != early) continue;

                var outcome = new Outcome { Fix = fix, Mod = InstalledVersion(fix.Mod) };
                Results.Add(outcome);

                if (outcome.Mod == null) { outcome.State = "not installed"; continue; }

                if (fix.RangeProblem != null)
                {
                    outcome.State = "broken: " + fix.RangeProblem;
                    log.Error($"[fix] {fix.Id}: {fix.RangeProblem}. It will not run. This is a bug in "
                            + "Polyfill, not in your setup.");
                    continue;
                }

                if (IsOff(fix.Id)) { outcome.State = "off"; continue; }

                if (!fix.AppliesTo(outcome.Mod, game))
                {
                    outcome.State = "wrong version";

                    // A fix that no longer applies BECAUSE THE GAME MOVED ON is not the same as one for a
                    // mod you do not have, and it is the more useful of the two: after an update, the fixes
                    // that fell out of their window are the work list. Silence here is how a mod quietly
                    // stops being repaired and nobody finds out for a month.
                    if (fix.GameIsNewerThanKnown(game))
                    {
                        outcome.State = "needs checking on " + game;
                        log.Warning($"[fix] {fix.Id} was written for {fix.ForGame.Describe()} and this game is "
                                  + $"{game}, so it did not run. {fix.StandsDownBecause ?? fix.What} "
                                  + $"({fix.Mod} {outcome.Mod} is installed.)");
                    }
                    continue;
                }

                if (fix.NeedsAScreen && Contract.Headless.Yes(out string headless))
                {
                    outcome.State = "not needed without a screen";
                    log.Msg($"[fix] {fix.Id} did not run: {headless}, and this repair only changes what a "
                          + $"player sees. {fix.What}");
                    continue;
                }

                if (string.Equals(fix.Id, CrashGuard.Blamed(log), StringComparison.OrdinalIgnoreCase))
                {
                    outcome.State = "skipped after a crash";
                    continue;
                }

                bool did;
                CrashGuard.Entering(fix.Id, log);
                try { did = fix.Apply(log); }
                catch (Exception e)
                {
                    outcome.State = "failed: " + e.Message;
                    log.Warning($"[fix] {fix.Id} failed and changed nothing: {e.Message}");
                    continue;
                }
                finally { CrashGuard.Left(log); }

                outcome.State = !did ? "did nothing" : fix.Armed ? "armed" : "applied";
                if (did && fix.Armed) log.Msg($"[fix] {fix.Id} is armed and acts when needed: {fix.What}");
                else if (did) log.Msg($"[fix] {fix.Id}: {fix.What}");
            }
        }

        /// <summary>
        /// An armed fix changed something for the first time: it now reports "applied", and the report
        /// learns that its mod was repaired.
        /// </summary>
        /// <remarks>
        /// The reconcile already ran on the first frame of the world, before the guard could act, so it
        /// is asked again from here. Only the first act of a fix gets here; later ones find the state
        /// already applied and cost a loop.
        /// </remarks>
        internal static void Acted(string id, MelonLogger.Instance log)
        {
            bool changed = false;
            foreach (var outcome in Results)
            {
                if (!string.Equals(outcome.Fix.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                if (outcome.State != "armed") continue;
                outcome.State = "applied";
                changed = true;
            }
            if (!changed) return;

            log?.Msg($"[fix] {id} acted in this run, so it counts as applied.");
            try { Report.Reconcile.After(log); }
            catch (Exception e)
            {
                log?.Warning($"[fix] {id} acted and the report could not be told ({e.GetType().Name}: "
                           + $"{e.Message}), so it does not list the mod as repaired by it.");
            }
        }

        /// <summary>
        /// Correct what a fix reported, once work it could only start has finished.
        /// </summary>
        /// <remarks>
        /// A fix that arms a coroutine or a patch cannot know at Apply time whether it will change anything,
        /// and "applied" is read by the player in `polyfillfixes` and by whoever gets the export. Leaving it
        /// at "applied" when the deferred half turned out to have nothing to do is the same lie as reporting
        /// a repair that did not happen.
        /// </remarks>
        internal static void Record(string id, string state)
        {
            foreach (var outcome in Results)
                if (string.Equals(outcome.Fix.Id, id, StringComparison.OrdinalIgnoreCase)) outcome.State = state;
        }

        /// <summary>
        /// What version of that mod is installed, or null when it is not.
        /// </summary>
        /// <remarks>
        /// Both shapes count, because both break the same way. A mod registers itself with MelonLoader and
        /// has a MelonInfo version. A library in UserLibs does not register at all - S1MAPI is one, and it
        /// is the thing carrying the stale prefab table - so it is found as a loaded assembly instead. The
        /// suffixed file name is checked too: S1MAPI ships as S1MAPI_Il2Cpp.dll.
        /// </remarks>
        private static string InstalledVersion(string name)
        {
            // A fix for no mod in particular. Every other one repairs a named mod and must stand down when
            // that mod is absent; this kind repairs whatever asked for a signature the game changed, and
            // asking "is * installed" would switch it off on every machine.
            if (name == "*") return "*";

            try
            {
                foreach (var melon in MelonBase.RegisteredMelons)
                    if (melon?.Info != null
                        && string.Equals(melon.Info.Name, name, StringComparison.OrdinalIgnoreCase))
                        return melon.Info.Version ?? "";
            }
            catch { }

            try
            {
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string simple = assembly.GetName()?.Name;
                    if (simple == null) continue;
                    if (!string.Equals(simple, name, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(simple, name + "_Il2Cpp", StringComparison.OrdinalIgnoreCase))
                        continue;
                    return assembly.GetName().Version?.ToString() ?? "";
                }
            }
            catch { }
            return null;
        }

        private static string GameVersion()
        {
            try { return UnityEngine.Application.version; } catch { return ""; }
        }

        internal static bool IsOff(string id)
        {
            string list = _disabled?.Value;
            if (string.IsNullOrEmpty(list)) return false;
            foreach (string one in list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                if (string.Equals(one.Trim(), id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Switch one on or off. Takes effect on the next launch - a fix has already run.</summary>
        internal static void Set(string id, bool on)
        {
            ReadPreference();
            var kept = new List<string>();
            string list = _disabled.Value ?? "";
            foreach (string one in list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = one.Trim();
                if (trimmed.Length > 0 && !string.Equals(trimmed, id, StringComparison.OrdinalIgnoreCase))
                    kept.Add(trimmed);
            }
            if (!on) kept.Add(id);

            _disabled.Value = string.Join(",", kept);
            try { MelonPreferences.Save(); } catch { }
        }

        internal static bool Known(string id)
        {
            foreach (var fix in All)
                if (string.Equals(fix.Id, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void ReadPreference()
        {
            if (_disabled != null) return;
            try
            {
                var category = MelonPreferences.GetCategory("Polyfill")
                               ?? MelonPreferences.CreateCategory("Polyfill");
                _disabled = category.GetEntry<string>("DisabledFixes")
                            ?? category.CreateEntry("DisabledFixes", "", "Mod fixes to leave alone",
                                "Comma separated ids of per-mod fixes that should not run. "
                                + "Type `polyfillfixes` in the console to see the ids.");
            }
            catch { }
        }
    }
}

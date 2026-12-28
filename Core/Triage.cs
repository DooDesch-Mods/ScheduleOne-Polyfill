using MelonLoader;
using Mono.Cecil;
using Polyfill.Boot;
using Polyfill.Contract;

namespace Polyfill.Core
{
    /// <summary>
    /// Ask every installed mod what it expects, and check it against what this installation has.
    /// </summary>
    /// <remarks>
    /// The whole of this phase, and the thing that decides what the next one is worth building.
    ///
    /// The key point is that a mod's metadata already names everything it wants. Cecil reads the type and
    /// member references straight out of the file, so there is no need to know which game version the mod
    /// was built against, and no archive has to exist for this to work. An unresolved name plus a live index
    /// is enough to say what is missing - and often enough to say what it became.
    ///
    /// Nothing here writes, loads or patches anything. Every mod is loaded afterwards exactly as MelonLoader
    /// would have loaded it.
    /// </remarks>
    internal static class Triage
    {
        internal static List<ModReport> Reports { get; private set; } = new();

        /// <summary>Repairs the analysis found, collected across every mod: one game, one set of forwarders.</summary>
        private static readonly List<InteropAugmentor.TypeForward> _forwards = new();
        private static readonly List<InteropAugmentor.MemberForward> _members = new();
        private static readonly List<InteropAugmentor.ParameterRename> _renames = new();

        /// <summary>
        /// Put the found repairs into the interop assemblies.
        /// </summary>
        /// <remarks>
        /// Deduplicated first: two mods built against the same old version ask for the same missing name, and
        /// the forwarder belongs in the game once, not once per mod.
        /// </remarks>
        private static Dictionary<string, string> Repair(string interopDirectory, InteropOriginals originals,
                                                        Contract.ILog log)
        {
            var nothing = new Dictionary<string, string>(StringComparer.Ordinal);
            if (_forwards.Count == 0 && _members.Count == 0 && _renames.Count == 0) return nothing;
            if (Boot.Plugin.DryRun)
            {
                log.Msg($"[inject] DryRun: {_forwards.Count + _members.Count + _renames.Count} repair(s) found and none applied. "
                      + "Turn DryRun off in MelonPreferences to let them through.");
                return nothing;
            }

            // Keyed by the repair's own identity, which includes the parameter count. Without it Foo(int)
            // and Foo(int, int) are one key: the second is dropped as a duplicate, the mod that wanted it
            // stays broken, and its report says "adaptable" because a candidate was found for the name.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var uniqueTypes = new List<InteropAugmentor.TypeForward>();
            foreach (var forward in _forwards)
                if (seen.Add(forward.Key)) uniqueTypes.Add(forward);

            var uniqueMembers = new List<InteropAugmentor.MemberForward>();
            foreach (var member in _members)
                if (seen.Add(member.Key)) uniqueMembers.Add(member);

            var uniqueRenames = new List<InteropAugmentor.ParameterRename>();
            foreach (var rename in _renames)
                if (seen.Add(rename.Key)) uniqueRenames.Add(rename);

            var result = InteropAugmentor.Apply(interopDirectory, uniqueTypes, uniqueMembers, uniqueRenames,
                                                originals, log);
            foreach (string applied in result.Applied) log.Msg("[inject]   " + applied);
            foreach (string refused in result.Refused) log.Warning("[inject]   refused: " + refused);

            // Written even when nothing was: the stamp is the list of assemblies Polyfill has touched, and
            // an empty list is the correct answer after a launch that touched none.
            StampFile.Write(originals.Generator.Digest(), result.Stamped);
            return result.Outcomes;
        }

        /// <summary>
        /// Carry what the injector decided back onto the findings it decided about.
        /// </summary>
        /// <remarks>
        /// The report used to be written BEFORE the repair ran, so it could only say what was found. A
        /// refused repair reached the log and nothing else - which made "Polyfill had a candidate and did
        /// not trust it" invisible in the one file a player is ever asked to send.
        /// </remarks>
        private static void RecordOutcomes(List<ModReport> reports, Dictionary<string, string> outcomes)
        {
            if (outcomes.Count == 0) return;
            foreach (var report in reports)
                foreach (var finding in report.Findings)
                {
                    if (finding.RepairKey == null) continue;
                    if (!outcomes.TryGetValue(finding.RepairKey, out string outcome)) continue;

                    int colon = outcome.IndexOf(':');
                    finding.Outcome = colon < 0 ? outcome : outcome.Substring(0, colon);
                    finding.OutcomeDetail = colon < 0 ? "" : outcome.Substring(colon + 1);
                }
        }

        internal static void Run(List<ModCandidate> candidates, Contract.ILog log)
        {
            string interopDirectory = InteropIndex.LocateDirectory();
            if (interopDirectory == null)
            {
                log.Warning("[triage] the generated interop assemblies could not be found; skipping analysis.");
                return;
            }

            _forwards.Clear();
            _members.Clear();
            _renames.Clear();
            var reports = new List<ModReport>(candidates.Count);
            int assemblyCount;

            // First, and before the index exists: which file is the untouched original of each assembly.
            // The analysis has to read that file or a repair applied last launch reads as "nothing was
            // missing"; the injector has to write from the same one or the two disagree. Under DryRun and
            // with the window already shut, the decisions are still made and nothing on disk is touched.
            bool mayAct = !Boot.Plugin.DryRun && !Boot.Diagnostics.InteropAlreadyLoaded;
            var originals = InteropOriginals.Take(interopDirectory, mayAct, log);

            // Said once, and not as a warning: nothing is wrong on a build nobody has read yet. Everything
            // that can be checked against the player's own game still runs.
            string horizon = Bridges.Registry.PastTheHorizon(GameVersionSource.Current);
            if (horizon != null) log.Msg("[bridge] " + horizon);

            // Scoped, and the scope matters: Cecil's assembly resolver opens every assembly it resolves
            // WITHOUT reading it into memory first, and keeps the handle until it is disposed. Repairing
            // inside this block fails with "the file is being used by another process" - and the process is
            // this one.
            using (var index = new InteropIndex(interopDirectory, originals, LibraryDirectories(),
                                               SearchDirectories()))
            {
                foreach (var candidate in candidates)
                {
                    var report = Analyse(candidate, index, log);
                    if (report != null) reports.Add(report);
                }
                assemblyCount = index.AssemblyCount;
            }

            Reports = reports;

            // The few repairs no check can ask for, because the mods that need them reach the member by
            // reflection. See Bridge.Unprompted for why that is not the default.
            SeedUnprompted(log);

            // Repair first, THEN write. The report is the answer to "what did Polyfill do about my mod",
            // and written the other way round it could only ever answer "what did it find".
            var outcomes = Repair(interopDirectory, originals, log);
            RecordOutcomes(reports, outcomes);
            Report.Write(reports, interopDirectory, assemblyCount, new List<string>());
            Summarise(reports, log);
        }

        /// <summary>Installed libraries - checked as well as searched. S1API lives here.</summary>
        private static IEnumerable<string> LibraryDirectories()
        {
            yield return MelonLoader.Utils.MelonEnvironment.ModsDirectory;
            yield return MelonLoader.Utils.MelonEnvironment.UserLibsDirectory;
        }

        /// <summary>Searched so references resolve, but never checked: MelonLoader's own ABI is stable and
        /// is its business, not ours.</summary>
        private static IEnumerable<string> SearchDirectories()
        {
            yield return MelonLoader.Utils.MelonEnvironment.PluginsDirectory;
            yield return MelonLoader.Utils.MelonEnvironment.OurRuntimeDirectory;
        }

        /// <summary>
        /// Write down which namespaces belong to this mod, so an exception can be traced back to it.
        /// </summary>
        /// <remarks>
        /// Root segment only - "BreedToSeed" rather than "BreedToSeed.Genetics.Tent" - because a stack frame
        /// names a type and the cheapest reliable question to ask of it is which mod's root it starts with.
        ///
        /// THREE GUARDS, and all three matter. A namespace shorter than four characters is dropped: "UI"
        /// or "App" would claim frames from half the mods installed. A type with no namespace at all
        /// contributes nothing rather than an empty string, which would match every frame ever logged.
        ///
        /// AND A MOD DOES NOT OWN THE FRAMEWORK. Every assembly built by a modern Roslyn declares its own
        /// copies of compiler plumbing - System.Runtime.CompilerServices.NullableAttribute,
        /// Microsoft.CodeAnalysis.EmbeddedAttribute - so the root walk handed almost every mod on the
        /// machine the namespaces `System` and `Microsoft`. The list read
        /// "AllYourClientsWillOrder,Microsoft,System", and every mod's read the same.
        ///
        /// That is not a cosmetic error in a list. The watcher blames the first mod whose root a stack
        /// frame starts with, so `System.Collections.Generic.Dictionary`2.TryInsert` matched `System.` and
        /// was booked against whichever mod came first - and then published, under that author's name, on
        /// a public listing. The author of Organized Crime found three such errors on his page, none of
        /// them with a frame of his on it, and his own logs clean. He was right to doubt they were his.
        /// </remarks>
        private static void CollectNamespaces(ModuleDefinition module, ModReport report)
        {
            var roots = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach (var type in module.Types)
                {
                    string space = type.Namespace;
                    if (string.IsNullOrEmpty(space)) continue;

                    int dot = space.IndexOf('.');
                    string root = dot > 0 ? space.Substring(0, dot) : space;
                    if (root.Length < 4) continue;
                    if (Foreign(root)) continue;
                    roots.Add(root);
                }
            }
            catch { }                                    // a namespace list is a nicety, never a reason to fail

            foreach (string root in roots) report.Namespaces.Add(root);
            report.Namespaces.Sort(StringComparer.Ordinal);
        }

        /// <summary>Roots that belong to the runtime, the engine or the loader, never to a mod.</summary>
        /// <remarks>
        /// Named rather than guessed at by shape. A rule like "drop anything a second mod also claims"
        /// would drop a genuinely shared library root the day two mods ship it, and a mod that owns
        /// nothing left is reported as unattributable - which is the right failure and a bad default.
        ///
        /// The cost of a name missing from this list is a frame booked against the wrong mod; the cost of
        /// one wrongly ON it is silence about a real crash. Both are bad, so it holds only the roots no
        /// mod can own: the BCL, the compiler's own plumbing, Unity, the interop assemblies, the loader
        /// and the patcher.
        /// </remarks>
        private static bool Foreign(string root)
        {
            if (root.StartsWith("Il2Cpp", StringComparison.Ordinal)) return true;

            switch (root)
            {
                case "System":
                case "Microsoft":
                case "Windows":
                case "Internal":
                case "Unity":
                case "UnityEngine":
                case "UnityEditor":
                case "Mono":
                case "MelonLoader":
                case "HarmonyLib":
                case "MonoMod":
                case "Newtonsoft":
                case "JetBrains":
                case "NUnit":
                    return true;
                default:
                    return false;
            }
        }

        private static ModReport Analyse(ModCandidate candidate, InteropIndex index, Contract.ILog log)
        {
            var report = new ModReport
            {
                Path = candidate.Path,
                AssemblyName = candidate.AssemblyName,
                Name = candidate.MelonName,
                Version = candidate.MelonVersion,
                Author = candidate.MelonAuthor,
            };

            try
            {
                using var module = ModuleDefinition.ReadModule(candidate.Path, new ReaderParameters
                {
                    InMemory = true,                       // the player's file is never locked
                    ReadingMode = ReadingMode.Deferred,
                    AssemblyResolver = index.Resolver,
                });

                CollectNamespaces(module, report);

                var repaired = new Dictionary<string, TypeDefinition>(StringComparer.Ordinal);
                var standIns = new Dictionary<string, InteropAugmentor.TypeForward>(StringComparer.Ordinal);
                var missingTypes = CheckTypes(module, index, report, repaired, standIns);

                // A mod built for both branches names Mono members in code it never runs here. See
                // Core/MonoOnlyCode for why only whole methods count.
                HashSet<string> monoOnly;
                try { monoOnly = MonoOnlyCode.References(module); }
                catch (Exception e)
                {
                    // Every reference is checked as before; this only costs the mod its exemptions.
                    log.Warning($"[triage] {candidate.Display}: which code runs only on Mono could not be "
                              + $"worked out ({e.GetType().Name}: {e.Message}); checking every reference");
                    monoOnly = new HashSet<string>(StringComparer.Ordinal);
                }
                var skipped = new List<string>();
                CheckMembers(module, index, report, missingTypes, repaired, standIns, monoOnly, skipped);
                if (skipped.Count > 0)
                    log.Msg($"[triage] {candidate.Display}: {skipped.Count} game reference(s) only in code it "
                          + "runs on Mono, not checked: " + string.Join(", ", skipped.Take(5))
                          + (skipped.Count > 5 ? ", ..." : ""));
                var notChecked = new List<string>();
                HarmonyTargets.Check(module, index, report, notChecked);
                if (notChecked.Count > 0)
                    log.Msg($"[triage] {candidate.Display}: {notChecked.Count} [HarmonyPatch] target(s) "
                          + "not checked: " + string.Join(", ", notChecked.Take(5))
                          + (notChecked.Count > 5 ? ", ..." : ""));

                // Last, and it repairs nothing: a mod can pass every check above and still be
                // broken by the shape of a prefab it clones. See Core/ShapeCoupling.
                ShapeCoupling.Check(module, report, log);
            }
            catch (Exception e)
            {
                report.Findings.Add(new Finding
                {
                    Kind = "read",
                    Symbol = Path.GetFileName(candidate.Path),
                    Reason = "could not be read: " + e.Message,
                });
                log.Warning($"[triage] {candidate.Display} could not be analysed: {e.Message}");
            }
            return report;
        }

        /// <summary>The bridge's answer list, in the shape the emitter takes. Null when there is none.</summary>
        private static List<FacadeTypes.Member> Answers(Bridges.TypeRename renamed)
        {
            if (renamed?.Answers == null) return null;

            var members = new List<FacadeTypes.Member>();
            foreach (var answer in renamed.Answers)
                members.Add(new FacadeTypes.Member
                {
                    Name = answer.Name, Returns = answer.Returns, Takes = answer.Takes,
                    Emit = answer.Emit,
                });
            return members;
        }

        /// <summary>Every game type the mod names, and whether it is still there.</summary>
        private static HashSet<string> CheckTypes(ModuleDefinition module, InteropIndex index, ModReport report,
                                                  Dictionary<string, TypeDefinition> repaired,
                                                  Dictionary<string, InteropAugmentor.TypeForward> standIns)
        {
            var missing = new HashSet<string>(StringComparer.Ordinal);

            foreach (var reference in module.GetTypeReferences())
            {
                string scope = reference.Scope?.Name;
                if (!index.IsTracked(scope)) continue;
                report.TypeRefs++;

                if (Resolve(reference, index) != null) continue;
                missing.Add(reference.FullName);

                string hint = "", reason = "type no longer exists in " + scope;
                string repairKey = null;
                TypeDefinition became = null;

                // A TYPE A RULE CREATES IS NOT MISSING. A member whose type the game deleted needs the type
                // back before the member can name it, so a few emitters make one - and nothing here knew,
                // so the report said "type no longer exists" about a name the running game had, and the
                // mod read as blocked over it. The finding carries that rule's key, so it says applied when
                // the member was emitted and refused when it was not, which is when the type is and is not
                // there.
                var creator = Bridges.Registry.Creator(scope, reference.FullName);
                if (creator != null)
                {
                    // Naming the type is reason enough to make it. A mod that only PATCHES the member holds
                    // the type in its patch signature and calls nothing, and without the type that patch
                    // class does not compile, so it never registers.
                    Collect(new InteropAugmentor.MemberForward
                    {
                        InAssembly = creator.Assembly,
                        DeclaringType = creator.DeclaringType,
                        OldName = creator.OldName,
                        NewName = null,
                        ParameterCount = creator.ParameterCount,
                        ParameterTypes = creator.ParameterTypes,
                        Rule = "curated",
                    });

                    report.Findings.Add(new Finding
                    {
                        Kind = (index.Kind(scope) == "game" ? "" : "library-") + "type",
                        Scope = scope, Symbol = reference.FullName,
                        Reason = $"type no longer exists in {scope}, and nothing replaced it",
                        Hint = "an empty stand-in, made by the rule for "
                             + creator.DeclaringType + "::" + creator.OldName + ": " + creator.Because,
                        RepairKey = Key(creator),
                    });
                    continue;
                }

                // A person naming the pair outranks a name that merely matches, for the same reason a
                // bridge outranks a spelling rule on a member: one of the two was read out of both builds.
                var renamed = Bridges.Registry.FindType(scope, reference.FullName);
                if (renamed != null)
                {
                    became = index.FindType(scope, renamed.NewFullName);
                    if (became != null) hint = "hand-written rule: " + renamed.Because;
                    else reason = $"type no longer exists in {scope}, and {renamed.NewFullName} - what it "
                                + "became in 0.4.6 - is not on this build either";
                }

                if (became == null && renamed == null)
                {
                    var elsewhere = index.BySimpleName(reference.Name);
                    if (elsewhere.Count == 1)
                    {
                        became = elsewhere[0];
                        hint = became.FullName + " in " + became.Module.Assembly.Name.Name;
                        reason = "type moved";
                    }
                    else if (elsewhere.Count > 1)
                    {
                        reason = $"type no longer exists in {scope}; {elsewhere.Count} types share the name "
                               + $"{reference.Name}, so which one it became is not decidable here";
                    }
                }

                if (became != null)
                {
                    // The type is not missing after this - it is standing in for the new one. Remembering
                    // WHICH is the whole reason the members on it can be checked at all; see CheckMembers.
                    repaired[reference.FullName] = became;

                    var forward = new InteropAugmentor.TypeForward
                    {
                        InAssembly = scope,
                        Namespace = reference.Namespace,
                        Name = reference.Name,
                        NestedIn = Root(reference.DeclaringType)?.FullName,
                        TargetAssembly = became.Module.Assembly.Name.Name,
                        TargetFullName = became.FullName,
                        ByNativeClass = renamed?.ByNativeClass ?? false,
                        Answers = Answers(renamed),
                    };
                    _forwards.Add(forward);
                    repairKey = forward.Key;
                    if (forward.ByNativeClass) standIns[reference.FullName] = forward;
                }

                // A type nothing can stand in for, whose only use a named fix takes out. Said as a hint
                // and not an outcome, like the member form: this knows a fix EXISTS, not that it ran.
                bool coveredType = false;
                if (string.IsNullOrEmpty(hint))
                {
                    var covered = CoveredElsewhere.ForType(reference.FullName);
                    if (covered != null)
                    {
                        hint = "covered by the fix " + covered.FixId + ": " + covered.Because;
                        coveredType = true;
                    }
                }

                report.Findings.Add(new Finding
                {
                    Kind = (index.Kind(scope) == "game" ? "" : "library-") + "type",
                    Scope = scope, Symbol = reference.FullName,
                    Reason = reason, Hint = hint, RepairKey = repairKey, Covered = coveredType,
                });
            }
            return missing;
        }

        /// <summary>Every game member the mod calls or reads, and whether it is still there.</summary>
        private static void CheckMembers(ModuleDefinition module, InteropIndex index, ModReport report,
                                         HashSet<string> missingTypes,
                                         Dictionary<string, TypeDefinition> repaired,
                                         Dictionary<string, InteropAugmentor.TypeForward> standIns,
                                         HashSet<string> monoOnly, List<string> skipped)
        {
            foreach (var reference in module.GetMemberReferences())
            {
                // `.ctor`, Get, Set and Address on a multi-dimensional array (`Vector3[,]`) are made by the
                // runtime for every array type and never declared on the element type. Root() below strips
                // the array, so without this they were checked against Vector3 and reported missing.
                if (reference.DeclaringType is ArrayType) continue;

                var declaringReference = Root(reference.DeclaringType);
                string scope = declaringReference?.Scope?.Name;
                if (!index.IsTracked(scope)) continue;
                report.MemberRefs++;

                // Never compiled on this branch, so never missing on it - and never worth a repair.
                if (monoOnly.Contains(reference.FullName)) { skipped.Add(reference.FullName); continue; }

                var declaring = Resolve(declaringReference, index);

                // A TYPE THAT WAS REPAIRED IS NOT MISSING, and treating it as missing skipped every member
                // on it. Measured: Lithium's ATM patch registered once the type came back, then threw
                // eighteen thousand times in one session on ATMInterface.isOpen - which 0.4.6 calls IsOpen
                // and which nothing had ever looked for, because the check that would have found it
                // stopped at "the type it is on was reported already".
                //
                // The members are checked against what the type BECAME. What is emitted then lands on that
                // type, and the stand-in inherits it.
                if (declaring == null && declaringReference != null)
                    repaired.TryGetValue(declaringReference.FullName, out declaring);

                // A member of a type that is genuinely gone is not a second finding.
                if (declaring == null && declaringReference != null
                    && missingTypes.Contains(declaringReference.FullName)) continue;
                if (declaring == null) continue;

                // A STAND-IN AROUND A NATIVE CLASS INHERITS NOTHING, so the sentence above it does not hold
                // for one: what it carries is what its own rule declared, and the successor's members are
                // not reachable through it. Checking those members against the successor is wrong in both
                // directions - it calls a member missing that the stand-in answers, and it would let a
                // repair be emitted onto a type the mod never touches, which reports success and changes
                // nothing.
                if (declaringReference != null
                    && standIns.TryGetValue(declaringReference.FullName, out var standIn))
                {
                    CheckStandIn(reference, standIn, declaringReference.FullName,
                                 index.Kind(scope) == "game" ? "" : "library-", scope, report);
                    continue;
                }

                // A library break is a different repair from a game break - the game's missing names go back
                // into the interop assemblies, a library's cannot - so the two are never one finding kind.
                string prefix = index.Kind(scope) == "game" ? "" : "library-";
                if (reference is MethodReference method) CheckMethod(method, declaring, scope, prefix, report, index, repaired);
                else if (reference is FieldReference field) CheckField(field, declaring, scope, prefix, report, index);
            }
        }

        /// <summary>
        /// Does the stand-in carry this member, under the name the mod spells?
        /// </summary>
        /// <remarks>
        /// The declared answers are the whole surface. A stand-in around a native class derives from a
        /// generic closed over ITSELF, not from the type it stands in for, so it inherits none of the
        /// successor's members and none of its fields - and the report has to say that about a member the
        /// rule did not list, rather than let the member be checked against a type the mod cannot reach
        /// through this one.
        ///
        /// NO HINT AND NO REPAIR KEY on purpose. A candidate on the successor would be emitted onto the
        /// successor, where this mod would never see it.
        /// </remarks>
        private static void CheckStandIn(MemberReference wanted, InteropAugmentor.TypeForward standIn,
                                         string oldFullName, string kindPrefix, string scope,
                                         ModReport report)
        {
            if (wanted is MethodReference call)
            {
                foreach (var answer in standIn.Answers ?? new List<FacadeTypes.Member>())
                {
                    if (answer.Name != call.Name) continue;

                    var takes = answer.Takes ?? Array.Empty<string>();
                    if (call.Parameters.Count != takes.Length) continue;

                    bool same = true;
                    for (int i = 0; i < takes.Length && same; i++)
                        same = call.Parameters[i].ParameterType.FullName == takes[i];
                    if (same) return;                            // the stand-in answers this call
                }

                // A bridge may be written for the old name itself, and lands on the stand-in once that is made.
                var authored = kindPrefix.Length == 0
                    ? Bridges.Registry.Find(scope, oldFullName, call.Name, call.Parameters.Count, ParameterTypes(call))
                    : null;
                if (authored != null)
                {
                    report.Findings.Add(new Finding
                    {
                        Kind = "member", Scope = scope,
                        Symbol = oldFullName + "::" + call.Name + "(" + Shape(call) + ")",
                        Reason = "the type it was on is gone, and the class in its place carries what a rule puts there",
                        Hint = "hand-written rule: " + authored.Because,
                        RepairKey = Ask(authored),
                    });
                    return;
                }

                report.Findings.Add(new Finding
                {
                    Kind = kindPrefix + "member", Scope = scope,
                    Symbol = oldFullName + "::" + call.Name + "(" + Shape(call) + ")",
                    Reason = "the name is put back as a class around " + standIn.TargetFullName
                           + "'s native class, and that stand-in does not carry this member",
                });
                return;
            }

            report.Findings.Add(new Finding
            {
                Kind = kindPrefix + "field", Scope = scope,
                Symbol = oldFullName + "::" + wanted.Name,
                Reason = "the name is put back as a class around " + standIn.TargetFullName
                       + "'s native class, and a stand-in of that kind carries no fields",
            });
        }

        /// <summary>Asks for a bridge, under the bridge's own signature so one bridge has one key.</summary>
        private static string Ask(Bridges.Bridge bridge) => Collect(new InteropAugmentor.MemberForward
        {
            InAssembly = bridge.Assembly,
            DeclaringType = bridge.DeclaringType,
            OldName = bridge.OldName,
            NewName = null,
            ParameterCount = bridge.ParameterCount,
            ParameterTypes = bridge.ParameterTypes,
            Rule = "curated",
        });

        /// <summary>The parameter type list of a call, as the report spells one.</summary>
        private static string Shape(MethodReference call)
        {
            var parts = new List<string>(call.Parameters.Count);
            foreach (var parameter in call.Parameters) parts.Add(parameter.ParameterType.FullName);
            return string.Join(", ", parts);
        }

        /// <summary>Is that name on the live type at all? The history says what a build called something,
        /// this says whether THIS build has it - and only both together are a repair.</summary>
        private static bool Has(TypeDefinition type, string name)
        {
            foreach (var method in type.Methods) if (method.Name == name) return true;
            return false;
        }

        /// <summary>
        /// The type a member could be declared on: itself, then everything it inherits from.
        /// </summary>
        /// <remarks>
        /// A MEMBER ON A BASE TYPE IS NOT MISSING, and not walking here made Polyfill invent breakage. 0.4.6
        /// moved <c>ID</c>, <c>Name</c>, <c>Icon</c> and five more off <c>ItemDefinition</c> onto
        /// <c>Core.Items.Framework.BaseItemDefinition</c> - a base class in ANOTHER assembly. The CLR
        /// resolves a member reference by walking the hierarchy, so every one of those calls still works;
        /// only this analysis, which looked at the named type and stopped, said otherwise. Four mods in a
        /// single reported run were marked "blocked" for members that were never gone.
        ///
        /// The same shape repeats where the game factors a base out: <c>StationInterface&lt;T&gt;</c> took
        /// <c>_canvas</c> from every station screen in 0.4.6.
        ///
        /// Generic bases are unwrapped to the open type, which is where the members are declared -
        /// <c>PackagingStationCanvas : StationInterface&lt;PackagingStationCanvas&gt;</c> answers about
        /// <c>StationInterface`1</c>. The visited set is not paranoia about real hierarchies but about
        /// hand-edited metadata, which this reads without trusting.
        /// </remarks>
        private static IEnumerable<TypeDefinition> Chain(TypeDefinition type, InteropIndex index)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var current = type; current != null; )
            {
                if (!seen.Add(current.FullName)) yield break;
                yield return current;

                if (current.BaseType == null) yield break;
                current = Resolve(Root(current.BaseType), index);
            }
        }

        /// <summary>The base type that carries this member under this exact signature, or null.</summary>
        private static TypeDefinition Inherits(TypeDefinition declaring, MethodReference wanted,
                                               InteropIndex index)
        {
            bool first = true;
            foreach (var type in Chain(declaring, index))
            {
                if (first) { first = false; continue; }          // the type itself was already asked
                foreach (var method in type.Methods)
                    if (method.Name == wanted.Name && NameHeuristics.SameParameters(wanted, method))
                        return type;
            }
            return null;
        }

        /// <summary>What a base type has that looks like the member, phrased for the report, or null.</summary>
        private static string Nearby(TypeDefinition declaring, string name, InteropIndex index)
        {
            bool first = true;
            foreach (var type in Chain(declaring, index))
            {
                if (first) { first = false; continue; }

                foreach (var method in type.Methods)
                    if (method.Name == name)
                        return $"{type.Name} has {name} under different parameters";

                var hits = NameHeuristics.ForMethod(type, name, null);
                if (hits.Count == 1)
                    return $"{type.Name} has {hits[0].NewName}";
            }
            return null;
        }

        /// <summary>
        /// Would a forward to <paramref name="candidate"/> hand back a type the caller does not ask for?
        /// </summary>
        /// <remarks>
        /// The same type, a type Polyfill put back that became this one, or the same generic over such a type
        /// all resolve; anything else is a different signature. Generic parameters are left alone - their names
        /// are not comparable across the two sides.
        /// </remarks>
        private static bool ReturnsSomethingElse(TypeReference wanted, TypeReference candidate,
                                                 Dictionary<string, TypeDefinition> repaired)
        {
            if (wanted == null || candidate == null) return false;
            if (wanted.IsGenericParameter || candidate.IsGenericParameter) return false;
            if (string.Equals(wanted.FullName, candidate.FullName, StringComparison.Ordinal)) return false;
            if (repaired.TryGetValue(wanted.FullName, out var became)
                && string.Equals(became?.FullName, candidate.FullName, StringComparison.Ordinal)) return false;
            return !ReturnsRenamedArgument(wanted, candidate, repaired);
        }

        /// <summary>
        /// Does the mod ask for the same generic the method hands back, with a renamed type as an argument?
        /// </summary>
        /// <remarks>
        /// <c>DialogueHandler.dialogueContainers</c> is still there on 0.4.7 and still a list - of
        /// <c>Conversation</c>, the name <c>DialogueContainer</c> became. A mod built against 0.4.6 asks for
        /// <c>List&lt;DialogueContainer&gt; get_dialogueContainers()</c>, which is not that signature, so the call
        /// throws MissingMethodException while the plain return-type check above saw a present member: the
        /// whole generic's name is not a key in <paramref name="repaired"/>, only its argument is.
        /// Measured: RVRepairVan's questline never offers its dialogue, one failed attempt every two seconds.
        /// Same generic definition, same arity, and every argument either identical or a type Polyfill put back
        /// that became exactly the one in the game's signature - nothing looser.
        /// </remarks>
        private static bool ReturnsRenamedArgument(TypeReference wanted, TypeReference present,
                                                   Dictionary<string, TypeDefinition> repaired)
        {
            if (wanted is not GenericInstanceType asked || present is not GenericInstanceType has) return false;
            if (!string.Equals(asked.ElementType.FullName, has.ElementType.FullName, StringComparison.Ordinal))
                return false;
            if (asked.GenericArguments.Count != has.GenericArguments.Count) return false;

            bool renamed = false;
            for (int i = 0; i < asked.GenericArguments.Count; i++)
            {
                string mine = asked.GenericArguments[i].FullName, theirs = has.GenericArguments[i].FullName;
                if (string.Equals(mine, theirs, StringComparison.Ordinal)) continue;
                if (repaired.TryGetValue(mine, out var became)
                    && string.Equals(became?.FullName, theirs, StringComparison.Ordinal))
                { renamed = true; continue; }
                return false;
            }
            return renamed;
        }

        private static void CheckMethod(MethodReference wanted, TypeDefinition declaring, string scope,
                                        string kindPrefix, ModReport report, InteropIndex index,
                                        Dictionary<string, TypeDefinition> repaired)
        {
            bool nameExists = false;
            foreach (var method in declaring.Methods)
            {
                if (method.Name != wanted.Name) continue;
                nameExists = true;
                if (!NameHeuristics.SameParameters(wanted, method))
                {
                    // THE SAME MISMATCH ON THE WAY IN. A parameter whose type the game renamed, and Polyfill
                    // put back, makes the call name a signature that is not here while the method is: 0.4.7's
                    // DialogueChoice.set_Conversation takes Conversation, a 0.4.6 mod passes DialogueContainer.
                    // The forward below is the one the return-type case asks for, declared to take the
                    // stand-in, which derives from what the method takes - so handing it on is inheritance.
                    // A person's rule for this member comes first, as it does everywhere else: App`1.Exit
                    // takes a renamed ExitAction too, and its hand-written bridge was read out of both
                    // builds. Falling through reaches it below.
                    if (TakesAStandIn(wanted, method, repaired)
                        && Bridges.Registry.Find(scope, declaring.FullName, wanted.Name,
                                                 wanted.Parameters?.Count ?? 0, ParameterTypes(wanted)) == null)
                    {
                        string key = kindPrefix.Length == 0
                            ? Collect(new InteropAugmentor.MemberForward
                            {
                                InAssembly = scope,
                                DeclaringType = declaring.FullName,
                                OldName = wanted.Name,
                                NewName = method.Name,
                                ParameterCount = wanted.Parameters?.Count ?? 0,
                                ParameterTypes = ParameterTypes(wanted),
                                SameNameNewSignature = true,
                                Rule = "parameter type",
                            })
                            : null;

                        report.Findings.Add(new Finding
                        {
                            Kind = kindPrefix + "member", Scope = scope,
                            Symbol = declaring.FullName + "::" + wanted.Name + Signature(wanted),
                            Reason = "the method is here and takes a type under the name it moved to, so a "
                                   + "call naming the old one does not resolve",
                            Hint = key == null ? "" : "the same method, declared to take the name the mod knows",
                            RepairKey = key,
                        });
                        return;
                    }
                    continue;
                }

                // A CALLER MATCHES ON THE RETURN TYPE TOO, and the same-name-same-parameters test does not.
                // ProductManagerApp still has FavouritesContainer, and it hands back the ProductTypeContainer
                // that moved OUT of it - a different type from the one the mod names, so the call does not
                // resolve and this check called it present. Only ever raised for a type Polyfill itself put
                // back, which is the one case where the two names are known to mean the same thing.
                string returns = wanted.ReturnType?.FullName;
                if (kindPrefix.Length == 0 && returns != null
                    && !string.Equals(returns, method.ReturnType?.FullName, StringComparison.Ordinal)
                    && Bridges.Registry.Find(scope, declaring.FullName, wanted.Name, wanted.Parameters?.Count ?? 0,
                                             ParameterTypes(wanted)) is { AllowOverload: true } retyped
                    && string.Equals(returns, retyped.Returns, StringComparison.Ordinal))
                {
                    report.Findings.Add(new Finding
                    {
                        Kind = "member", Scope = scope,
                        Symbol = declaring.FullName + "::" + wanted.Name + Signature(wanted),
                        Reason = "the method is here and hands back " + (method.ReturnType?.Name ?? "something else")
                               + " where the mod asks for " + wanted.ReturnType.Name,
                        Hint = "hand-written rule: " + retyped.Because,
                        RepairKey = Ask(retyped),
                    });
                    return;
                }
                bool renamedArgument = ReturnsRenamedArgument(wanted.ReturnType, method.ReturnType, repaired);
                if (returns != null && (repaired.ContainsKey(returns) || renamedArgument)
                    && !string.Equals(returns, method.ReturnType?.FullName, StringComparison.Ordinal))
                {
                    // AND IT IS REPAIRABLE, which it was not until the stand-in existed. The forward for a
                    // renamed member already knows how to hand its answer back under the old name - it
                    // declares the stand-in as the return type and rebuilds the shell around the same
                    // pointer. Here the NAME did not change at all, only what it hands back, so the same
                    // forward is asked for under the name it already has. Reported alone, this was the one
                    // finding that named a candidate and never used it: Deal Optimizer's street-deal
                    // postfix reads HandoverScreen.PriceSelector and lost its whole method to it.
                    string key = kindPrefix.Length == 0
                        ? Collect(new InteropAugmentor.MemberForward
                        {
                            InAssembly = scope,
                            DeclaringType = declaring.FullName,
                            OldName = wanted.Name,
                            NewName = method.Name,
                            ParameterCount = wanted.Parameters?.Count ?? 0,
                            ParameterTypes = ParameterTypes(wanted),
                            SameNameNewSignature = true,
                            Rule = renamedArgument ? "return type (generic argument)" : "return type",
                        })
                        : null;

                    report.Findings.Add(new Finding
                    {
                        Kind = kindPrefix + "member", Scope = scope,
                        Symbol = declaring.FullName + "::" + wanted.Name + Signature(wanted),
                        Reason = "the method is here and hands back "
                               + (method.ReturnType?.Name ?? "something else") + " from where that type "
                               + "moved to, so a call naming the old one does not resolve",
                        Hint = key == null ? "" : "the same method, declared to hand back the name the mod knows",
                        RepairKey = key,
                    });
                }
                return;                                                      // still there, unchanged
            }

            // Inherited counts as present: the runtime finds it, so there is nothing to repair and nothing
            // to report. Asked before any candidate is looked for, because a base that HAS the member makes
            // every candidate on the derived type wrong by definition.
            if (Inherits(declaring, wanted, index) != null) return;

            // THE CANDIDATES MAY BE ONE LEVEL UP, and until this walk they were invisible. A type Polyfill
            // put back is an EMPTY class deriving from the renamed one, so a member reference against it
            // finds nothing on the type itself and every spelling rule came back with nothing to say.
            // Measured: Lithium asks for ATM.ATMInterface.get_isOpen, the game calls it IsOpen on the type
            // the stand-in derives from, and the patch that reads it threw eighteen thousand times in one
            // session - once per frame, because the repair that made the patch register did not also make
            // the member it reads resolvable.
            //
            // The forward is emitted on the type that CARRIES the candidate, not on the one the mod named:
            // the stand-in inherits it, and putting it on the empty class would hide the real member from
            // anything that resolves through the base.
            var host = declaring;
            var hits = NameHeuristics.ForMethod(declaring, wanted.Name, wanted);
            if (hits.Count == 0)
                foreach (var above in Chain(declaring, index))
                {
                    if (above == declaring) continue;
                    var higher = NameHeuristics.ForMethod(above, wanted.Name, wanted);
                    if (higher.Count == 0) continue;
                    hits = higher;
                    host = above;
                    break;
                }

            string hint = hits.Count == 1 ? hits[0].NewName + "  [" + hits[0].Rule + "]" : "";
            int parameters = wanted.Parameters?.Count ?? 0;

            // AUTHORITY RUNS DOWNHILL, and the order below is the whole of it.
            //
            // A bridge is the only source where a person compared the BODIES of both builds. The history
            // compares metadata shapes between two adjacent releases. A name rule compares spelling. So the
            // hand-written answer is asked first, the game's own history second, and English last.
            //
            // It used to be the other way round: the bridge was consulted only when nothing else had spoken
            // AND the spelling had produced no candidates at all. Two members that merely LOOKED alike were
            // therefore enough to silence the one source that actually knew, and the mod stayed broken while
            // the report said a candidate existed.
            string repairKey = null;
            var parameterTypes = ParameterTypes(wanted);
            var authored = kindPrefix.Length == 0
                ? Bridges.Registry.Find(scope, declaring.FullName, wanted.Name, parameters, parameterTypes)
                : null;

            if (authored != null)
            {
                hint = "hand-written rule: " + authored.Because;

                // THE BRIDGE'S OWN TYPES, NOT THE CALLER'S, and the difference is a repair reported as
                // failed. The key carries the parameter types, so a request naming the call's types and the
                // Harmony pass's request naming the bridge's produced two keys for ONE bridge - the second
                // survived the deduplication, reached the injector, and was refused as "the name is already
                // taken here" by the first. That refusal is what the public listing shows, so
                // DealOptimizer read blocked over CounterofferInterface::ChangePrice while the repair had
                // gone in, and Tweakables the same over AmountSelector::get_Price.
                //
                // Nothing is lost by using the bridge's: Find has just matched this bridge against the
                // call's types, so a bridge that names its own fits them, and one that names none was
                // never choosing by them.
                repairKey = Collect(new InteropAugmentor.MemberForward
                {
                    InAssembly = authored.Assembly,
                    DeclaringType = authored.DeclaringType,
                    OldName = authored.OldName,
                    NewName = null,
                    ParameterCount = authored.ParameterCount,
                    ParameterTypes = authored.ParameterTypes,
                    Rule = "curated",
                });
            }
            else if (kindPrefix.Length == 0)
            {
                // The game's own history: a member that vanished between two adjacent builds and one of the
                // same shape that appeared on the same type is the same member, and those steps are chained
                // from 0.4.4 to here. This is where MAX_HEALTH -> MaxHealth and AssignedNPC_ID -> NPCId come
                // from, neither of which any rule on the installed game could have found.
                //
                // Confirmed against the LIVE type before it is believed: the history says what a build
                // CALLED something, only the installed game says whether it is there.
                string historical = AliasDb.Successor(declaring.FullName, wanted.Name, parameters,
                                                      Report.GameVersion());
                if (historical != null && Has(declaring, historical))
                {
                    hint = historical + "  [version history]";
                    repairKey = Collect(new InteropAugmentor.MemberForward
                    {
                        InAssembly = scope,
                        DeclaringType = declaring.FullName,
                        OldName = wanted.Name,
                        NewName = historical,
                        ParameterCount = parameters,
                        Rule = "version history",
                    });
                }
                else if (hits.Count == 1 && hits[0].Member is MethodDefinition spelled
                         && !ReturnsSomethingElse(wanted.ReturnType, spelled.ReturnType, repaired))
                {
                    // One candidate on this type, reached by spelling alone. No inference, but the weakest
                    // of the three: it is a fact about English, not about the game.
                    repairKey = Collect(new InteropAugmentor.MemberForward
                    {
                        InAssembly = scope,
                        DeclaringType = host.FullName,
                        OldName = wanted.Name,
                        NewName = hits[0].NewName,
                        ParameterCount = parameters,
                        Rule = hits[0].Rule,
                    });
                }
            }

            // Named, not repaired: the spelling found a member, but it hands back something else, so a forward
            // to it would be a method the mod's call still does not resolve to - reported as applied while
            // the mod goes on throwing MissingMethodException. MSGConversation.sender on 0.4.7 is the case
            // that was measured: get__sender returns the contact info where four mods ask for the NPC.
            if (repairKey == null && hits.Count == 1 && hits[0].Member is MethodDefinition mismatched
                && ReturnsSomethingElse(wanted.ReturnType, mismatched.ReturnType, repaired))
                hint = $"{hits[0].NewName} [{hits[0].Rule}], but it returns {mismatched.ReturnType?.Name} "
                     + $"where the mod expects {wanted.ReturnType?.Name}";

            string reason = nameExists
                ? "the method still exists but its parameters changed"
                : hits.Count > 1
                    ? $"method missing; {hits.Count} members could be meant, so none is chosen"
                    : "method missing, with nothing on this type to point at";

            // A candidate one level up is named even though it is not repaired here. The forward would have
            // to call a member of a generic base instantiation - PackagingStationCanvas inherits _canvas
            // from StationInterface<PackagingStationCanvas> - which this does not build. Saying WHERE the
            // value went is still most of the answer for whoever fixes the mod, and it is the difference
            // between "gone" and "on the base class under a different name".
            if (!nameExists && string.IsNullOrEmpty(hint))
            {
                string onBase = Nearby(declaring, wanted.Name, index);
                if (onBase != null) reason += "; the base type " + onBase;
            }

            // A member that cannot be put back, whose PURPOSE a named fix restores anyway. Said as a
            // hint rather than an outcome: this knows a fix EXISTS, not that it ran - the report is
            // written before the game does, and a mod-side fix can still stand down on this machine.
            var covered = CoveredElsewhere.For(declaring.FullName, wanted.Name);
            if (covered != null && string.IsNullOrEmpty(hint))
                hint = "covered by the fix " + covered.FixId + ": " + covered.Because;

            report.Findings.Add(new Finding
            {
                Kind = kindPrefix + "member", Scope = scope,
                Symbol = declaring.FullName + "::" + wanted.Name + Signature(wanted, full: nameExists),
                Reason = reason, Hint = hint, RepairKey = repairKey, Covered = covered != null,
            });
        }

        private static void CheckField(FieldReference wanted, TypeDefinition declaring, string scope,
                                       string kindPrefix, ModReport report, InteropIndex index)
        {
            // Base types included, for the same reason as methods: the runtime resolves a field reference up
            // the hierarchy, so a field the game moved onto a base class was never missing.
            foreach (var type in Chain(declaring, index))
                foreach (var field in type.Fields)
                    if (field.Name == wanted.Name) return;

            // UP THE CHAIN FOR THE CANDIDATE TOO, not only for the field itself. Il2CppInterop writes an
            // instance field as a PROPERTY over a native field pointer, and the game keeps moving members
            // onto base types - ItemInstance.ID lives on BaseItemInstance now. Asking only the type the
            // mod named meant the one useful sentence, "the field became a property", never fired for any
            // of those, and the author got "nothing on this type to point at" for a member that is right
            // there one level up.
            var hits = NameHeuristics.ForField(declaring, wanted.Name);
            TypeDefinition foundOn = hits.Count > 0 ? declaring : null;
            if (hits.Count == 0)
                foreach (var type in Chain(declaring, index))
                {
                    if (type == declaring) continue;
                    hits = NameHeuristics.ForField(type, wanted.Name);
                    if (hits.Count > 0) { foundOn = type; break; }
                }

            string where = foundOn == null || foundOn == declaring ? "" : " on " + foundOn.Name;
            string hint = hits.Count == 1 ? hits[0].NewName + where + "  [" + hits[0].Rule + "]" : "";
            string reason = hits.Count > 1
                ? $"field missing; {hits.Count} members could be meant, so none is chosen"
                : hits.Count == 1 && hits[0].KindChanged
                    // SAYING WHY IT STAYS, NOT JUST WHAT IT BECAME. This is the largest single group on
                    // the public listing - 166 of 378 open blockers and 413 of 872 blocked builds - and it
                    // read as a repair somebody had not got round to: the successor was named and the
                    // outcome was "none". It is not that.
                    //
                    // The mod asks for a FIELD. Il2CppInterop projects a game field as a property over
                    // native memory (Player.Local's getter calls il2cpp_field_static_get_value, il2cpp
                    // Player.cs:1981-1994), so there is no managed storage to put back: a field emitted
                    // here would be read by the mod and written by nothing.
                    //
                    // Nor can the instruction be swapped for the accessor at runtime. HarmonyX 2.10.2
                    // pins the original method before any transpiler runs - Harmony.Patch ->
                    // ManagedMethodPatcher.DetourTo -> ILHook -> Pin -> RuntimeHelpers.PrepareMethod -
                    // so the JIT reaches the missing field and throws MissingFieldException while the
                    // patch is being installed. Rewriting the mod's own bytes before MelonLoader loads
                    // them is the one route left, and it is a loader change rather than a bridge.
                    ? "the field became a property" + where + ", and a field cannot be answered with one - "
                    + "the mod needs rebuilding against the MelonLoader it runs on"
                    : "field missing, with nothing on this type to point at";

            report.Findings.Add(new Finding
            {
                Kind = kindPrefix + "field", Scope = scope,
                Symbol = declaring.FullName + "::" + wanted.Name,
                Reason = reason, Hint = hint,
            });
        }

        /// <summary>Remember a repair, and hand back the key the report uses to find out what became of it.</summary>
        /// <summary>
        /// Ask for the bridges marked Unprompted, since nothing else will.
        /// </summary>
        /// <remarks>
        /// Deliberately after every mod has been read, so these land in the same pass as everything the
        /// checks found and go through the same duplicate key - a member a mod DID reference is already
        /// in the list and is not added twice.
        ///
        /// Only ever a handful. If this list grows, the question to ask is whether the checks should see
        /// what those mods do, not whether more rules should skip them.
        /// </remarks>
        private static void SeedUnprompted(Contract.ILog log)
        {
            // What the checks already asked for. Seeding it again is not harmless: the second one is
            // refused as a name already taken, and that refusal reaches the public listing as a repair
            // that failed - a mod reading broken while it works, which is the one thing worth less than
            // saying nothing. Measured on AmountSelector.get_Price, which DealOptimizer names in code.
            var already = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in _members) already.Add(member.Key);

            int asked = 0;
            foreach (var bridge in Bridges.Registry.Bridges())
            {
                if (!bridge.Unprompted) continue;
                var wanted = new InteropAugmentor.MemberForward
                {
                    InAssembly = bridge.Assembly,
                    DeclaringType = bridge.DeclaringType,
                    OldName = bridge.OldName,
                    NewName = null,
                    ParameterCount = bridge.ParameterCount,
                    ParameterTypes = bridge.ParameterTypes,
                    Rule = "curated",
                };
                if (!already.Add(wanted.Key)) continue;    // a mod named it; it is in the list already
                Collect(wanted);
                asked++;
            }

            if (asked > 0)
                log.Msg($"[triage] {asked} repair(s) asked for without a mod naming them, because the mods "
                      + "that need them reach the member by reflection.");
        }

        private static string Collect(InteropAugmentor.MemberForward member)
        {
            _members.Add(member);
            return member.Key;
        }

        /// <summary>
        /// The key a bridge's repair will be recorded under, without asking for the repair.
        /// </summary>
        /// <remarks>
        /// Built through MemberForward rather than written out, so a finding that borrows another repair's
        /// outcome cannot go on matching a key format that has since changed - which would show as an
        /// outcome that never arrives rather than as an error.
        /// </remarks>
        private static string Key(Bridges.Bridge bridge) => new InteropAugmentor.MemberForward
        {
            InAssembly = bridge.Assembly,
            DeclaringType = bridge.DeclaringType,
            OldName = bridge.OldName,
            ParameterCount = bridge.ParameterCount,
            ParameterTypes = bridge.ParameterTypes,
        }.Key;

        /// <summary>The same, for the Harmony pass - a patch target is a reason to repair too.</summary>
        internal static string Request(InteropAugmentor.MemberForward member) => Collect(member);

        /// <summary>A parameter the game renamed, which only the Harmony pass can see.</summary>
        internal static string RequestRename(InteropAugmentor.ParameterRename rename)
        {
            _renames.Add(rename);
            return rename.Key;
        }

        /// <summary>Unwrap arrays, by-ref and generic instances down to the type that carries the scope.</summary>
        internal static TypeReference Root(TypeReference reference)
        {
            while (reference is TypeSpecification specification) reference = specification.ElementType;
            return reference;
        }

        /// <summary>
        /// The index is asked FIRST, and that order is the point.
        /// </summary>
        /// <remarks>
        /// The index reads what MelonLoader generated. Cecil's own resolver reads whatever is in the folder
        /// right now - which, after a previous launch, is the file we already wrote. Asking Cecil first
        /// makes the analysis see its own repairs as if the game had always had them, so nothing is
        /// collected, so the next write rebuilds from the original WITHOUT them. Silent, and it undoes
        /// itself every second launch.
        /// </remarks>
        internal static TypeDefinition Resolve(TypeReference reference, InteropIndex index)
        {
            if (reference == null) return null;

            var fromIndex = index.FindType(reference.Scope?.Name, reference.FullName);
            if (fromIndex != null) return fromIndex;

            try { return reference.Resolve(); } catch { return null; }
        }

        /// <summary>
        /// Does the call differ from this method only where it names a type Polyfill put back?
        /// </summary>
        /// <remarks>
        /// Every other parameter has to be the same type, the return has to match too (or be a stand-in
        /// itself), and at least one parameter has to be a stand-in whose target is exactly what the method
        /// takes. Anything looser would build a forward between two methods that merely share a name.
        /// </remarks>
        private static bool TakesAStandIn(MethodReference wanted, MethodDefinition have,
                                          Dictionary<string, TypeDefinition> repaired)
        {
            int count = wanted.Parameters?.Count ?? 0;
            if (count != (have.Parameters?.Count ?? 0)) return false;
            if (wanted.GenericParameters.Count != have.GenericParameters.Count) return false;

            bool standIn = false;
            for (int i = 0; i < count; i++)
            {
                var asked = wanted.Parameters[i].ParameterType;
                var takes = have.Parameters[i].ParameterType;
                if (NameHeuristics.SameType(asked, takes)) continue;
                if (asked?.FullName != null && repaired.TryGetValue(asked.FullName, out var became)
                    && became != null && string.Equals(became.FullName, takes?.FullName, StringComparison.Ordinal))
                { standIn = true; continue; }
                return false;
            }
            if (!standIn) return false;

            string returns = wanted.ReturnType?.FullName;
            if (string.Equals(returns, have.ReturnType?.FullName, StringComparison.Ordinal)) return true;
            return returns != null && repaired.TryGetValue(returns, out var returned) && returned != null
                && string.Equals(returned.FullName, have.ReturnType?.FullName, StringComparison.Ordinal);
        }

        /// <summary>The parameter types of a call, by full name, in order.</summary>
        private static string[] ParameterTypes(MethodReference method)
        {
            if (method?.Parameters == null) return Array.Empty<string>();
            var names = new string[method.Parameters.Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = method.Parameters[i].ParameterType?.FullName ?? "?";
            return names;
        }

        /// <summary>
        /// The parameter list, as the reader needs to see it.
        /// </summary>
        /// <remarks>
        /// Short names read better and are right almost always. They are WRONG in the one case that
        /// matters most: when the type still has a method of that name and the call does not resolve
        /// anyway, because a parameter type moved namespace or came from the other branch. A mod naming
        /// ScheduleOne.GameInput/ButtonCode and a game carrying Il2CppScheduleOne.GameInput/ButtonCode
        /// both print as "ButtonCode", so the finding reads as a lie - the member is plainly there.
        ///
        /// It cost this project two separate investigations, both of which concluded the check was
        /// producing false positives when it was the report that could not show the difference. So where
        /// the name exists and the parameters are what differ, the full names are printed.
        /// </remarks>
        private static string Signature(MethodReference method, bool full = false)
        {
            var parts = new List<string>();
            if (method.HasParameters)
                foreach (var parameter in method.Parameters)
                    parts.Add((full ? parameter.ParameterType?.FullName : parameter.ParameterType?.Name)
                              ?? "?");
            return "(" + string.Join(", ", parts) + ")";
        }

        private static void Summarise(List<ModReport> reports, Contract.ILog log)
        {
            int clean = 0, adaptable = 0, blocked = 0;
            foreach (var report in reports)
                switch (report.Verdict) { case "clean": clean++; break; case "adaptable": adaptable++; break; default: blocked++; break; }

            int typeRefs = 0, memberRefs = 0, harmony = 0;
            foreach (var report in reports)
            { typeRefs += report.TypeRefs; memberRefs += report.MemberRefs; harmony += report.HarmonyTargetsChecked; }

            log.Msg($"[triage] Schedule I {Report.GameVersion()} - {reports.Count} mod(s): "
                  + $"{clean} need nothing, {adaptable} could be adapted, {blocked} ask for something that is gone.");
            // Printed even when everything is clean: "no findings" and "nothing was looked at" are not the
            // same answer, and only these numbers tell them apart.
            log.Msg($"[triage] checked {typeRefs} type references, {memberRefs} member references and "
                  + $"{harmony} Harmony targets.");

            // COUNTED AS FOUND, NOT AS FIXED, and the wording has to say so. This line runs before the
            // repair does, so a hint is a candidate and nothing more; reading it as "8 of 9 repaired"
            // is exactly the mistake it invited, and it cost a day of looking for a fault in a mod
            // whose repair had in fact been refused. What actually happened is in `polyfill`.
            foreach (var report in reports)
            {
                if (report.Verdict == "clean") continue;
                int withHint = 0;
                foreach (var finding in report.Findings) if (!string.IsNullOrEmpty(finding.Hint)) withHint++;
                log.Warning($"[triage]   {report.Name ?? report.AssemblyName} {report.Version} - "
                          + $"{report.Findings.Count} missing, {withHint} with something to try");
            }

            if (reports.Count > 0)
                log.Msg("[triage] Type `polyfill` in the console for the full list, or read " + Report.LastRunPath);
        }
    }
}

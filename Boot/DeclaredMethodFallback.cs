using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Polyfill.Contract;

namespace Polyfill.Boot
{
    /// <summary>
    /// A patch aimed at a renamed type reaches the method the game actually has.
    /// </summary>
    /// <remarks>
    /// PUTTING THE TYPE BACK IS ONLY HALF THE REPAIR, and the missing half was invisible because the
    /// project's own probe used the wrong lookup to check it. When 0.4.6 renamed
    /// <c>MixingStationCanvas</c> to <c>MixingStationInterface</c>, Polyfill puts the old name back as a
    /// class deriving from the new one - so the type loads, a field of that type resolves, and reflection
    /// finds <c>Open</c> on it through the base. Harmony does not:
    ///
    /// <code>
    /// AccessTools.DeclaredMethod: Could not find method for type
    ///     Il2CppScheduleOne.UI.Stations.MixingStationCanvas and name Open and parameters
    /// HarmonyException: Undefined target method for patch method
    ///     static void BackPack.MixingStationCanvasPatch::Open(MixingStationCanvas __instance)
    /// </code>
    ///
    /// <c>DeclaredMethod</c> means declared: it does not walk the base chain, by design, because a patch
    /// aimed at a base method through a derived name is usually a mistake. Here it is the opposite - the
    /// derived name IS the base type, under the spelling the mod was compiled against. So the fallback is
    /// allowed for exactly the stand-ins Polyfill wrote and for nothing else, and only when Harmony has
    /// already come back empty.
    ///
    /// The win is that the patch lands on the REAL method. <c>MixingStationInterface.Open(MixingStation)</c>
    /// is what the game calls, so a prefix on it runs - which is not true of anything Polyfill could write
    /// onto the stand-in itself.
    ///
    /// Installed in <c>OnPreModsLoaded</c> because that is the last moment before the first mod's
    /// <c>PatchAll</c>, and a patch that failed to register cannot be repaired afterwards - Harmony throws
    /// the whole patch class away.
    /// </remarks>
    internal static class DeclaredMethodFallback
    {
        private const string Id = "doodesch.polyfill.declaredmethod";
        private static MelonLogger.Instance _log;

        internal static void Install(MelonLogger.Instance log)
        {
            _log = log;
            try
            {
                var target = AccessTools.Method(typeof(AccessTools), nameof(AccessTools.DeclaredMethod),
                    new[] { typeof(Type), typeof(string), typeof(Type[]), typeof(Type[]) });
                if (target == null)
                {
                    log.Warning("[harmony] AccessTools.DeclaredMethod is not where it was, so patches aimed "
                              + "at a renamed type will not find it. Repairs are unaffected.");
                    return;
                }

                var harmony = new HarmonyLib.Harmony(Id);
                harmony.Patch(target,
                    prefix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(Unambiguous)),
                    postfix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(Fallback)));

                // A mod that patches by hand looks the method up with AccessTools.Method, which throws on a
                // doubled name the same way. It gets the name-only answer and the renames marked for it:
                // Method already walks the base chain, so the stand-in fallback has nothing to add.
                var method = AccessTools.Method(typeof(AccessTools), nameof(AccessTools.Method),
                    new[] { typeof(Type), typeof(string), typeof(Type[]), typeof(Type[]) });
                if (method != null)
                    harmony.Patch(method,
                        prefix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(Unambiguous)),
                        postfix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(RenamedByHand)));
                else
                    log.Warning("[harmony] AccessTools.Method is not where it was, so a hand-written patch naming a "
                              + "doubled method without parameters still meets two methods.");

                var property = AccessTools.Method(typeof(AccessTools), nameof(AccessTools.DeclaredProperty),
                    new[] { typeof(Type), typeof(string) });
                if (property != null)
                    harmony.Patch(property,
                        postfix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(ForProperty)));

                var anyProperty = AccessTools.Method(typeof(AccessTools), nameof(AccessTools.Property),
                    new[] { typeof(Type), typeof(string) });
                if (anyProperty != null)
                    harmony.Patch(anyProperty,
                        postfix: new HarmonyMethod(typeof(DeclaredMethodFallback), nameof(ForRenamedMember)));
                else
                    log.Warning("[harmony] AccessTools.Property is not where it was, so a mod looking up a renamed "
                              + "private member by name still finds nothing.");

                log.Msg("[harmony] a patch aimed at a type this build renamed will be pointed at the "
                      + "member the game has.");
            }
            catch (Exception e)
            {
                log.Warning("[harmony] could not install the lookup fallback: " + e.Message);
            }
        }

        /// <summary>A method the build renamed, for a lookup through <c>AccessTools.Method</c>.</summary>
        private static void RenamedByHand(Type type, string name, Type[] parameters, Type[] generics,
                                          ref MethodInfo __result)
        {
            if (__result != null || type == null || name == null) return;
            string renamed = RenamedMethods.ByHandSuccessor(type.FullName, name);
            if (renamed == null) return;

            try
            {
                __result = AccessTools.Method(type, renamed, parameters, generics);
                if (__result != null) _log?.Msg($"[harmony] {type.Name}.{name} is answered with {renamed}.");
                else _log?.Warning($"[harmony] {type.Name}.{renamed} is not there, so {name} stays unfound.");
            }
            catch (Exception e)
            {
                _log?.Warning($"[harmony] could not look up {type.Name}.{renamed} for {name}: " + e.Message);
            }
        }

        /// <summary>
        /// Only when Harmony found nothing, only on a stand-in, and only up its own base chain.
        /// </summary>
        /// <remarks>
        /// <c>AccessTools.Method</c> is the one that walks bases, so the answer is Harmony's own and not a
        /// second implementation of its rules - including how it reads the parameter list and the generics.
        /// </remarks>
        private static void Fallback(Type type, string name, Type[] parameters, Type[] generics,
                                     ref MethodInfo __result)
        {
            if (type == null || name == null) return;

            // A METHOD THE BUILD RENAMED, answered with what took over. Nothing is written back for
            // these: a hook Polyfill writes is a name the game never calls, so a patch on it binds and
            // never fires, and relaying from the replacement afterwards cannot honour a prefix that
            // returns false. Tweakables suppresses the vanilla packaging animation exactly that way.
            // Redirecting the lookup puts the patch on the method the game really calls, where a prefix
            // is still a prefix.
            //
            // The old name can still be found when a bridge put it back for another mod's CALL
            // (ProductIconManager.GenerateIcons, called by Tweakables, patched by DMT Mod). Harmony then
            // finds the bridge, so a found method is replaced too when it is a bridge.
            string renamed = RenamedMethods.Successor(type.FullName, name);
            if (__result != null && (renamed == null || !BulkTargetsSkipBridges.IsBridge(__result))) return;
            bool overBridge = __result != null;

            if (renamed != null)
            {
                try
                {
                    var moved = AccessTools.Method(type, renamed, parameters, generics);
                    if (moved != null)
                    {
                        __result = Canonical(moved);
                        if (overBridge)
                            _log?.Msg($"[harmony] a patch on {type.Name}.{name} goes to {renamed} - {name} is a Polyfill "
                                    + "bridge the game never calls.");
                        return;
                    }
                    if (overBridge)
                        _log?.Warning($"[harmony] {type.Name}.{renamed} is not there, so a patch on {type.Name}.{name} "
                                    + "stays on the Polyfill bridge and runs only where a mod calls the old name.");
                }
                catch (Exception e)
                {
                    _log?.Warning($"[harmony] could not look up {type.Name}.{renamed} for a patch on {name}: "
                                + e.Message);
                }
            }

            if (overBridge || !RenamedTypes.IsStandIn(type.FullName)) return;

            try
            {
                var found = AccessTools.Method(type, name, parameters, generics);
                if (found == null || found.DeclaringType == type) return;
                __result = Canonical(found);
            }
            catch { }
        }


        /// <summary>
        /// The same method, looked up through the type that DECLARES it.
        /// </summary>
        /// <remarks>
        /// THIS ONE COST A CRASH, so it is worth stating exactly. Both redirects above answer a lookup on a
        /// stand-in with a method that lives on its base, and .NET hands back a MethodInfo whose
        /// ReflectedType is the stand-in it was asked through. Two MethodInfos differing only in
        /// ReflectedType are not equal and do not hash alike, so Harmony files them as two separate
        /// patch targets - while they are one native method.
        ///
        /// The second patcher then detours an address that is already detoured and captures the FIRST
        /// detour as its original. Every call re-enters, and the process dies of a stack overflow with no
        /// exception and nothing in the log: 0xc00000fd, roughly 1,561 identical reverse-P/Invoke frames.
        /// Measured on 0.4.6f13 - Tweakables patches HandoverScreenPriceSelector.SetPrice, this redirect
        /// sends it to AmountSelector.SetAmount, Polyfill's own amount-changed-after-override patches the
        /// same method through the base type, and opening a counteroffer reaches SetAmount through
        /// SetProduct -> ApplyFairPrice before any of it can be noticed.
        ///
        /// Answering with the declaring type's own MethodInfo gives both of them one key, and Harmony
        /// merges the two patches the way it does for any other pair.
        /// </remarks>
        private static MethodInfo Canonical(MethodInfo method)
        {
            if (method?.DeclaringType == null) return method;
            if (method.ReflectedType == method.DeclaringType) return method;

            try
            {
                var declared = AccessTools.DeclaredMethod(method.DeclaringType, method.Name,
                                                          Types(method.GetParameters()));
                return declared ?? method;
            }
            catch
            {
                // A lookup that fails leaves the method as it was. That is the behaviour before this
                // existed, and a redirect that answers nothing would be worse than one that answers a
                // method with the wrong ReflectedType.
                return method;
            }
        }

        private static Type[] Types(System.Reflection.ParameterInfo[] parameters)
        {
            var types = new Type[parameters.Length];
            for (int i = 0; i < parameters.Length; i++) types[i] = parameters[i].ParameterType;
            return types;
        }

        /// <summary>
        /// A patch that names no parameters gets the GAME's method, not the one Polyfill added.
        /// </summary>
        /// <remarks>
        /// PUTTING A SIGNATURE BACK MAKES A NAME AMBIGUOUS, and Harmony's lookup answers that by throwing.
        /// <c>[HarmonyPatch(typeof(CustomerData), "GetOrderDays")]</c> resolved fine until Polyfill added
        /// the pre-0.4.6 form beside the current one; after that the same attribute produces
        /// <c>AmbiguousMatchException</c>, Harmony discards the patch class, and a mod that worked before
        /// the repair stops working because of it.
        ///
        /// Naming no parameters means "the method", and the method is the game's - the stand-in exists only
        /// so an old CALL resolves. So this answers with the game's own, and only ever for a name Polyfill
        /// is on record as having doubled.
        ///
        /// A prefix rather than a postfix because there is no result to correct: the original throws.
        /// </remarks>
        private static bool Unambiguous(Type type, string name, Type[] parameters, ref MethodInfo __result)
        {
            if (type == null || name == null || parameters != null) return true;

            // A name with two methods where the one the patch means is on record.
            var meant = NameOnlyTargets.For(type.FullName, name);
            if (meant != null)
            {
                try
                {
                    var only = NameOnlyTargets.Find(type, meant);
                    if (only == null)
                    {
                        _log?.Msg($"[harmony] {type.FullName}.{name} has no method taking "
                                + $"({string.Join(", ", meant.Parameters)}) on this build; the lookup is left "
                                + "to Harmony.");
                        return true;
                    }
                    __result = only;
                    return false;
                }
                catch (Exception e)
                {
                    _log?.Warning($"[harmony] {type.FullName}.{name}: the name-only lookup failed, left to "
                                + "Harmony: " + e.Message);
                    return true;
                }
            }

            // A reshaped method: the patch was written for the old form, and only the stand-in has it.
            // On a build that still has the old form, that is simply the game's own method of that arity.
            int standIn = ReshapedMethods.StandIn(type.FullName, name);
            if (standIn >= 0)
            {
                try
                {
                    MethodInfo only = null;
                    foreach (var candidate in type.GetMethods(AccessTools.all))
                    {
                        if (candidate.Name != name || candidate.DeclaringType != type
                            || candidate.GetParameters().Length != standIn) continue;
                        if (only != null)
                        {
                            _log?.Warning($"[harmony] {type.FullName}.{name} has two methods of {standIn} "
                                        + "parameters; the lookup is left to Harmony.");
                            return true;
                        }
                        only = candidate;
                    }
                    if (only == null)
                    {
                        _log?.Msg($"[harmony] {type.FullName}.{name} has no method of {standIn} parameters "
                                + "on this build; the lookup is left to Harmony.");
                        return true;
                    }
                    __result = only;
                    return false;
                }
                catch (Exception e)
                {
                    _log?.Warning($"[harmony] {type.FullName}.{name}: the reshaped lookup failed, left to "
                                + "Harmony: " + e.Message);
                    return true;
                }
            }

            if (!GrownOverloads.Doubled(type.FullName, name)) return true;

            try
            {
                MethodInfo game = null;
                foreach (var candidate in type.GetMethods(AccessTools.all))
                {
                    if (candidate.Name != name || candidate.DeclaringType != type) continue;
                    if (GrownOverloads.IsStandIn(type.FullName, name, candidate.GetParameters().Length))
                        continue;
                    if (game != null) return true;              // the game has two of its own; not ours to pick
                    game = candidate;
                }
                if (game == null) return true;

                __result = game;
                return false;
            }
            catch { return true; }
        }

        /// <summary>The same fallback for a property, which is how Harmony resolves a getter patch.</summary>
        /// <remarks>
        /// Lithium aims a postfix at <c>ATMInterface.remainingAllowedDeposit</c>, a getter. That route goes
        /// through <c>DeclaredProperty</c>, so repairing only <c>DeclaredMethod</c> left it dead while
        /// every method patch on the same renamed type came back to life.
        /// </remarks>
        private static void ForProperty(Type type, string name, ref PropertyInfo __result)
        {
            if (__result != null || type == null || name == null) return;

            // A renamed member asked for on the type that declares it (Recommended Price, ProductPrices).
            string renamed = RenamedMembers.Successor(type.FullName, name);
            if (renamed != null)
            {
                try
                {
                    __result = AccessTools.DeclaredProperty(type, renamed);
                    if (__result != null)
                        _log?.Msg($"[harmony] a lookup of {type.Name}.{name} goes to {renamed}.");
                    else
                        _log?.Warning($"[harmony] {type.Name}.{renamed} is not there, so a lookup of {type.Name}.{name} "
                                    + "finds nothing.");
                }
                catch (Exception e)
                {
                    _log?.Warning($"[harmony] could not look up {type.Name}.{renamed} for {name}: " + e.Message);
                }
                return;
            }

            if (!RenamedTypes.IsStandIn(type.FullName)) return;

            try
            {
                var found = AccessTools.Property(type, name);
                if (found == null || found.DeclaringType == type) return;
                __result = found;
            }
            catch { }
        }

        /// <summary>A private member looked up by a name this build renamed, answered with the new one.</summary>
        /// <remarks>
        /// Moon Rocks takes <c>NPC._npcData</c> this way before it clones an NPC, and a null here stops every
        /// alien and resident from spawning. See <see cref="RenamedMembers"/>.
        /// </remarks>
        private static void ForRenamedMember(Type type, string name, ref PropertyInfo __result)
        {
            if (__result != null || type == null || name == null) return;

            for (var at = type; at != null; at = at.BaseType)
            {
                string renamed = RenamedMembers.Successor(at.FullName, name);
                if (renamed == null) continue;

                try
                {
                    __result = AccessTools.Property(at, renamed);
                    if (__result != null)
                        _log?.Msg($"[harmony] a lookup of {at.Name}.{name} goes to {renamed}.");
                    else
                        _log?.Warning($"[harmony] {at.Name}.{renamed} is not there, so a lookup of {at.Name}.{name} "
                                    + "finds nothing.");
                }
                catch (Exception e)
                {
                    _log?.Warning($"[harmony] could not look up {at.Name}.{renamed} for {name}: " + e.Message);
                }
                return;
            }
        }
    }
}

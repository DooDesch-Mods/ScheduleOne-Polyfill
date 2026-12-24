using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MelonLoader;

[assembly: MelonInfo(typeof(Bridges048Probe.Probe), "Bridges048Probe", "1.0.0", "DooDesch")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace Bridges048Probe
{
    /// <summary>
    /// Compiles every method that names a bridged member and says which ones the runtime cannot resolve.
    /// </summary>
    /// <remarks>
    /// Compiling is enough to answer it: a missing member throws from the JIT, before a line of the method runs,
    /// so nothing here needs a loaded save and nothing here changes one.
    /// </remarks>
    public sealed class Probe : MelonMod
    {
        public override void OnLateInitializeMelon()
        {
            int passed = 0, failed = 0;
            foreach (var type in typeof(Probe).Assembly.GetTypes())
            {
                if (!type.Name.EndsWith("Calls", StringComparison.Ordinal)) continue;
                foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    try
                    {
                        RuntimeHelpers.PrepareMethod(method.MethodHandle);
                        LoggerInstance.Msg($"[bridges048] PASS {type.Name}.{method.Name}");
                        passed++;
                    }
                    catch (Exception e)
                    {
                        LoggerInstance.Error($"[bridges048] FAIL {type.Name}.{method.Name}: {e.GetType().Name}: {e.Message}");
                        failed++;
                    }
                }
            }
            LoggerInstance.Msg($"[bridges048] {passed} passed, {failed} failed");
        }
    }
}

using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MelonLoader;
using MelonLoader.Utils;

namespace Polyfill.Boot
{
    /// <summary>
    /// Turns .NET tiered compilation off in MelonLoader's runtimeconfig, so the runtime stops compiling
    /// methods on a background thread while MonoMod's JIT hook is compiling the same ones.
    /// </summary>
    /// <remarks>
    /// MelonLoader 0.7.3 on net6 crashes at random during startup with an access violation in
    /// <c>CEEInfo::resolveVirtualMethodHelper</c>, inside a JIT call that went through MonoMod's
    /// <c>CompileMethodHook</c>. It hits whichever mod happens to compile a large method first (Newtonsoft's
    /// JObject.Parse in OnInitializeMelon, AngleSharp in Sideload), so it looks like a crash in that mod.
    /// The cause is the hook racing background tiered compilation (MelonLoader#1241); with
    /// TieredCompilation and TieredPGO off the crash stops. MelonLoader has no fix yet.
    ///
    /// The runtime reads the file once, before any managed code runs, so the change applies from the
    /// next launch. A key the player already set, either way, is left as it is. Parsing goes through
    /// System.Text.Json because Newtonsoft's first parse is one of the places the crash strikes.
    /// </remarks>
    internal static class TieredCompilationOff
    {
        private static readonly string[] Keys =
        {
            "System.Runtime.TieredCompilation",
            "System.Runtime.TieredPGO",
        };

        internal static void Apply(MelonLogger.Instance log, bool keep)
        {
            if (keep)
            {
                log.Msg("[jit] KeepTieredCompilation is on; MelonLoader's runtimeconfig is left as it is.");
                return;
            }

            string file = Path.Combine(MelonEnvironment.MelonLoaderDirectory, "net6", "MelonLoader.runtimeconfig.json");
            try
            {
                if (!File.Exists(file))
                {
                    log.Msg("[jit] no net6 runtimeconfig at " + file + "; nothing to change.");
                    return;
                }

                var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
                if (!(JsonNode.Parse(File.ReadAllText(file), documentOptions: options) is JsonObject root)
                    || !(root["runtimeOptions"] is JsonObject runtime))
                {
                    log.Warning("[jit] " + file + " has no runtimeOptions object; left unchanged. " + ManualEdit());
                    return;
                }

                if (!(runtime["configProperties"] is JsonObject props))
                {
                    if (runtime["configProperties"] != null)
                    {
                        log.Warning("[jit] configProperties in " + file + " is not an object; left unchanged. " + ManualEdit());
                        return;
                    }
                    props = new JsonObject();
                    runtime["configProperties"] = props;
                }

                bool changed = false;
                foreach (string key in Keys)
                {
                    if (props.ContainsKey(key)) continue;
                    props[key] = false;
                    changed = true;
                }

                if (!changed)
                {
                    log.Msg("[jit] tiered compilation setting already present in MelonLoader's runtimeconfig; "
                          + "this run: TieredCompilation=" + (AppContext.GetData(Keys[0]) ?? "default")
                          + ", TieredPGO=" + (AppContext.GetData(Keys[1]) ?? "default") + ".");
                    return;
                }

                string temp = file + ".polyfill-tmp";
                File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                    new UTF8Encoding(false));
                File.Move(temp, file, true);
                log.Msg("[jit] turned tiered compilation off in MelonLoader's runtimeconfig to stop a random "
                      + "start crash (MelonLoader#1241); takes effect next start.");
            }
            catch (Exception e)
            {
                log.Warning("[jit] could not update " + file + " (" + e.GetType().Name + ": " + e.Message + "). "
                          + ManualEdit());
            }
        }

        private static string ManualEdit() =>
            "To stop the random start crash by hand, add \"System.Runtime.TieredCompilation\": false and "
          + "\"System.Runtime.TieredPGO\": false under runtimeOptions.configProperties.";
    }
}

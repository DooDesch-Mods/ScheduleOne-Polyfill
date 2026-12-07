using Mono.Cecil;
using Mono.Cecil.Cil;
using static Polyfill.Bridges.Shapes;

namespace Polyfill.Bridges.Steps.S0_4_7f12_To_0_4_8f3
{
    /// <summary>
    /// The pieces 0.4.8 needs to turn a plain string into message text, and to say something in the game's
    /// own console from emitted code.
    /// </summary>
    /// <remarks>
    /// 0.4.8 stopped storing message text as a string. Messages, responses and sendables hold a
    /// <c>ResolvableText</c>, resolved against the conversation when shown, and the game's own bridge for
    /// legacy text is <c>new ResolvableText(Arg.Literal.Create(text))</c> - written out in its obsolete
    /// <c>Message(string, ESenderType, bool)</c> and in both <c>TextMessageData</c> loaders
    /// (Message.cs:56, :75, Response.cs:44 on 0.4.8f4). A literal resolves to itself, so text written this
    /// way shows exactly as the string did.
    ///
    /// Shared by this step and by the older steps whose emitters build messages, so the wrapping is
    /// written once.
    /// </remarks>
    internal static class Text
    {
        /// <summary>The literal factory and the text constructor, or nulls when this build has not got them.</summary>
        internal static (MethodDefinition create, MethodDefinition wrap) Literal(ModuleDefinition module)
        {
            var arg = module.GetType("Il2CppScheduleOne.Messaging.Arg");
            var literal = Nested(arg, "Literal");
            var create = Method(literal, "Create", 1);
            var text = module.GetType("Il2CppScheduleOne.Messaging.ResolvableText");
            MethodDefinition wrap = null;
            if (create != null && create.IsStatic && create.Parameters[0].ParameterType.MetadataType == MetadataType.String)
                foreach (var candidate in text?.Methods ?? new Mono.Collections.Generic.Collection<MethodDefinition>())
                    if (candidate.IsConstructor && !candidate.IsStatic && candidate.Parameters.Count == 1
                        && candidate.Parameters[0].ParameterType.FullName == create.ReturnType.FullName)
                        wrap = candidate;
            return wrap == null ? (null, null) : (create, wrap);
        }

        /// <summary>Turns the string on top of the stack into <c>new ResolvableText(Arg.Literal.Create(s))</c>.</summary>
        internal static void Wrap(ModuleDefinition module, ILProcessor il, (MethodDefinition create, MethodDefinition wrap) literal)
        {
            il.Emit(OpCodes.Call, module.ImportReference(literal.create));
            il.Emit(OpCodes.Newobj, module.ImportReference(literal.wrap));
        }

        /// <summary>The <c>ResolvableText</c> type, when this build has it.</summary>
        internal static TypeDefinition Type(ModuleDefinition module)
            => module.GetType("Il2CppScheduleOne.Messaging.ResolvableText");

        /// <summary>
        /// <c>Console.LogWarning(text)</c> through the game's own console. False when the console or the
        /// interop string conversion it needs is not on this build.
        /// </summary>
        /// <remarks>
        /// The console takes the interop's object type. Its string type is found beside it and the conversion
        /// read off that type, so no interop runtime name has to be written here.
        /// </remarks>
        internal static bool Warn(ModuleDefinition module, ILProcessor il, string text)
        {
            var console = module.GetType("Il2CppScheduleOne.Console");
            var log = Method(console, "LogWarning", 2);
            var objectType = log?.Parameters[0].ParameterType.Resolve();
            var stringType = objectType?.Module.GetType(objectType.Namespace, "String");
            MethodDefinition convert = null;
            if (stringType != null)
                foreach (var m in stringType.Methods)
                    if (m.Name == "op_Implicit" && m.Parameters.Count == 1
                        && m.Parameters[0].ParameterType.MetadataType == MetadataType.String
                        && m.ReturnType.Resolve() == stringType) { convert = m; break; }
            if (log == null || !log.IsStatic || convert == null) return false;

            il.Emit(OpCodes.Ldstr, text);
            il.Emit(OpCodes.Call, module.ImportReference(convert));
            il.Emit(OpCodes.Ldnull);
            il.Emit(OpCodes.Call, log);
            return true;
        }
    }
}

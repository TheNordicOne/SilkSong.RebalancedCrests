using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace RebalancedCrests.Tests;

/// <summary>
/// Loads the assemblies of the installed game into the test process, so the tests fail when a game update breaks the
/// mod. Unity's native calls do not exist outside the game. In the UnityEngine assemblies they are replaced with
/// bodies that return the default value.
/// </summary>
internal static class GameAssemblyLoader
{
    private static readonly string Folder = typeof(GameAssemblyLoader).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>().Single(data => data.Key == "GameAssemblies").Value;

    [ModuleInitializer]
    internal static void Install()
    {
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            var path = Path.Combine(Folder, name.Name + ".dll");
            if (!File.Exists(path))
            {
                return null;
            }

            return name.Name.StartsWith("UnityEngine") ? context.LoadFromStream(WithoutNativeCalls(path)) : context.LoadFromAssemblyPath(path);
        };
    }

    private static MemoryStream WithoutNativeCalls(string path)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(Folder);
        using var module = ModuleDefinition.ReadModule(path, new ReaderParameters { AssemblyResolver = resolver });
        foreach (var method in module.GetTypes().SelectMany(type => type.Methods).Where(method => method.IsInternalCall))
        {
            method.IsInternalCall = false;
            method.IsIL = true;
            method.NoInlining = true;
            method.Body = new Mono.Cecil.Cil.MethodBody(method);
            var il = method.Body.GetILProcessor();
            if (method.ReturnType.FullName != "System.Void")
            {
                var result = new VariableDefinition(method.ReturnType);
                method.Body.Variables.Add(result);
                method.Body.InitLocals = true;
                il.Emit(OpCodes.Ldloc, result);
            }

            il.Emit(OpCodes.Ret);
        }

        var stream = new MemoryStream();
        module.Write(stream);
        stream.Position = 0;
        return stream;
    }
}

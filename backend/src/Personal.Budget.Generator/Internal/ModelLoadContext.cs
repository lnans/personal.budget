using System.Reflection;
using System.Runtime.Loader;

namespace Personal.Budget.Generator.Internal;

public sealed class ModelLoadContext : AssemblyLoadContext
{
    private readonly AssemblyDependencyResolver _resolver;

    public ModelLoadContext(string mainAssemblyPath)
    {
        _resolver = new AssemblyDependencyResolver(mainAssemblyPath);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        // Share the assembly that defines TypeScriptGenerated,
        // otherwise it gets loaded twice and IsSubclassOf never matches.
        if (assemblyName.Name == typeof(TypeScriptGenerated).Assembly.GetName().Name)
        {
            return null;
        }

        var path = _resolver.ResolveAssemblyToPath(assemblyName);
        return path is null ? null : LoadFromAssemblyPath(path);
    }
}

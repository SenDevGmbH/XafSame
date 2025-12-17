#if !NET48
using SenDev.XafSame;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

public sealed class InMemoryLoadContext : AssemblyLoadContext
{

    public InMemoryLoadContext(AssemblyHelper assemblyHelper, bool isCollectible = false)
        : base(isCollectible)
    {
        AssemblyHelper = assemblyHelper;
    }

    private AssemblyHelper AssemblyHelper { get; }

    protected override Assembly? Load(AssemblyName assemblyName)
    {

        var assemblyPath = AssemblyHelper.ResolveAssembly(assemblyName, out var isProjectOutputAssembly);
        if (string.IsNullOrWhiteSpace(assemblyPath))
            return null;

        if (isProjectOutputAssembly)
            return LoadFromAssemblyPath(assemblyPath);
        else
            return base.Load(assemblyName);
    }

    public new Assembly LoadFromAssemblyPath(string path)
    {
        var asmBytes = File.ReadAllBytes(path);
        using var ms = new MemoryStream(asmBytes);
        return LoadFromStream(ms);
    }
}
#endif
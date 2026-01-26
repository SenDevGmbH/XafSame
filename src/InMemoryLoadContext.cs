#if !NET48
using SenDev.XafSame;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

public sealed class InMemoryLoadContext : AssemblyLoadContext
{

    private readonly string tempPath;
    public InMemoryLoadContext(AssemblyHelper assemblyHelper, bool isCollectible = false)
        : base(isCollectible)
    {
        AssemblyHelper = assemblyHelper;
        tempPath = Path.Combine(Path.GetTempPath(), "XafSame", Guid.NewGuid().ToString());
        if (!Directory.Exists(tempPath))
            Directory.CreateDirectory(tempPath);
    }

    private AssemblyHelper AssemblyHelper { get; }

    protected override Assembly? Load(AssemblyName assemblyName)
    {


        var assemblyPath = AssemblyHelper.ResolveAssembly(assemblyName, out var isProjectOutputAssembly);
        if (string.IsNullOrWhiteSpace(assemblyPath))
            return null;

        string name = assemblyName.Name ?? string.Empty;
        if (isProjectOutputAssembly || (
            !name.StartsWith("DevExpress") &&
            !name.StartsWith("System.") &&
            !name.StartsWith("Microsoft.") &&
            name != "WindowsBase" &&
            name != "mscorlib" &&
            name != "netstandard"
            ))
        {
            return LoadFromAssemblyPath(assemblyPath);
        }
        else
            return base.Load(assemblyName);
    }

    public new Assembly LoadFromAssemblyPath(string path)
    {
        var targetPath = Path.Combine(tempPath, Path.GetFileName(path)!);
        if (!File.Exists(targetPath))
        {
            File.Copy(path, targetPath);
        }
        return base.LoadFromAssemblyPath(targetPath);
    }
}
#endif
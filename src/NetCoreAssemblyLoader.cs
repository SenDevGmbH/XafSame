#if !NET48
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

namespace SenDev.XafSame;

public class NetCoreAssemblyLoader : IAssemblyLoader
{

    private readonly InMemoryLoadContext loadContext;
    private readonly AssemblyHelper assemblyHelper;

    public NetCoreAssemblyLoader(AssemblyHelper assemblyHelper)
    {
        this.assemblyHelper = assemblyHelper;
        loadContext = new InMemoryLoadContext(assemblyHelper);
    }

    public object CreateInstance(string assemblyName, string typeName)
    {
        var assembly = LoadAssemblyByName(assemblyName);
        var type = assembly.GetType(typeName) ?? throw new TypeLoadException($"Type {typeName} not found in assembly {assemblyName}");
        return CreateInstance(type);
    }
    public object CreateInstance(Type type, params object?[] args)
    {
        var assembly = LoadAssemblyByName(type.Assembly.FullName ?? throw new InvalidOperationException("Type's assembly name is null"));
        var typeFromContext = assembly.GetType(type.FullName ?? throw new InvalidOperationException("Type's full name is null"))
            ?? throw new TypeLoadException($"Type {type.FullName} not found in assembly {assembly.FullName}");

        return Activator.CreateInstance(type, args) ?? throw new InvalidOperationException($"Could not create instance of type {type.FullName}");
    }

    

    public void InitializeAssemblyResolution()
    {
        loadContext.Resolving += LoadContext_Resolving;
    }

    private Assembly? LoadContext_Resolving(AssemblyLoadContext context, AssemblyName assemblyName)
    {


        var path = assemblyHelper.ResolveAssembly(assemblyName, out var isProjectOutputAssembly);
        if (!string.IsNullOrWhiteSpace(path))
        {
            if (isProjectOutputAssembly)
            {
                var memoryStream = new MemoryStream();
                using (var fileStream = File.OpenRead(path))
                {
                    fileStream.CopyTo(memoryStream);
                }
                memoryStream.Position = 0;
                return context.LoadFromStream(memoryStream);
            }
            return context.LoadFromAssemblyPath(path);
        }

        return null;
    }
    public Assembly LoadAssemblyByPath(string assemblyPath)
    {
        return loadContext.LoadFromAssemblyPath(assemblyPath);
    }
    public Assembly LoadAssemblyByName(string assemblyName)
    {
        return loadContext.LoadFromAssemblyName(new AssemblyName(assemblyName));
    }
    public Assembly ReflectionOnlyLoadFrom(string path) => LoadAssemblyByPath(path);
}
#endif
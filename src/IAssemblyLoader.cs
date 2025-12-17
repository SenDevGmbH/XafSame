using System;
using System.Reflection;

namespace SenDev.XafSame;

public interface IAssemblyLoader
{
    object CreateInstance(string assemblyPath, string typeName);
    object CreateInstance(Type type, object?[] args);
    void InitializeAssemblyResolution();
    Assembly LoadAssemblyByPath(string assemblyPath);
    Assembly LoadAssemblyByName(string assemblyName);
    Assembly ReflectionOnlyLoadFrom(string path);
}

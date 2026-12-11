using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;

static class ReflectionUtils
{
    private static readonly Dictionary<string, Type> TypeCache
        = new Dictionary<string, Type>(StringComparer.Ordinal);

    public static Type TypeByName(string name)
    {
        lock (TypeCache)
        {
            if (TypeCache.TryGetValue(name, out Type cached))
                return cached;
        }

        var type = Type.GetType(name, false);
        var assemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => a.FullName.StartsWith("Microsoft.VisualStudio") is false);
        if (type is null)
            type = assemblies
                .SelectMany(a => AccessTools.GetTypesFromAssembly(a))
                .FirstOrDefault(t => t.FullName == name);
        if (type is null)
            type = assemblies
                .SelectMany(a => AccessTools.GetTypesFromAssembly(a))
                .FirstOrDefault(t => t.Name == name);

        lock (TypeCache)
        {
            TypeCache[name] = type;
        }
        return type;
    }
}

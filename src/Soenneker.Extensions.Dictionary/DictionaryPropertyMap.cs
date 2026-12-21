using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Soenneker.Extensions.Dictionary;

internal static class DictionaryPropertyMap<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>
{
    internal static readonly Dictionary<string, (Type Type, MethodInvoker Setter)> Value = Create();

    private static Dictionary<string, (Type Type, MethodInvoker Setter)> Create()
    {
        PropertyInfo[] properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var result = new Dictionary<string, (Type Type, MethodInvoker Setter)>(properties.Length, StringComparer.OrdinalIgnoreCase);
        foreach (PropertyInfo property in properties)
        {
            MethodInfo? setter = property.SetMethod;
            if (setter is null || !setter.IsPublic || property.GetIndexParameters().Length != 0 ||
                Array.IndexOf(setter.ReturnParameter.GetRequiredCustomModifiers(), typeof(IsExternalInit)) >= 0)
                continue;
            result[property.Name] = (property.PropertyType, MethodInvoker.Create(setter));
        }
        return result;
    }
}

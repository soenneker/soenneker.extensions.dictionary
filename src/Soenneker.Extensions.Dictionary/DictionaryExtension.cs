using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Linq.Expressions;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Soenneker.Extensions.Dictionary;

/// <summary>
/// A collection of helpful Dictionary extension methods
/// </summary>
public static class DictionaryExtension
{
    private static readonly ConditionalWeakTable<LambdaExpression, Delegate> _selectors = new();

    /// <summary>
    /// Flattens the values of a dictionary, where each key maps to a list of values, into a single list.
    /// </summary>
    /// <typeparam name="TKey">The type of keys in the dictionary.</typeparam>
    /// <typeparam name="TValue">The type of values in the dictionary.</typeparam>
    /// <param name="dictionary">The dictionary to flatten.</param>
    /// <returns>A single list containing all values from the dictionary.</returns>
    [Pure]
    public static List<TValue> ToFlattenedValuesList<TKey, TValue>(this IDictionary<TKey, IList<TValue>> dictionary) where TKey : notnull
    {
        return Flatten<TKey, TValue, IList<TValue>>(dictionary);
    }

    /// <summary>
    /// Flattens all of the values in a dictionary and returns a new list with all of them
    /// </summary>
    /// <returns>Flattens all of the values in a dictionary and returns a new list with all of them.</returns>
    [Pure]
    public static List<TValue> ToFlattenedValuesList<TKey, TValue>(this IDictionary<TKey, List<TValue>> dictionary) where TKey : notnull
    {
        return Flatten<TKey, TValue, List<TValue>>(dictionary);
    }

    private static List<TValue> Flatten<TKey, TValue, TList>(IDictionary<TKey, TList> dictionary)
        where TKey : notnull where TList : class, IList<TValue>
    {
        int capacity = 0;
        if (dictionary is Dictionary<TKey, TList> entries)
        {
            foreach (var pair in entries)
                capacity += pair.Value?.Count ?? 0;

            var result = new List<TValue>(capacity);
            foreach (var pair in entries)
            {
                if (pair.Value is { } values)
                    result.AddRange(values);
            }

            return result;
        }

        foreach (var pair in dictionary)
            capacity += pair.Value?.Count ?? 0;

        var fallback = new List<TValue>(capacity);
        foreach (var pair in dictionary)
        {
            if (pair.Value is { } values)
                fallback.AddRange(values);
        }

        return fallback;
    }


    /// <summary>
    /// Adds or updates values by compiling the supplied key selector once for this call.
    /// </summary>
    /// <exception cref="ArgumentException"></exception>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="NotSupportedException"></exception>
    public static void AddRange<TKey, TValue>(this IDictionary<TKey, TValue> source, IEnumerable<TValue> toAdd, Expression<Func<TValue, TKey>> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        var compiled = (Func<TValue, TKey>)_selectors.GetValue(selector, static expression => expression.Compile());
        source.AddRangeCompiled(toAdd, compiled);
    }

    /// <summary>
    /// Adds or updates values using a precompiled key selector. Prefer this overload in repeated or hot paths.
    /// </summary>
    public static void AddRangeCompiled<TKey, TValue>(this IDictionary<TKey, TValue> source, IEnumerable<TValue> toAdd, Func<TValue, TKey> keySelector)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(toAdd);
        ArgumentNullException.ThrowIfNull(keySelector);

        var entries = AsDictionary(source);
        void Add(TValue item)
        {
            TKey key = keySelector(item);
            if (entries is not null)
                entries[key] = item;
            else
                source[key] = item;
        }

        if (toAdd is TValue[] array)
        {
            foreach (TValue item in array)
                Add(item);
            return;
        }

        if (toAdd is List<TValue> list)
        {
            foreach (TValue item in list)
                Add(item);
            return;
        }

        foreach (TValue item in toAdd)
            Add(item);
    }

    /// <summary>
    /// Loops over the target and adds each of the items into the source. Useful for readonly scenarios.
    /// </summary>
    public static void AddDictionary<TKey, TValue>(this IDictionary<TKey, TValue> source, IDictionary<TKey, TValue> dictionary)
    {
        if (AsDictionary(dictionary) is { } entries)
        {
            foreach (var pair in entries)
                source[pair.Key] = pair.Value;
            return;
        }

        foreach (KeyValuePair<TKey, TValue> kvp in dictionary)
        {
            source[kvp.Key] = kvp.Value; // Adds or updates the key-value pair
        }
    }

    /// <summary>
    /// Iterates through each one of the keys in the dictionary to build a new T by looking up property names, and setting that to value of the key value pair.
    /// </summary>
    /// <returns>Iterates through each one of the keys in the dictionary to build a new T by looking up property names, and setting that to value of the key value pair.</returns>
    [Pure]
    public static T ToObject<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(this IDictionary<string, object> source) where T : class, new()
    {
        // Create an instance of the target type
        var someObject = new T();

        var properties = DictionaryPropertyMap<T>.Value;

        if (source is Dictionary<string, object> entries)
        {
            foreach (var item in entries)
                SetProperty(item);
        }
        else
        {
            foreach (var item in source)
                SetProperty(item);
        }

        void SetProperty(KeyValuePair<string, object> item)
        {
            if (!properties.TryGetValue(item.Key, out var property))
                return;

            Type propertyType = property.Type;
            object? value = item.Value;
            if (value is null)
            {
                if (!propertyType.IsValueType || Nullable.GetUnderlyingType(propertyType) is not null)
                    property.Setter.Invoke(someObject, (object?)null);
            }
            else if (propertyType.IsInstanceOfType(value))
                property.Setter.Invoke(someObject, value);
            else if (TryConvertValue(value, propertyType, out object? convertedValue))
                property.Setter.Invoke(someObject, convertedValue);
        }

        return someObject;
    }

    /// <summary>Maps dictionary entries with explicit setters, without discovering model members.</summary>
    public static T ToObject<T>(this IDictionary<string, object> source, IReadOnlyDictionary<string, Action<T, object?>> setters) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(setters);
        var result = new T();
        if (source is Dictionary<string, object> entries)
        {
            foreach (var entry in entries)
                Apply(entry);
        }
        else
        {
            foreach (var entry in source)
                Apply(entry);
        }

        void Apply(KeyValuePair<string, object> entry)
        {
            if (setters.TryGetValue(entry.Key, out Action<T, object?>? setter))
                setter(result, entry.Value);
        }

        return result;
    }

    /// <summary>
    /// Attempts to convert a value to the target type.
    /// </summary>
    private static bool TryParse<T>(string text, out object? value) where T : struct, IParsable<T>
    {
        bool parsed = T.TryParse(text, null, out T result);
        value = parsed ? result : null;
        return parsed;
    }

    private static bool TryConvertValue(object value, Type targetType, out object? convertedValue)
    {
        Type type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (value is string text)
        {
            if (type == typeof(int))
                return TryParse<int>(text, out convertedValue);
            if (type == typeof(long))
                return TryParse<long>(text, out convertedValue);
            if (type == typeof(bool))
                return TryParse<bool>(text, out convertedValue);
            if (type == typeof(decimal))
                return TryParse<decimal>(text, out convertedValue);
            if (type == typeof(double))
                return TryParse<double>(text, out convertedValue);
            if (type == typeof(float))
                return TryParse<float>(text, out convertedValue);
            if (type == typeof(byte))
                return TryParse<byte>(text, out convertedValue);
            if (type == typeof(sbyte))
                return TryParse<sbyte>(text, out convertedValue);
            if (type == typeof(short))
                return TryParse<short>(text, out convertedValue);
            if (type == typeof(ushort))
                return TryParse<ushort>(text, out convertedValue);
            if (type == typeof(uint))
                return TryParse<uint>(text, out convertedValue);
            if (type == typeof(ulong))
                return TryParse<ulong>(text, out convertedValue);
            if (type == typeof(char))
                return TryParse<char>(text, out convertedValue);
            if (type == typeof(DateTime))
                return TryParse<DateTime>(text, out convertedValue);

            // ChangeType cannot convert a string to these types. Leave the property unchanged.
            if (type == typeof(Guid) || type == typeof(TimeSpan) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type.IsEnum)
            {
                convertedValue = null;
                return false;
            }
        }

        try
        {
            convertedValue = Convert.ChangeType(value, type);
            return true;
        }
        catch (InvalidCastException)
        {
            convertedValue = null;
            return false;
        }
        catch (FormatException)
        {
            convertedValue = null;
            return false;
        }
        catch (OverflowException)
        {
            convertedValue = null;
            return false;
        }
    }

    /// <summary>
    /// Tries to retrieve a key from a particular value in the dictionary. If there are multiple of the same value, it returns the first key.
    /// </summary>
    /// <returns>Tries to retrieve a key from a particular value in the dictionary. If there are multiple of the same value, it returns the first key.</returns>
    [Pure]
    public static bool TryGetKeyFromValue<TKey, TValue>(this IDictionary<TKey, TValue> dictionary, TValue value, out TKey? result) where TValue : class
    {
        if (AsDictionary(dictionary) is { } entries)
        {
            foreach (var pair in entries)
            {
                if (ReferenceEquals(pair.Value, value) || (pair.Value?.Equals(value) ?? false))
                {
                    result = pair.Key;
                    return true;
                }
            }
        }
        else
        {
            foreach (var pair in dictionary)
            {
                if (ReferenceEquals(pair.Value, value) || (pair.Value?.Equals(value) ?? false))
                {
                    result = pair.Key;
                    return true;
                }
            }
        }

        result = default;
        return false;
    }

    // Keep the public IDictionary APIs unconstrained and honor custom interface enumerators on subclasses.
#pragma warning disable CS8714
    private static Dictionary<TKey, TValue>? AsDictionary<TKey, TValue>(IDictionary<TKey, TValue> source) =>
        source is Dictionary<TKey, TValue> entries && entries.GetType() == typeof(Dictionary<TKey, TValue>) ? entries : null;
#pragma warning restore CS8714
}

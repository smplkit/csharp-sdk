// SPDX-License-Identifier: MIT

namespace Smplkit.Config;

/// <summary>The type of a <see cref="ConfigItem"/> value.</summary>
public enum ItemType
{
    /// <summary>Boolean value.</summary>
    Boolean,

    /// <summary>JSON value.</summary>
    Json,

    /// <summary>Numeric value.</summary>
    Number,

    /// <summary>String value.</summary>
    String,
}

/// <summary>Extension methods for <see cref="ItemType"/>.</summary>
public static class ItemTypeExtensions
{
    /// <summary>Returns the wire-format string ("BOOLEAN", "JSON", "NUMBER", "STRING").</summary>
    /// <param name="type">The item type to convert.</param>
    /// <returns>The wire-format string for <paramref name="type"/>.</returns>
    public static string ToWireString(this ItemType type) => type switch
    {
        ItemType.Boolean => "BOOLEAN",
        ItemType.Json => "JSON",
        ItemType.Number => "NUMBER",
        ItemType.String => "STRING",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>Parses a wire-format string. Unknown values default to <see cref="ItemType.Json"/>.</summary>
    /// <param name="wire">The wire-format string to parse ("BOOLEAN", "JSON", "NUMBER", "STRING").</param>
    /// <returns>The matching <see cref="ItemType"/>, or <see cref="ItemType.Json"/> for unknown values.</returns>
    public static ItemType Parse(string wire) => wire switch
    {
        "BOOLEAN" => ItemType.Boolean,
        "JSON" => ItemType.Json,
        "NUMBER" => ItemType.Number,
        "STRING" => ItemType.String,
        _ => ItemType.Json,
    };
}

/// <summary>A single typed item in a <see cref="Config"/>.</summary>
public sealed class ConfigItem
{
    /// <summary>The item name (key).</summary>
    public string Name { get; }

    /// <summary>The item value.</summary>
    public object? Value { get; }

    /// <summary>The item type.</summary>
    public ItemType Type { get; }

    /// <summary>Optional description.</summary>
    public string? Description { get; }

    /// <summary>Initializes a new <see cref="ConfigItem"/>.</summary>
    /// <param name="name">The item key within its config.</param>
    /// <param name="value">The item's value.</param>
    /// <param name="type">The item value type.</param>
    /// <param name="description">Optional human-readable description.</param>
    public ConfigItem(string name, object? value, ItemType type, string? description = null)
    {
        Name = name;
        Value = value;
        Type = type;
        Description = description;
    }

    /// <inheritdoc />
    public override string ToString() => $"ConfigItem(Name={Name}, Value={Value}, Type={Type})";
}

/// <summary>
/// Per-environment value overrides for a <see cref="Config"/>.
/// </summary>
/// <remarks>
/// Read-only inspection container. Mutation is via <see cref="Config"/>'s setters
/// with <c>environment</c> argument (e.g., <see cref="Config.SetString"/>).
/// </remarks>
public sealed class ConfigEnvironment
{
    private readonly Dictionary<string, Dictionary<string, object?>> _valuesRaw;

    internal ConfigEnvironment(Dictionary<string, Dictionary<string, object?>>? raw = null)
    {
        _valuesRaw = raw ?? new Dictionary<string, Dictionary<string, object?>>();
    }

    /// <summary>
    /// Build a <see cref="ConfigEnvironment"/> from the flat wire-shaped
    /// per-environment overrides dict (<c>{key: rawValue}</c>) — the form stored
    /// on <see cref="Config"/>. Each raw value is wrapped as
    /// <c>{ "value": rawValue }</c> so <see cref="Values"/> surfaces it unchanged.
    /// Mirrors <see cref="Logging.LoggerEnvironment.FromRaw"/>.
    /// </summary>
    internal static ConfigEnvironment FromRaw(Dictionary<string, object?> raw)
    {
        var nested = new Dictionary<string, Dictionary<string, object?>>(raw.Count);
        foreach (var (key, value) in raw)
            nested[key] = new Dictionary<string, object?> { ["value"] = value };
        return new ConfigEnvironment(nested);
    }

    /// <summary>
    /// Returns overrides as a plain dictionary <c>{key: rawValue}</c>.
    /// Returns a defensive copy — mutating it has no effect on the underlying state.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Values
    {
        get
        {
            var result = new Dictionary<string, object?>(_valuesRaw.Count);
            foreach (var (k, v) in _valuesRaw)
                result[k] = v.TryGetValue("value", out var val) ? val : v;
            return result;
        }
    }

    /// <summary>
    /// Returns the full typed overrides <c>{key: {value, type, description}}</c>.
    /// Returns a deep defensive copy.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, object?>> ValuesRaw
    {
        get
        {
            var result = new Dictionary<string, IReadOnlyDictionary<string, object?>>(_valuesRaw.Count);
            foreach (var (k, v) in _valuesRaw)
                result[k] = new Dictionary<string, object?>(v);
            return result;
        }
    }

    internal Dictionary<string, Dictionary<string, object?>> Raw => _valuesRaw;

    /// <inheritdoc />
    public override string ToString() => $"ConfigEnvironment({_valuesRaw.Count} values)";
}

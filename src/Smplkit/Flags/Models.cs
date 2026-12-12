// SPDX-License-Identifier: MIT

namespace Smplkit.Flags;

/// <summary>
/// Represents a flag resource from the smplkit Flags service.
/// Modify properties and call <see cref="SaveAsync"/> to persist changes,
/// or call <see cref="Get"/> to evaluate the flag's current value.
/// </summary>
public class Flag
{
    private readonly FlagsClient? _evalClient;

    // The fused FlagsClient owns CRUD (save/delete) as well as evaluation; a flag
    // built by it routes persistence through that client.
    private bool HasCrud => _evalClient is not null;

    /// <summary>Gets the flag identifier (slug). Null for unsaved flags.</summary>
    public string? Id { get; internal set; }

    /// <summary>Gets or sets the display name.</summary>
    public string Name { get; set; }

    /// <summary>Gets the flag type (BOOLEAN, STRING, NUMERIC, JSON).</summary>
    public string Type { get; internal set; }

    /// <summary>Gets or sets the flag-level default value.</summary>
    public object? Default { get; set; }

    /// <summary>Gets or sets the closed set of legal values (constrained), or null (unconstrained).</summary>
    public List<Dictionary<string, object?>>? Values { get; set; }

    /// <summary>Gets or sets the optional description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the environments configuration.</summary>
    public Dictionary<string, Dictionary<string, object?>> Environments { get; set; }

    /// <summary>Gets the creation timestamp.</summary>
    public DateTime? CreatedAt { get; internal set; }

    /// <summary>Gets the last-modified timestamp.</summary>
    public DateTime? UpdatedAt { get; internal set; }

    internal Flag(
        FlagsClient? evalClient,
        string? id,
        string name,
        string type,
        object? @default,
        List<Dictionary<string, object?>>? values,
        string? description,
        Dictionary<string, Dictionary<string, object?>> environments,
        DateTime? createdAt,
        DateTime? updatedAt)
    {
        _evalClient = evalClient;
        Id = id;
        Name = name;
        Type = type;
        Default = @default;
        Values = values;
        Description = description;
        Environments = environments;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
    }

    /// <summary>
    /// Persists this flag to the server. Creates a new flag if unsaved, or
    /// updates the existing one. Requires a flags client (i.e. the flag was
    /// constructed via <c>client.Flags.NewXxx</c> or returned from
    /// <c>client.Flags.GetAsync</c>/<c>ListAsync</c>).
    /// </summary>
    public async Task SaveAsync(CancellationToken ct = default)
    {
        if (!HasCrud)
            throw new InvalidOperationException(
                "Flag was constructed without a client; cannot save. Use client.Flags.NewXxx(...) or fetch via client.Flags.GetAsync(...).");
        var saved = await _evalClient!.SaveFlagInternalAsync(this, ct).ConfigureAwait(false);
        Id = saved.Id;
        Name = saved.Name;
        Default = saved.Default;
        Values = saved.Values;
        Description = saved.Description;
        Environments = saved.Environments;
        CreatedAt = saved.CreatedAt;
        UpdatedAt = saved.UpdatedAt;
    }

    /// <summary>
    /// Adds a rule to an environment. Call <see cref="SaveAsync"/> to persist.
    /// The built rule must include an "environment" key (set via <see cref="Rule.Environment"/>).
    /// </summary>
    /// <param name="builtRule">A rule dict from <see cref="Rule.Build"/>.</param>
    /// <returns>This flag for chaining.</returns>
    public Flag AddRule(Dictionary<string, object?> builtRule)
    {
        if (!builtRule.TryGetValue("environment", out var envObj) || envObj is not string envKey)
            throw new ArgumentException("Built rule must include an 'environment' key.", nameof(builtRule));

        if (!Environments.TryGetValue(envKey, out var envConfig))
        {
            envConfig = new Dictionary<string, object?> { ["enabled"] = true, ["rules"] = new List<object?>() };
            Environments[envKey] = envConfig;
        }

        var rules = envConfig.TryGetValue("rules", out var rulesObj) && rulesObj is List<object?> existingRules
            ? existingRules
            : new List<object?>();

        var ruleForStorage = new Dictionary<string, object?>(builtRule);
        ruleForStorage.Remove("environment");
        rules.Add(ruleForStorage);
        envConfig["rules"] = rules;

        return this;
    }

    /// <summary>
    /// Sets whether an environment is enabled for this flag. Call <see cref="SaveAsync"/> to persist.
    /// </summary>
    /// <param name="envKey">The environment key.</param>
    /// <param name="enabled">Whether the environment is enabled.</param>
    public void SetEnvironmentEnabled(string envKey, bool enabled)
    {
        if (!Environments.TryGetValue(envKey, out var envConfig))
        {
            envConfig = new Dictionary<string, object?>();
            Environments[envKey] = envConfig;
        }
        envConfig["enabled"] = enabled;
    }

    /// <summary>
    /// Sets the default value for a specific environment. Call <see cref="SaveAsync"/> to persist.
    /// </summary>
    /// <param name="envKey">The environment key.</param>
    /// <param name="defaultValue">The default value for the environment.</param>
    public void SetEnvironmentDefault(string envKey, object? defaultValue)
    {
        if (!Environments.TryGetValue(envKey, out var envConfig))
        {
            envConfig = new Dictionary<string, object?>();
            Environments[envKey] = envConfig;
        }
        envConfig["default"] = defaultValue;
    }

    /// <summary>
    /// Clears rules. With <paramref name="environment"/> = <c>null</c>, removes
    /// rules from every environment configured on this flag. Call
    /// <see cref="SaveAsync"/> to persist.
    /// </summary>
    /// <param name="environment">Name of the environment whose rules to remove. When <c>null</c>
    /// (the default), removes rules from every environment configured on this flag.</param>
    public void ClearRules(string? environment = null)
    {
        if (environment is null)
        {
            foreach (var key in Environments.Keys.ToList())
            {
                if (Environments[key] is { } envConfig)
                    envConfig["rules"] = new List<object?>();
            }
        }
        else if (Environments.TryGetValue(environment, out var envConfig))
        {
            envConfig["rules"] = new List<object?>();
        }
    }

    /// <summary>
    /// Sets the flag's default served value. With <paramref name="environment"/>
    /// = <c>null</c>, updates the flag-level default; otherwise, sets the
    /// per-environment default. Call <see cref="SaveAsync"/> to persist.
    /// </summary>
    /// <param name="value">The default value to serve.</param>
    /// <param name="environment">Name of the environment whose default to set. When <c>null</c>
    /// (the default), sets the flag-level base default instead.</param>
    public void SetDefault(object? value, string? environment = null)
    {
        if (environment is null)
        {
            Default = value;
        }
        else
        {
            if (!Environments.TryGetValue(environment, out var envConfig))
            {
                envConfig = new Dictionary<string, object?>();
                Environments[environment] = envConfig;
            }
            envConfig["default"] = value;
        }
    }

    /// <summary>
    /// Clears the per-environment default override on <paramref name="environment"/>.
    /// After clearing, the environment falls back to the flag's base default.
    /// </summary>
    /// <param name="environment">Name of the environment whose default override to clear.</param>
    public void ClearDefault(string environment)
    {
        if (Environments.TryGetValue(environment, out var envConfig))
            envConfig["default"] = null;
    }

    /// <summary>
    /// Enables rule evaluation. With <paramref name="environment"/> = <c>null</c>,
    /// applies to every environment configured on this flag.
    /// </summary>
    /// <param name="environment">Name of the environment to enable. When <c>null</c>
    /// (the default), enables rules in every environment configured on this flag.</param>
    public void EnableRules(string? environment = null)
    {
        if (environment is null)
        {
            foreach (var key in Environments.Keys.ToList())
                SetEnvironmentEnabled(key, true);
        }
        else
        {
            SetEnvironmentEnabled(environment, true);
        }
    }

    /// <summary>
    /// Disables rule evaluation (kill switch). With <paramref name="environment"/> = <c>null</c>,
    /// applies to every environment configured on this flag. When disabled, <see cref="Get"/>
    /// skips rules and returns the env-specific default (or the flag's base default).
    /// </summary>
    /// <param name="environment">Name of the environment to disable. When <c>null</c>
    /// (the default), disables rules in every environment configured on this flag.</param>
    public void DisableRules(string? environment = null)
    {
        if (environment is null)
        {
            foreach (var key in Environments.Keys.ToList())
                SetEnvironmentEnabled(key, false);
        }
        else
        {
            SetEnvironmentEnabled(environment, false);
        }
    }

    /// <summary>Append a constrained value to the flag's values list.</summary>
    /// <param name="name">Human-readable label for the value entry.</param>
    /// <param name="value">The value to allow the flag to serve.</param>
    /// <returns>This flag, so calls can be chained.</returns>
    public Flag AddValue(string name, object? value)
    {
        Values ??= new List<Dictionary<string, object?>>();
        Values.Add(new Dictionary<string, object?> { ["name"] = name, ["value"] = value });
        return this;
    }

    /// <summary>Remove the first values entry whose <c>value</c> field matches.</summary>
    /// <param name="value">The value to remove. Entries are matched on their <c>value</c> field;
    /// the first match is removed and others are left in place.</param>
    /// <returns>This flag, so calls can be chained.</returns>
    public Flag RemoveValue(object? value)
    {
        if (Values is null) return this;
        var idx = Values.FindIndex(v =>
            v.TryGetValue("value", out var existing) && Equals(existing, value));
        if (idx >= 0) Values.RemoveAt(idx);
        return this;
    }

    /// <summary>Set values to <c>null</c> (unconstrained).</summary>
    public void ClearValues()
    {
        Values = null;
    }

    /// <summary>
    /// Deletes this flag from the server. Requires a flags client.
    /// </summary>
    public Task DeleteAsync(CancellationToken ct = default)
    {
        if (!HasCrud || Id is null)
            throw new InvalidOperationException("Flag was constructed without a client or id; cannot delete.");
        return _evalClient!.DeleteAsync(Id, ct);
    }

    /// <summary>
    /// Evaluate this flag and return its current value. Requires a flags
    /// client (i.e. the flag handle was constructed via
    /// <c>client.Flags.XxxFlag(...)</c> or returned from
    /// <c>client.Flags.GetAsync</c> / <c>ListAsync</c>).
    /// </summary>
    /// <param name="context">Optional explicit context override.</param>
    /// <returns>The evaluated value.</returns>
    public object? Get(IReadOnlyList<Context>? context = null)
    {
        if (_evalClient is null)
            throw new InvalidOperationException(
                "Cannot evaluate a flag without a runtime client. Construct the handle via client.Flags.XxxFlag(...).");
        return _evalClient.EvaluateHandle(Id!, Default, context);
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"Flag(Id={Id}, Type={Type}, Default={Default})";
}

/// <summary>Typed flag for boolean values.</summary>
public sealed class BooleanFlag : Flag
{
    internal BooleanFlag(
        FlagsClient? evalClient,
        string? id, string name,
        object? @default, List<Dictionary<string, object?>> values,
        string? description, Dictionary<string, Dictionary<string, object?>> environments,
        DateTime? createdAt, DateTime? updatedAt)
        : base(evalClient, id, name, "BOOLEAN", @default, values, description, environments, createdAt, updatedAt)
    {
    }

    /// <summary>Evaluate the flag and return a bool.</summary>
    /// <param name="context">Optional explicit context override.</param>
    /// <returns>The evaluated boolean value.</returns>
    public new bool Get(IReadOnlyList<Context>? context = null)
    {
        var value = base.Get(context);
        if (value is bool b) return b;
        return Default is bool db ? db : false;
    }
}

/// <summary>Typed flag for string values.</summary>
public sealed class StringFlag : Flag
{
    internal StringFlag(
        FlagsClient? evalClient,
        string? id, string name,
        object? @default, List<Dictionary<string, object?>>? values,
        string? description, Dictionary<string, Dictionary<string, object?>> environments,
        DateTime? createdAt, DateTime? updatedAt)
        : base(evalClient, id, name, "STRING", @default, values, description, environments, createdAt, updatedAt)
    {
    }

    /// <summary>Evaluate the flag and return a string.</summary>
    /// <param name="context">Optional explicit context override.</param>
    /// <returns>The evaluated string value.</returns>
    public new string Get(IReadOnlyList<Context>? context = null)
    {
        var value = base.Get(context);
        if (value is string s) return s;
        return Default as string ?? string.Empty;
    }
}

/// <summary>Typed flag for numeric values.</summary>
public sealed class NumberFlag : Flag
{
    internal NumberFlag(
        FlagsClient? evalClient,
        string? id, string name,
        object? @default, List<Dictionary<string, object?>>? values,
        string? description, Dictionary<string, Dictionary<string, object?>> environments,
        DateTime? createdAt, DateTime? updatedAt)
        : base(evalClient, id, name, "NUMERIC", @default, values, description, environments, createdAt, updatedAt)
    {
    }

    /// <summary>Evaluate the flag and return a number.</summary>
    /// <param name="context">Optional explicit context override.</param>
    /// <returns>The evaluated numeric value.</returns>
    public new double Get(IReadOnlyList<Context>? context = null)
    {
        var value = base.Get(context);
        if (value is double d) return d;
        if (value is int i) return i;
        if (value is long l) return l;
        if (value is float f) return f;
        if (value is decimal dec) return (double)dec;
        return Default is double dd ? dd : 0.0;
    }
}

/// <summary>Typed flag for JSON object values.</summary>
public sealed class JsonFlag : Flag
{
    internal JsonFlag(
        FlagsClient? evalClient,
        string? id, string name,
        object? @default, List<Dictionary<string, object?>>? values,
        string? description, Dictionary<string, Dictionary<string, object?>> environments,
        DateTime? createdAt, DateTime? updatedAt)
        : base(evalClient, id, name, "JSON", @default, values, description, environments, createdAt, updatedAt)
    {
    }

    /// <summary>Evaluate the flag and return a dictionary.</summary>
    /// <param name="context">Optional explicit context override.</param>
    /// <returns>The evaluated dictionary value.</returns>
    public new Dictionary<string, object?> Get(IReadOnlyList<Context>? context = null)
    {
        var value = base.Get(context);
        if (value is Dictionary<string, object?> dict) return dict;
        return Default as Dictionary<string, object?> ?? new Dictionary<string, object?>();
    }
}

/// <summary>
/// Describes a flag change.
/// </summary>
/// <param name="Id">The flag id that changed.</param>
/// <param name="Source">The origin of the change.</param>
/// <param name="Deleted">True when the flag was deleted.</param>
public sealed record FlagChangeEvent(string Id, string Source, bool Deleted = false);

/// <summary>
/// Evaluation statistics for the flags service.
/// </summary>
/// <param name="CacheHits">Number of evaluations served from cache.</param>
/// <param name="CacheMisses">Number of evaluations that required computation.</param>
public sealed record FlagStats(int CacheHits, int CacheMisses);

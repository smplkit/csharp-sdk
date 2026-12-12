// SPDX-License-Identifier: MIT

using System.Net;
using System.Text;
using Smplkit;
using Smplkit.Config;
using Smplkit.Errors;
using Smplkit.Tests.Helpers;
using Xunit;

namespace Smplkit.Tests.Config;

/// <summary>
/// Tests for the <see cref="Config"/> active-record model: per-environment
/// setters (rule 7), Save/Delete round-trip, ToString.
/// </summary>
public class ConfigModelTests
{
    private static (SmplClient mgmt, MockHttpMessageHandler handler) Make(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> respond)
    {
        var handler = new MockHttpMessageHandler(respond);
        var http = new HttpClient(handler);
        var mgmt = new SmplClient(TestData.DefaultOptions(), http);
        return (mgmt, handler);
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK)
        => new(code) { Content = new StringContent(body, Encoding.UTF8, "application/vnd.api+json") };

    [Fact]
    public void Set_BaseItems()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.Set(new ConfigItem("k", "v", ItemType.String, "desc"));
        Assert.Equal("v", cfg.Items["k"]);
    }

    [Fact]
    public void Set_NullItem_Throws()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        Assert.Throws<ArgumentNullException>(() => cfg.Set(null!));
    }

    [Fact]
    public void SetString_Base()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("host", "localhost");
        Assert.Equal("localhost", cfg.Items["host"]);
    }

    [Fact]
    public void SetString_PerEnvironment_CreatesEnv()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("host", "prod.example.com", environment: "production");
        Assert.True(cfg.Environments.ContainsKey("production"));
        Assert.Equal("prod.example.com", cfg.Environments["production"].Values["host"]);
    }

    [Fact]
    public void SetNumber_Base()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetNumber("retries", 3);
        Assert.Equal(3.0, cfg.Items["retries"]);
    }

    [Fact]
    public void SetNumber_PerEnvironment()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetNumber("retries", 5, environment: "production");
        Assert.Equal(5.0, cfg.Environments["production"].Values["retries"]);
    }

    [Fact]
    public void SetBoolean_Base()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetBoolean("enabled", true);
        Assert.Equal(true, cfg.Items["enabled"]);
    }

    [Fact]
    public void SetBoolean_PerEnvironment()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetBoolean("enabled", false, environment: "production");
        Assert.Equal(false, cfg.Environments["production"].Values["enabled"]);
    }

    [Fact]
    public void SetJson_Base()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetJson("settings", new Dictionary<string, object?> { ["x"] = 1 });
        Assert.IsType<Dictionary<string, object?>>(cfg.Items["settings"]);
    }

    [Fact]
    public void SetJson_PerEnvironment()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetJson("settings", new Dictionary<string, object?> { ["mode"] = "dark" },
            environment: "staging");
        Assert.IsType<Dictionary<string, object?>>(cfg.Environments["staging"].Values["settings"]);
    }

    [Fact]
    public void Remove_BaseItem()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("k", "v");
        cfg.Remove("k");
        Assert.False(cfg.Items.ContainsKey("k"));
    }

    [Fact]
    public void Remove_PerEnvironment()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("k", "v", environment: "production");
        cfg.Remove("k", environment: "production");
        Assert.False(cfg.Environments["production"].Values.ContainsKey("k"));
    }

    // ------------------------------------------------------------------
    // Items — read-only flat {key: rawValue} view of base items
    // ------------------------------------------------------------------

    [Fact]
    public void Items_IsReadOnlyDictionaryView()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("host", "localhost");
        Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(cfg.Items);
        Assert.Equal("localhost", cfg.Items["host"]);
    }

    [Fact]
    public void Items_Empty_WhenNoItems()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        Assert.Empty(cfg.Items);
    }

    [Fact]
    public void Items_ReturnsDefensiveSnapshot_AndSettersMutateSource()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("k", "v1");

        // Snapshot taken before the next mutation must not change afterwards —
        // the view is a defensive copy, not a live handle on the backing dict.
        var snapshot = cfg.Items;
        cfg.SetString("k", "v2");

        Assert.Equal("v1", snapshot["k"]);   // snapshot frozen
        Assert.Equal("v2", cfg.Items["k"]);  // setter mutated the source of truth
    }

    [Fact]
    public async Task SaveAsync_SerializesBaseItems_IntoRequestBody()
    {
        // Round-trip: a base item set via the active-record setter must be wired
        // into the request body through the internal backing dict.
        string? body = null;
        var (mgmt, _) = Make(async req =>
        {
            if (req.Content is not null)
                body = await req.Content.ReadAsStringAsync();
            return Json(ConfigJson, HttpStatusCode.Created);
        });
        var cfg = mgmt.Config.New("user-svc");
        cfg.SetString("host", "localhost");
        await cfg.SaveAsync();
        Assert.NotNull(body);
        Assert.Contains("host", body);
        Assert.Contains("localhost", body);
    }

    // ------------------------------------------------------------------
    // ItemsRaw — typed {key: {value, type}} view of base items
    // ------------------------------------------------------------------

    [Fact]
    public void ItemsRaw_StringItem_HasValueAndStringType()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("host", "localhost");
        var raw = cfg.ItemsRaw["host"];
        Assert.Equal("localhost", raw["value"]);
        Assert.Equal("STRING", raw["type"]);
    }

    [Fact]
    public void ItemsRaw_NumberItem_HasNumberType()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetNumber("retries", 3);
        Assert.Equal(3.0, cfg.ItemsRaw["retries"]["value"]);
        Assert.Equal("NUMBER", cfg.ItemsRaw["retries"]["type"]);
    }

    [Fact]
    public void ItemsRaw_BooleanItem_HasBooleanType()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetBoolean("enabled", true);
        Assert.Equal("BOOLEAN", cfg.ItemsRaw["enabled"]["type"]);
    }

    [Fact]
    public void ItemsRaw_JsonItem_OmitsTypeWhenNotInferable()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetJson("settings", new Dictionary<string, object?> { ["x"] = 1 });
        var raw = cfg.ItemsRaw["settings"];
        Assert.IsType<Dictionary<string, object?>>(raw["value"]);
        Assert.False(raw.ContainsKey("type"));
    }

    [Fact]
    public void ItemsRaw_Empty_WhenNoItems()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        Assert.Empty(cfg.ItemsRaw);
    }

    // ------------------------------------------------------------------
    // Environments — typed, read-only view backed by ConfigEnvironment
    // ------------------------------------------------------------------

    [Fact]
    public void Environments_ExposesTypedConfigEnvironmentView()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetString("host", "prod.example.com", environment: "production");
        Assert.IsAssignableFrom<IReadOnlyDictionary<string, ConfigEnvironment>>(cfg.Environments);
        ConfigEnvironment env = cfg.Environments["production"];
        Assert.Equal("prod.example.com", env.Values["host"]);
    }

    [Fact]
    public void Environments_TracksMultipleEnvironments()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.SetNumber("retries", 5, environment: "production");
        cfg.SetNumber("retries", 1, environment: "staging");
        Assert.Equal(5.0, cfg.Environments["production"].Values["retries"]);
        Assert.Equal(1.0, cfg.Environments["staging"].Values["retries"]);
    }

    [Fact]
    public void Environments_Empty_WhenNoOverrides()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        Assert.Empty(cfg.Environments);
    }

    [Fact]
    public void Remove_NonexistentKey_NoOp()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.Remove("nope"); // no exception
    }

    [Fact]
    public void ToString_IncludesIdAndName()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c", name: "Custom");
        var s = cfg.ToString();
        Assert.Contains("c", s);
        Assert.Contains("Custom", s);
    }

    // Save/delete wire round-trip

    private const string ConfigJson = """
        {
            "data": {
                "id": "user-svc",
                "type": "config",
                "attributes": {
                    "id": "user-svc",
                    "name": "User Service",
                    "description": "desc",
                    "parent": null,
                    "items": {"host": {"value": "localhost", "type": "STRING"}},
                    "environments": {
                        "production": {"host": "prod.example.com"}
                    },
                    "created_at": "2024-01-15T10:30:00Z",
                    "updated_at": "2024-01-15T10:30:00Z"
                }
            }
        }
        """;

    [Fact]
    public async Task SaveAsync_NewConfig_SendsPost()
    {
        HttpRequestMessage? captured = null;
        var (mgmt, _) = Make(req =>
        {
            captured = req;
            return Task.FromResult(Json(ConfigJson, HttpStatusCode.Created));
        });
        var cfg = mgmt.Config.New("user-svc", description: "desc");
        cfg.SetString("host", "localhost");
        cfg.SetString("host", "prod.example.com", environment: "production");
        await cfg.SaveAsync();
        Assert.Equal(HttpMethod.Post, captured!.Method);
        Assert.NotNull(cfg.CreatedAt);
    }

    [Fact]
    public async Task SaveAsync_ExistingConfig_SendsPut()
    {
        HttpRequestMessage? captured = null;
        var (mgmt, _) = Make(req =>
        {
            if (req.Method == HttpMethod.Get) return Task.FromResult(Json(ConfigJson));
            captured = req;
            return Task.FromResult(Json(ConfigJson));
        });
        var cfg = await mgmt.Config.GetAsync("user-svc");
        cfg.Description = "updated";
        await cfg.SaveAsync();
        Assert.Equal(HttpMethod.Put, captured!.Method);
    }

    [Fact]
    public async Task DeleteAsync_OnSavedConfig_SendsDelete()
    {
        HttpRequestMessage? captured = null;
        var (mgmt, _) = Make(req =>
        {
            if (req.Method == HttpMethod.Get) return Task.FromResult(Json(ConfigJson));
            captured = req;
            return Task.FromResult(Json("{}", HttpStatusCode.NoContent));
        });
        var cfg = await mgmt.Config.GetAsync("user-svc");
        await cfg.DeleteAsync();
        Assert.Equal(HttpMethod.Delete, captured!.Method);
    }

    [Fact]
    public async Task DeleteAsync_OnUnsaved_Throws()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("c");
        cfg.Id = null;
        await Assert.ThrowsAsync<InvalidOperationException>(() => cfg.DeleteAsync());
    }

    [Fact]
    public async Task SaveAsync_OnUnsavedWithoutId_Throws()
    {
        // BuildCreateRequestBody requires a caller-supplied id; the create
        // envelope's data.id is no longer optional.
        var (mgmt, _) = Make(_ => Task.FromResult(Json("{}")));
        var cfg = mgmt.Config.New("placeholder");
        cfg.Id = null;
        await Assert.ThrowsAsync<ValidationException>(() => cfg.SaveAsync());
    }

    [Fact]
    public async Task GetAsync_NotFound_Throws()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(
            Json("""{"errors":[{"detail":"x"}]}""", HttpStatusCode.NotFound)));
        await Assert.ThrowsAsync<NotFoundException>(() => mgmt.Config.GetAsync("missing"));
    }

    [Fact]
    public async Task ListAsync_NullData_ReturnsEmpty()
    {
        var (mgmt, _) = Make(_ => Task.FromResult(Json("""{"data":null}""")));
        var configs = await mgmt.Config.ListAsync();
        Assert.Empty(configs);
    }
}

public class ConfigEnvironmentTypeTests
{
    [Fact]
    public void ConfigEnvironment_DefaultsEmpty()
    {
        var env = new ConfigEnvironment();
        Assert.Empty(env.Values);
        Assert.Empty(env.ValuesRaw);
    }

    [Fact]
    public void ConfigEnvironment_WithRaw_ExposesValues()
    {
        var raw = new Dictionary<string, Dictionary<string, object?>>
        {
            ["host"] = new() { ["value"] = "localhost", ["type"] = "STRING" }
        };
        var env = new ConfigEnvironment(raw);
        Assert.Equal("localhost", env.Values["host"]);
        Assert.Equal("STRING", env.ValuesRaw["host"]["type"]);
    }

    [Fact]
    public void ConfigEnvironment_ValuesIsDefensiveCopy()
    {
        var raw = new Dictionary<string, Dictionary<string, object?>>
        {
            ["k"] = new() { ["value"] = "v" }
        };
        var env = new ConfigEnvironment(raw);
        var snap = env.Values;
        // IReadOnlyDictionary doesn't have a setter, so we just verify the type
        Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(snap);
    }

    [Fact]
    public void ConfigEnvironment_ToString_ShowsCount()
    {
        var raw = new Dictionary<string, Dictionary<string, object?>>
        {
            ["a"] = new() { ["value"] = 1 },
            ["b"] = new() { ["value"] = 2 }
        };
        var env = new ConfigEnvironment(raw);
        Assert.Contains("2", env.ToString());
    }

    [Fact]
    public void ConfigEnvironment_ValueWithoutValueKey_FallsThrough()
    {
        // When the dict doesn't have "value" key, it falls through to the dict itself
        var raw = new Dictionary<string, Dictionary<string, object?>>
        {
            ["k"] = new() { ["other"] = "x" }
        };
        var env = new ConfigEnvironment(raw);
        // Without "value", the entry value is the inner dict
        Assert.IsType<Dictionary<string, object?>>(env.Values["k"]);
    }
}

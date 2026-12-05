using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RepFinance.Api.Tests.Infrastructure;

/// <summary>
/// Every test starts with an empty database, signed in as the platform admin (the first account) and with one house.
/// Calls to house endpoints are written as before ("/api/residents") and go to that house
/// ("/api/houses/{id}/residents"): see <see cref="HouseRouteHandler"/>.
/// </summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(ApiFactory factory) : IAsyncLifetime
{
    public const string AdminEmail = "admin@teste.dev";
    public const string Password = "senha-de-teste-1";

    /// <summary>Same JSON rules as the API: camelCase and enums as strings.</summary>
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HouseRouteHandler _houseRoute = new();

    protected HttpClient Client => _client ??= NewClient(_houseRoute);
    private HttpClient? _client;

    /// <summary>The house the test works in.</summary>
    protected Guid HouseId => _houseRoute.HouseId;

    public async Task InitializeAsync()
    {
        await factory.ResetDatabaseAsync();
        await PostAsync<object>("/api/auth/register", new { name = "Admin", email = AdminEmail, password = Password });
        (await Client.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = Password }, Json)).EnsureSuccessStatusCode();
        _houseRoute.HouseId = (await PostAsync<HouseRef>("/api/houses", new { name = "Casa de teste" })).Id;

        // The test house also imports the old VaiDaNada spreadsheet (the importer tests use it)
        (await Client.PutAsJsonAsync($"/api/admin/houses/{HouseId}/features", new { legacySpreadsheetImport = true }, Json)).EnsureSuccessStatusCode();
    }

    /// <summary>Another browser: its own cookies, optionally pointing at another house.</summary>
    protected HttpClient NewClient(HouseRouteHandler? houseRoute = null)
    {
        var client = factory.CreateDefaultClient(new CookieContainerHandler(), houseRoute ?? new HouseRouteHandler());
        client.DefaultRequestHeaders.Add("X-Requested-With", "tests");
        return client;
    }

    private sealed record HouseRef(Guid Id);

    public Task DisposeAsync() => Task.CompletedTask;

    protected async Task<T> PostAsync<T>(string url, object? body = null)
    {
        var response = await Client.PostAsJsonAsync(url, body ?? new { }, Json);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    protected async Task<T> PutAsync<T>(string url, object body)
    {
        var response = await Client.PutAsJsonAsync(url, body, Json);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    protected async Task<T> GetAsync<T>(string url)
    {
        var response = await Client.GetAsync(url);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>Like EnsureSuccessStatusCode, but shows the Problem Details body when a test fails.</summary>
    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new HttpRequestException($"{(int)response.StatusCode} {response.StatusCode}: {body}");
        }
    }
}

/// <summary>"/api/residents" → "/api/houses/{HouseId}/residents" (auth, admin and the house list itself stay as they are).</summary>
public sealed class HouseRouteHandler : DelegatingHandler
{
    public Guid HouseId { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
        if (HouseId != Guid.Empty && path.StartsWith("/api/", StringComparison.Ordinal)
            && !path.StartsWith("/api/auth", StringComparison.Ordinal) && !path.StartsWith("/api/houses", StringComparison.Ordinal)
            && !path.StartsWith("/api/admin", StringComparison.Ordinal) && !path.StartsWith("/api/invites", StringComparison.Ordinal))
        {
            var builder = new UriBuilder(uri) { Path = $"/api/houses/{HouseId}/{path["/api/".Length..]}" };
            request.RequestUri = builder.Uri;
        }

        return base.SendAsync(request, cancellationToken);
    }
}


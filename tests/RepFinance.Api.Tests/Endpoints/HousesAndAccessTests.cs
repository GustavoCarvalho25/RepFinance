using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Auth;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.Houses;
using RepFinance.Application.Residents;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Accounts, houses and who can see what: each house only ever sees its own data.</summary>
public class HousesAndAccessTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task TheFirstAccount_IsThePlatformAdmin_AndTheNextOnesWaitForApproval()
    {
        // Arrange: the admin was created by the test base
        var me = await GetAsync<MeDto>("/api/auth/me");

        // Act
        var newcomer = NewClient();
        var signUp = await newcomer.PostAsJsonAsync("/api/auth/register", new { name = "Bia", email = "bia@teste.dev", password = Password }, Json);
        var signIn = await newcomer.PostAsJsonAsync("/api/auth/login", new { email = "bia@teste.dev", password = Password }, Json);

        // Assert
        me.IsPlatformAdmin.Should().BeTrue();
        me.Status.Should().Be("Active");
        me.Houses.Should().ContainSingle(h => h.Name == "Casa de teste" && h.Role == "Treasurer");
        signUp.StatusCode.Should().Be(HttpStatusCode.OK);
        signIn.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await newcomer.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EachHouse_OnlySeesItsOwnData()
    {
        // Arrange: a resident in the test house, and a second house
        await PostAsync<ResidentDto>("/api/residents", new { name = "Ana" });
        var other = await PostAsync<HouseDto>("/api/houses", new { name = "Casa da Praia" });
        var otherHouse = NewClientSignedIn(other.Id);

        // Act
        await otherHouse.PostAsJsonAsync("/api/residents", new { name = "Beto" }, Json);
        var here = await GetAsync<List<ResidentDto>>("/api/residents");
        var there = await otherHouse.GetFromJsonAsync<List<ResidentDto>>("/api/residents", Json);

        // Assert
        here.Select(r => r.Name).Should().Equal("Ana");
        there!.Select(r => r.Name).Should().Equal("Beto");
        (await GetAsync<List<HouseDto>>("/api/houses")).Select(h => h.Name).Should().BeEquivalentTo(["Casa de teste", "Casa da Praia"]);
    }

    [Fact]
    public async Task TheOldSpreadsheetImporter_IsOnlyForTheHousesTheAdminAllowed()
    {
        // Arrange: a new house, without the feature
        var other = await PostAsync<HouseDto>("/api/houses", new { name = "Casa Nova" });
        var client = NewClientSignedIn(other.Id);
        var form = new MultipartFormDataContent { { new ByteArrayContent([1, 2, 3]), "file", "planilha.xlsx" } };

        // Act
        var response = await client.PostAsync("/api/imports/spreadsheet/preview", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        other.LegacySpreadsheetImport.Should().BeFalse();
    }

    [Fact]
    public async Task WithoutSigningIn_OrWithoutTheHeader_NothingHappens()
    {
        var anonymous = factory.CreateClient();

        (await anonymous.GetAsync($"/api/houses/{HouseId}/residents")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = Password }, Json))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest); // no X-Requested-With: blocked before anything else
    }

    [Fact]
    public async Task SomeoneWhoIsNotAMember_CannotOpenTheHouse()
    {
        // Arrange: a second active account (approved straight in the database, as the admin screen will do)
        var stranger = NewClient();
        await stranger.PostAsJsonAsync("/api/auth/register", new { name = "Caio", email = "caio@teste.dev", password = Password }, Json);
        await factory.ActivateAsync("caio@teste.dev");
        (await stranger.PostAsJsonAsync("/api/auth/login", new { email = "caio@teste.dev", password = Password }, Json)).EnsureSuccessStatusCode();

        // Act
        var response = await stranger.GetAsync($"/api/houses/{HouseId}/residents");
        var houses = await stranger.GetFromJsonAsync<List<HouseDto>>("/api/houses", Json);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        houses.Should().BeEmpty();
    }

    /// <summary>The admin, in another browser, working in another house.</summary>
    private HttpClient NewClientSignedIn(Guid houseId)
    {
        var client = NewClient(new HouseRouteHandler { HouseId = houseId });
        client.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = Password }, Json).GetAwaiter().GetResult().EnsureSuccessStatusCode();
        return client;
    }
}

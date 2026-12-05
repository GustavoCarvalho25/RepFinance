using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Admin;
using RepFinance.Api.Auth;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.Houses;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>The platform admin lets people in, puts them in houses and blocks them; nobody else can.</summary>
public class PlatformAdminTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ApprovingSomeone_AndPuttingThemInAHouse_GivesThemAccessToIt()
    {
        // Arrange: Bia signs up and waits
        var bia = NewClient(new HouseRouteHandler { HouseId = HouseId });
        await bia.PostAsJsonAsync("/api/auth/register", new { name = "Bia", email = "bia@teste.dev", password = Password }, Json);
        var pending = (await GetAsync<List<AdminUserDto>>("/api/admin/users")).First();

        // Act
        await PostAsync<AdminUserDto>($"/api/admin/users/{pending.Id}/approve");
        var house = await PostAsync<AdminHouseDto>($"/api/admin/houses/{HouseId}/members", new { email = "bia@teste.dev", role = "Treasurer" });
        (await bia.PostAsJsonAsync("/api/auth/login", new { email = "bia@teste.dev", password = Password }, Json)).EnsureSuccessStatusCode();

        // Assert
        pending.Name.Should().Be("Bia");
        pending.Status.Should().Be("Pending");
        house.Members.Select(m => m.Name).Should().BeEquivalentTo(["Admin", "Bia"]);
        (await bia.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await bia.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden); // not an admin

        // Blocking takes effect at the next request, even with the cookie still there
        await PostAsync<AdminUserDto>($"/api/admin/users/{pending.Id}/block");
        (await bia.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TheAdmin_CannotBlockOrDemoteThemselves()
    {
        var me = await GetAsync<MeDto>("/api/auth/me");

        (await Client.PostAsync($"/api/admin/users/{me.Id}/block", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Client.PutAsJsonAsync($"/api/admin/users/{me.Id}/platform-admin", new { isPlatformAdmin = false }, Json))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TheTreasurer_ChoosesTheHouseColors()
    {
        // Act
        var house = await PutAsync<HouseDto>($"/api/houses/{HouseId}/colors", new { primaryColor = "#1E7A4F", sidebarColor = "#0F2A1E" });
        var invalid = await Client.PutAsJsonAsync($"/api/houses/{HouseId}/colors", new { primaryColor = "verde" }, Json);
        var reset = await PutAsync<HouseDto>($"/api/houses/{HouseId}/colors", new { primaryColor = (string?)null, sidebarColor = (string?)null });

        // Assert
        house.PrimaryColor.Should().Be("#1e7a4f");
        house.SidebarColor.Should().Be("#0f2a1e");
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        reset.PrimaryColor.Should().BeNull();
    }
}

using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Admin;
using RepFinance.Api.Auth;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Passing the treasurer role on, and months deleted by a treasurer that only the platform admin still sees.</summary>
public class TreasurersAndDeletedMonthsTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ATreasurer_CanHandTheRoleOn_AndStepDownOnlyWhileAnotherRemains()
    {
        // Arrange: Bia joins the house through the general invite
        var link = await PostAsync<InviteLinkDto>("/api/house-invites");
        var bia = NewClient(new HouseRouteHandler { HouseId = HouseId });
        (await bia.PostAsJsonAsync($"/api/invites/{link.Token}/accept", new { email = "bia@teste.dev", password = Password, name = "Bia" }, Json))
            .EnsureSuccessStatusCode();
        var members = await GetAsync<List<HouseMemberDto>>("/api/members");
        var me = members.Single(m => m.Email == AdminEmail);
        var biaId = members.Single(m => m.Email == "bia@teste.dev").UserId;

        // Act + Assert: alone, I cannot step down
        (await Client.PutAsJsonAsync($"/api/members/{me.UserId}/treasurer", new { isTreasurer = false }, Json))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Bia becomes treasurer: she opens the treasurer screens
        await PutAsync<List<HouseMemberDto>>($"/api/members/{biaId}/treasurer", new { isTreasurer = true });
        (await bia.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Now I can step down (no resident linked: I wait as a guest)
        var after = await PutAsync<List<HouseMemberDto>>($"/api/members/{me.UserId}/treasurer", new { isTreasurer = false });
        after.Single(m => m.UserId == me.UserId).Role.Should().Be("Guest");
        after.Single(m => m.UserId == biaId).Role.Should().Be("Treasurer");
    }

    [Fact]
    public async Task ADeletedMonth_DisappearsFromTheHouse_ButTheAdminCanBringItBack()
    {
        // Arrange
        var november = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = "2026-11" });

        // Act: the treasurer deletes it
        (await Client.DeleteAsync("/api/billing-periods/2026-11")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Assert: gone from the house, still in the admin screen with when it was deleted
        (await GetAsync<List<BillingPeriodSummaryDto>>("/api/billing-periods")).Should().BeEmpty();
        var months = await GetAsync<List<AdminMonthDto>>($"/api/admin/houses/{HouseId}/months");
        months.Should().ContainSingle(m => m.Id == november.Id && m.DeletedAt != null && m.DeletedBy == "Admin");

        // The admin brings it back
        await PostAsync<List<AdminMonthDto>>($"/api/admin/houses/{HouseId}/months/{november.Id}/restore");
        (await GetAsync<List<BillingPeriodSummaryDto>>("/api/billing-periods")).Should().ContainSingle(m => m.ReferenceMonth == "2026-11");

        // ... or erases it for good
        var erased = await Client.DeleteAsync($"/api/admin/houses/{HouseId}/months/{november.Id}");
        erased.StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetAsync<List<AdminMonthDto>>($"/api/admin/houses/{HouseId}/months")).Should().BeEmpty();
    }
}

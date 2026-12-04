using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Auth;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Portal;
using RepFinance.Application.Purchases;
using RepFinance.Application.Residents;
using RepFinance.Application.Rooms;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>
/// Invite → the resident signs up → sends purchases in the portal. A purchase goes into the open month;
/// after the month was sent to the residents, it waits for the next one. The treasurer can take any out (kept as removed).
/// </summary>
public class ResidentPortalTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task AResidentInvited_SendsPurchases_ThatGoIntoTheRightMonth()
    {
        // Arrange: Ana lives in the house; November is open
        var ana = await PostAsync<ResidentDto>("/api/residents", new { name = "Ana" });
        var room = await PostAsync<RoomDto>("/api/rooms", new { name = "Suíte", score = 8m, capacity = 1 });
        await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = "2026-11" });
        await PostAsync<BillingPeriodDto>("/api/billing-periods/2026-11/occupancies", new { residentId = ana.Id, roomId = room.Id });
        var link = await PostAsync<InviteLinkDto>($"/api/residents/{ana.Id}/invite");

        // Act 1: Ana opens the link and creates her account
        var anaClient = NewClient(new HouseRouteHandler { HouseId = HouseId });
        var info = await anaClient.GetFromJsonAsync<InviteInfoDto>($"/api/invites/{link.Token}", Json);
        var accept = await anaClient.PostAsJsonAsync($"/api/invites/{link.Token}/accept",
            new { email = "ana@teste.dev", password = Password, name = "Ana" }, Json);

        // Assert 1: she is in, as a resident, without waiting for the platform admin
        info!.ResidentName.Should().Be("Ana");
        accept.StatusCode.Should().Be(HttpStatusCode.OK);
        var portal = await anaClient.GetFromJsonAsync<PortalDto>("/api/portal", Json);
        portal!.Name.Should().Be("Ana");
        portal.PurchasesGoTo.Should().Be("2026-11");
        (await anaClient.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.Forbidden); // treasurer screens
        (await anaClient.PostAsJsonAsync($"/api/invites/{link.Token}/accept", new { email = "x@teste.dev", password = Password, name = "X" }, Json))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity); // a link works once

        // Act 2: a purchase while November is open goes straight into it
        var cable = await SendAsync(anaClient, "Cabo de rede", 58m);
        var november = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-11");

        // Assert 2
        cable.Status.Should().Be("Included");
        cable.Month.Should().Be("2026-11");
        november.Expenses.Should().ContainSingle(e => e.Description == "Cabo de rede" && e.Source == "Resident" && e.PaidByResidentName == "Ana");

        // Act 3: November is sent to the residents; a new purchase waits for December
        await PostAsync<object>("/api/billing-periods/2026-11/expenses", new { category = "Rent", description = "Aluguel", amount = 1000m });
        await PostAsync<BillingPeriodDto>("/api/billing-periods/2026-11/publish");
        var groceries = await SendAsync(anaClient, "Compras", 40m);
        var december = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = "2026-12" });

        // Assert 3
        groceries.Status.Should().Be("Pending");
        december.Expenses.Should().ContainSingle(e => e.Description == "Compras" && e.PaidByResidentName == "Ana");

        // Act 4: the treasurer takes it out (soft delete)
        var removed = await PostAsync<PurchaseDto>($"/api/purchases/{groceries.Id}/remove", new { reason = "Já estava no mês passado" });

        // Assert 4: it leaves December but stays on record
        removed.Status.Should().Be("Removed");
        removed.RemovalReason.Should().Be("Já estava no mês passado");
        (await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-12")).Expenses.Should().NotContain(e => e.Description == "Compras");
        (await GetAsync<List<PurchaseDto>>("/api/purchases")).Should().HaveCount(2);
        (await anaClient.GetFromJsonAsync<PortalDto>("/api/portal", Json))!.Purchases.Should().Contain(p => p.Id == groceries.Id && p.Status == "Removed");

        // Act 5: removed by mistake (straight from the expenses grid) → back with one click
        var again = await PostAsync<PurchaseDto>($"/api/purchases/{groceries.Id}/include?month=2026-12");
        again.Status.Should().Be("Included");
        again.RemovalReason.Should().BeNull();
        var decemberAgain = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-12");
        decemberAgain.Expenses.Should().ContainSingle(e => e.Description == "Compras");

        // Deleting that expense in the closing grid keeps the purchase, out of the expenses
        await Client.DeleteAsync($"/api/billing-periods/2026-12/expenses/{decemberAgain.Expenses.Single(e => e.Description == "Compras").Id}");
        (await GetAsync<List<PurchaseDto>>("/api/purchases")).Single(p => p.Id == groceries.Id).Status.Should().Be("Removed");
    }

    [Fact]
    public async Task TheTreasurer_CanBeAResidentToo_ByLinkingTheirAccount()
    {
        // Arrange: the treasurer lives in the house as "Buzz"
        var buzz = await PostAsync<ResidentDto>("/api/residents", new { name = "Buzz" });
        var me = (await GetAsync<List<HouseMemberDto>>("/api/members")).Single();
        (await Client.GetAsync("/api/portal")).StatusCode.Should().Be(HttpStatusCode.Forbidden); // not linked yet

        // Act
        var linked = await PutAsync<ResidentDto>($"/api/residents/{buzz.Id}/account", new { userId = me.UserId });
        var portal = await GetAsync<PortalDto>("/api/portal");
        var members = await GetAsync<List<HouseMemberDto>>("/api/members");

        // Assert
        linked.HasAccess.Should().BeTrue();
        portal.Name.Should().Be("Buzz");
        members.Single().ResidentName.Should().Be("Buzz");

        // An account that is not in the house cannot be linked
        var stranger = await Client.PutAsJsonAsync($"/api/residents/{buzz.Id}/account", new { userId = Guid.NewGuid() }, Json);
        stranger.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AGeneralHouseInvite_JoinsAsGuest_UntilTheTreasurerSaysWhichResidentTheyAre()
    {
        // Arrange
        var caio = await PostAsync<ResidentDto>("/api/residents", new { name = "Caio" });
        var link = await PostAsync<InviteLinkDto>("/api/house-invites");
        var guest = NewClient(new HouseRouteHandler { HouseId = HouseId });

        // Act 1: someone joins through the general link
        var info = await guest.GetFromJsonAsync<InviteInfoDto>($"/api/invites/{link.Token}", Json);
        (await guest.PostAsJsonAsync($"/api/invites/{link.Token}/accept", new { email = "caio@teste.dev", password = Password, name = "Caio" }, Json))
            .EnsureSuccessStatusCode();

        // Assert 1: in the house, but sees nothing yet
        info!.ResidentName.Should().BeNull();
        var member = (await GetAsync<List<HouseMemberDto>>("/api/members")).Single(m => m.Email == "caio@teste.dev");
        member.Role.Should().Be("Guest");
        (await guest.GetAsync("/api/portal")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await guest.GetAsync("/api/residents")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Act 2: the treasurer links the account to Caio
        await PutAsync<ResidentDto>($"/api/residents/{caio.Id}/account", new { userId = member.UserId });

        // Assert 2: now a resident, with the portal
        (await GetAsync<List<HouseMemberDto>>("/api/members")).Single(m => m.Email == "caio@teste.dev").Role.Should().Be("Resident");
        (await guest.GetFromJsonAsync<PortalDto>("/api/portal", Json))!.Name.Should().Be("Caio");

        // Unlinking sends them back to waiting
        await PutAsync<ResidentDto>($"/api/residents/{caio.Id}/account", new { userId = (Guid?)null });
        (await GetAsync<List<HouseMemberDto>>("/api/members")).Single(m => m.Email == "caio@teste.dev").Role.Should().Be("Guest");
    }

    private static async Task<PurchaseDto> SendAsync(HttpClient client, string description, decimal amount)
    {
        var response = await client.PostAsJsonAsync("/api/portal/purchases",
            new { description, amount, purchasedOn = "2026-11-20", category = "Groceries" }, Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PurchaseDto>(Json))!;
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Web;
using RepFinance.Api.Tests.Infrastructure;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Forgot password: a link (by e-mail, or made by the admin) that sets a new password once.</summary>
public class PasswordResetTests(ApiFactory factory) : ApiTestBase(factory)
{
    private sealed record LinkDto(string Link);

    [Fact]
    public async Task TheResetLink_SetsANewPassword_Once()
    {
        // Arrange: the admin makes a link for their own account (same token the e-mail carries)
        var me = await GetAsync<RepFinance.Api.Auth.MeDto>("/api/auth/me");
        var link = (await PostAsync<LinkDto>($"/api/admin/users/{me.Id}/reset-link")).Link;
        var query = HttpUtility.ParseQueryString(new Uri(link).Query);
        var anonymous = NewClient();

        // Act
        var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password",
            new { email = query["email"], token = query["token"], password = "senha-nova-123" }, Json);
        var again = await anonymous.PostAsJsonAsync("/api/auth/reset-password",
            new { email = query["email"], token = query["token"], password = "outra-senha-123" }, Json);
        var oldPassword = await anonymous.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = Password }, Json);
        var newPassword = await anonymous.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password = "senha-nova-123" }, Json);

        // Assert
        link.Should().Contain("/redefinir-senha?email=");
        reset.StatusCode.Should().Be(HttpStatusCode.NoContent);
        again.StatusCode.Should().Be(HttpStatusCode.BadRequest); // the token dies with the password change
        oldPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        newPassword.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ForgotPassword_AnswersTheSame_WhetherTheEmailExistsOrNot()
    {
        var anonymous = NewClient();

        (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = AdminEmail }, Json)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = "ninguem@teste.dev" }, Json)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}

using System.Net;
using System.Net.Http.Json;
using MediGuard.Tests.Support;

namespace MediGuard.Tests.Web;

/// <summary>Account administration through the real pages: creation, disabling and its effect on sign-in.</summary>
public class AdministrationTests(MediGuardWebFactory factory) : IClassFixture<MediGuardWebFactory>
{
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string formPage, string action, Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await MediGuardWebFactory.GetAntiforgeryTokenAsync(client, formPage);
        return await client.PostAsync(action, new FormUrlEncodedContent(fields));
    }

    private async Task<string> CreateUserAsync(HttpClient admin, string email, string role, string organisationName)
    {
        var page = await admin.GetStringAsync("/Admin/CreateUser", _ct);
        var organisationId = System.Text.RegularExpressions.Regex.Match(page, $"<option value=\"(\\d+)\">{organisationName} \\(").Groups[1].Value;

        var response = await PostFormAsync(admin, "/Admin/CreateUser", "/Admin/CreateUser", new()
        {
            ["Form.DisplayName"] = "Temporary Reviewer",
            ["Form.Email"] = email,
            ["Form.OrganisationId"] = organisationId,
            ["Form.Role"] = role,
            ["Form.Password"] = MediGuardWebFactory.Password
        });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var users = await admin.GetStringAsync("/Admin/Users", _ct);
        return System.Text.RegularExpressions.Regex.Match(users, $"{System.Text.RegularExpressions.Regex.Escape(email)}[\\s\\S]*?/Admin/DisableUser/([^\"]+)\"").Groups[1].Value;
    }

    [Fact]
    public async Task A_disabled_account_cannot_sign_in_until_it_is_enabled_again()
    {
        var admin = await factory.SignInAsync(MediGuardWebFactory.AdminEmail);
        var userId = await CreateUserAsync(admin, "leaver@cityhospital.test", "Reviewer", "City General Hospital");
        await factory.SignInAsync("leaver@cityhospital.test");

        var disable = await PostFormAsync(admin, "/Admin/Users", $"/Admin/DisableUser/{userId}", []);
        Assert.Equal(HttpStatusCode.Redirect, disable.StatusCode);
        Assert.Contains("Disabled", await admin.GetStringAsync("/Admin/Users", _ct));

        await Assert.ThrowsAsync<InvalidOperationException>(() => factory.SignInAsync("leaver@cityhospital.test"));
        var token = await factory.CreateClient().PostAsJsonAsync("/api/auth/token",
            new { email = "leaver@cityhospital.test", password = MediGuardWebFactory.Password }, _ct);
        Assert.Equal(HttpStatusCode.Unauthorized, token.StatusCode);

        await PostFormAsync(admin, "/Admin/Users", $"/Admin/EnableUser/{userId}", []);
        await factory.SignInAsync("leaver@cityhospital.test");

        var audit = await admin.GetStringAsync("/Admin/Audit?filter=User.", _ct);
        Assert.Contains("User.Disabled", audit);
        Assert.Contains("User.Enabled", audit);
    }

    [Fact]
    public async Task A_role_that_does_not_fit_the_organisation_is_refused()
    {
        var admin = await factory.SignInAsync(MediGuardWebFactory.AdminEmail);
        var page = await admin.GetStringAsync("/Admin/CreateUser", _ct);
        var acmeId = System.Text.RegularExpressions.Regex.Match(page, "<option value=\"(\\d+)\">Acme Pharmaceuticals \\(").Groups[1].Value;

        var response = await PostFormAsync(admin, "/Admin/CreateUser", "/Admin/CreateUser", new()
        {
            ["Form.DisplayName"] = "Wrong Role",
            ["Form.Email"] = "wrong-role@acme-pharma.test",
            ["Form.OrganisationId"] = acmeId,
            ["Form.Role"] = "Pharmacist",
            ["Form.Password"] = MediGuardWebFactory.Password
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("not available to a PharmaceuticalCompany organisation", await response.Content.ReadAsStringAsync(_ct));
        Assert.DoesNotContain("wrong-role@acme-pharma.test", await admin.GetStringAsync("/Admin/Users", _ct));
    }

    [Theory]
    [InlineData(MediGuardWebFactory.CityPharmacist)]
    [InlineData(MediGuardWebFactory.AcmeScreener)]
    public async Task Organisation_users_cannot_use_account_administration(string email)
    {
        var client = await factory.SignInAsync(email);

        var response = await PostFormAsync(client, "/Catalogue", "/Admin/DisableUser/anything", []);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location!.PathAndQuery);
    }
}

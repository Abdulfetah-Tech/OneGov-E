using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OneGov.Domain.Identity;

namespace OneGov.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class StaffAdminTests(PostgresApiFixture fixture)
{
    private const string Admin = "/api/v1/admin";

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string> ProblemType(HttpResponseMessage response) =>
        (await Json(response)).GetProperty("type").GetString()!;

    private static Task<HttpResponseMessage> AssignAsync(TestSession admin, Guid userId, string? role, Guid? agencyId = null) =>
        admin.Client.PutAsJsonAsync($"{Admin}/users/{userId}/assignment", new { role, agencyId });

    private static async Task<List<Guid>> StaffIdsAsync(TestSession admin)
    {
        var response = await admin.Client.GetAsync($"{Admin}/staff");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).ToList();
    }

    private static async Task<List<string?>> RolesOfAsync(TestSession who) =>
        (await Json(await who.Client.GetAsync("/api/v1/me"))).GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToList();

    private async Task<TestSession> AgencyAdminAsync(Guid? agency = null) =>
        await TestUsers.StaffAsync(fixture, Roles.AgencyAdmin, agency ?? await TestUsers.TaxAgencyAsync(fixture));

    private Task<TestSession> PlatformAdminAsync() => TestUsers.StaffAsync(fixture, Roles.PlatformAdmin, agencyId: null);

    private async Task<HttpResponseMessage> LoginAsync(string email) =>
        await fixture.Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = TestUsers.Password });

    /// <summary>The roles and agency written into an access token, which is what the rest of the API trusts.</summary>
    private static (List<string> Roles, Guid? Agency) ClaimsInToken(string token)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=');
        using var json = JsonDocument.Parse(Convert.FromBase64String(payload));
        var role = json.RootElement.GetProperty("role");
        var roles = role.ValueKind == JsonValueKind.Array
            ? role.EnumerateArray().Select(r => r.GetString()!).ToList()
            : [role.GetString()!];
        Guid? agency = json.RootElement.TryGetProperty("agency", out var a) ? a.GetGuid() : null;
        return (roles, agency);
    }

    [Fact]
    public async Task An_agency_administrator_sees_only_their_own_agencys_staff_and_a_platform_administrator_sees_all()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var agencyAdmin = await AgencyAdminAsync(taxAgency);
        var ownOfficer = await TestUsers.StaffAsync(fixture, Roles.Officer, taxAgency);
        var otherOfficer = await TestUsers.StaffAsync(fixture, Roles.Officer, await TestUsers.OtherAgencyAsync(fixture));
        var platform = await PlatformAdminAsync();

        var seenByAgencyAdmin = await StaffIdsAsync(agencyAdmin);
        Assert.Contains(ownOfficer.UserId, seenByAgencyAdmin);
        Assert.DoesNotContain(otherOfficer.UserId, seenByAgencyAdmin);

        var seenByPlatform = await StaffIdsAsync(platform);
        Assert.Contains(ownOfficer.UserId, seenByPlatform);
        Assert.Contains(otherOfficer.UserId, seenByPlatform);
    }

    [Fact]
    public async Task Only_administrators_with_a_second_factor_can_use_the_admin_endpoints()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var officer = await TestUsers.StaffAsync(fixture, Roles.Officer, taxAgency);
        var citizen = await TestUsers.CitizenAsync(fixture);
        var adminWithoutMfa = await TestUsers.StaffAsync(fixture, Roles.AgencyAdmin, taxAgency, withMfa: false);
        var anonymous = fixture.Factory.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await officer.Client.GetAsync($"{Admin}/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await citizen.Client.GetAsync($"{Admin}/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminWithoutMfa.Client.GetAsync($"{Admin}/staff")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Admin}/staff")).StatusCode);
    }

    [Fact]
    public async Task A_registered_person_can_be_found_by_exact_email()
    {
        var admin = await AgencyAdminAsync();
        var citizen = await TestUsers.CitizenAsync(fixture);

        var found = await admin.Client.GetAsync($"{Admin}/users/lookup?email={Uri.EscapeDataString(citizen.Email)}");
        var missing = await admin.Client.GetAsync($"{Admin}/users/lookup?email=nobody-{Guid.NewGuid():N}@example.test");

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var person = await Json(found);
        Assert.Equal(citizen.UserId, person.GetProperty("id").GetGuid());
        Assert.Equal(JsonValueKind.Null, person.GetProperty("role").ValueKind);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task An_agency_administrator_makes_a_citizen_an_officer_of_their_agency_and_can_take_it_back()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var admin = await AgencyAdminAsync(taxAgency);
        var person = await TestUsers.CitizenAsync(fixture);

        // The agency may be left out: an agency administrator always works inside their own.
        Assert.Equal(HttpStatusCode.OK, (await AssignAsync(admin, person.UserId, Roles.Officer)).StatusCode);
        var profile = await Json(await person.Client.GetAsync("/api/v1/me"));
        var roles = profile.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToList();
        Assert.Contains(Roles.Officer, roles);
        Assert.Contains(Roles.Citizen, roles);
        Assert.Equal(taxAgency, profile.GetProperty("agencyId").GetGuid());
        Assert.Contains(person.UserId, await StaffIdsAsync(admin));

        Assert.Equal(HttpStatusCode.OK, (await AssignAsync(admin, person.UserId, role: null)).StatusCode);
        var after = await Json(await person.Client.GetAsync("/api/v1/me"));
        Assert.DoesNotContain(Roles.Officer, after.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal(JsonValueKind.Null, after.GetProperty("agencyId").ValueKind);
        Assert.DoesNotContain(person.UserId, await StaffIdsAsync(admin));
    }

    [Fact]
    public async Task Changing_a_role_replaces_the_old_one_so_nobody_holds_two()
    {
        var admin = await AgencyAdminAsync();
        var person = await TestUsers.CitizenAsync(fixture);
        await AssignAsync(admin, person.UserId, Roles.Officer);

        await AssignAsync(admin, person.UserId, Roles.Approver);

        var roles = await RolesOfAsync(person);
        Assert.Contains(Roles.Approver, roles);
        Assert.DoesNotContain(Roles.Officer, roles);
    }

    [Fact]
    public async Task A_newly_promoted_person_gets_the_role_and_agency_in_their_next_sign_in()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var admin = await AgencyAdminAsync(taxAgency);
        var person = await TestUsers.CitizenAsync(fixture);
        Assert.Equal(HttpStatusCode.OK, (await AssignAsync(admin, person.UserId, Roles.Officer)).StatusCode);

        var token = (await Json(await LoginAsync(person.Email))).GetProperty("accessToken").GetString()!;

        var (roles, agency) = ClaimsInToken(token);
        Assert.Contains(Roles.Officer, roles);
        Assert.Contains(Roles.Citizen, roles);
        Assert.Equal(taxAgency, agency);
    }

    [Fact]
    public async Task An_agency_administrator_cannot_raise_anyone_to_administrator_or_reach_into_another_agency_or_change_themselves()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var otherAgency = await TestUsers.OtherAgencyAsync(fixture);
        var admin = await AgencyAdminAsync(taxAgency);
        var person = await TestUsers.CitizenAsync(fixture);
        var otherAdmin = await TestUsers.StaffAsync(fixture, Roles.AgencyAdmin, taxAgency);
        var otherAgencyOfficer = await TestUsers.StaffAsync(fixture, Roles.Officer, otherAgency);

        foreach (var role in new[] { Roles.AgencyAdmin, Roles.PlatformAdmin })
        {
            var response = await AssignAsync(admin, person.UserId, role);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("staff.not_allowed", await ProblemType(response));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await AssignAsync(admin, person.UserId, Roles.Officer, otherAgency)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AssignAsync(admin, otherAdmin.UserId, role: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AssignAsync(admin, otherAgencyOfficer.UserId, Roles.Approver)).StatusCode);

        var self = await AssignAsync(admin, admin.UserId, Roles.PlatformAdmin);
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);
        Assert.Equal("staff.self_change", await ProblemType(self));
    }

    [Fact]
    public async Task A_platform_administrator_can_assign_any_role_in_any_agency_but_must_name_the_agency()
    {
        var platform = await PlatformAdminAsync();
        var otherAgency = await TestUsers.OtherAgencyAsync(fixture);
        var person = await TestUsers.CitizenAsync(fixture);

        var withoutAgency = await AssignAsync(platform, person.UserId, Roles.AgencyAdmin);
        Assert.Equal(HttpStatusCode.BadRequest, withoutAgency.StatusCode);
        Assert.Equal("staff.agency_required", await ProblemType(withoutAgency));

        var noSuchAgency = await AssignAsync(platform, person.UserId, Roles.Officer, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, noSuchAgency.StatusCode);
        Assert.Equal("staff.agency_not_found", await ProblemType(noSuchAgency));

        var ok = await AssignAsync(platform, person.UserId, Roles.AgencyAdmin, otherAgency);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(Roles.AgencyAdmin, (await Json(ok)).GetProperty("role").GetString());
    }

    [Theory]
    [InlineData("citizen")]
    [InlineData("root")]
    public async Task Only_staff_roles_can_be_assigned(string role)
    {
        var platform = await PlatformAdminAsync();
        var person = await TestUsers.CitizenAsync(fixture);

        var response = await AssignAsync(platform, person.UserId, role, await TestUsers.TaxAgencyAsync(fixture));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("staff.invalid_role", await ProblemType(response));
    }

    [Fact]
    public async Task Disabling_an_account_blocks_sign_in_and_ends_its_sessions_and_enabling_restores_it()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var admin = await AgencyAdminAsync(taxAgency);
        var officer = await TestUsers.StaffAsync(fixture, Roles.Officer, taxAgency, withMfa: false);
        var signIn = await LoginAsync(officer.Email);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var refreshToken = (await Json(signIn)).GetProperty("refreshToken").GetString();

        var disabled = await admin.Client.PostAsync($"{Admin}/users/{officer.UserId}/disable", null);
        Assert.Equal(HttpStatusCode.OK, disabled.StatusCode);
        Assert.False((await Json(disabled)).GetProperty("isActive").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(officer.Email)).StatusCode);
        var refresh = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await admin.Client.PostAsync($"{Admin}/users/{officer.UserId}/enable", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(officer.Email)).StatusCode);
    }

    [Fact]
    public async Task A_disabled_account_cannot_be_given_a_role()
    {
        var platform = await PlatformAdminAsync();
        var person = await TestUsers.CitizenAsync(fixture);
        await platform.Client.PostAsync($"{Admin}/users/{person.UserId}/disable", null);

        var response = await AssignAsync(platform, person.UserId, Roles.Officer, await TestUsers.TaxAgencyAsync(fixture));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Platform_administrators_see_every_agency_and_agency_administrators_only_their_own()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var platform = await PlatformAdminAsync();
        var agencyAdmin = await AgencyAdminAsync(taxAgency);

        var all = await Json(await platform.Client.GetAsync($"{Admin}/agencies"));
        var own = await Json(await agencyAdmin.Client.GetAsync($"{Admin}/agencies"));

        Assert.True(all.GetArrayLength() >= 2);
        Assert.Contains(taxAgency, all.EnumerateArray().Select(a => a.GetProperty("id").GetGuid()));
        Assert.All(all.EnumerateArray(), a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.GetProperty("code").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(a.GetProperty("name").GetProperty("en").GetString()));
        });
        Assert.Equal(taxAgency, Assert.Single(own.EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Accounts_outside_ones_reach_and_ones_own_account_cannot_be_disabled()
    {
        var taxAgency = await TestUsers.TaxAgencyAsync(fixture);
        var admin = await AgencyAdminAsync(taxAgency);
        var citizen = await TestUsers.CitizenAsync(fixture);
        var otherAdmin = await TestUsers.StaffAsync(fixture, Roles.AgencyAdmin, taxAgency);
        var elsewhere = await TestUsers.StaffAsync(fixture, Roles.Officer, await TestUsers.OtherAgencyAsync(fixture));

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.Client.PostAsync($"{Admin}/users/{citizen.UserId}/disable", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.Client.PostAsync($"{Admin}/users/{otherAdmin.UserId}/disable", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.Client.PostAsync($"{Admin}/users/{elsewhere.UserId}/disable", null)).StatusCode);
        var self = await admin.Client.PostAsync($"{Admin}/users/{admin.UserId}/disable", null);
        Assert.Equal(HttpStatusCode.Forbidden, self.StatusCode);
        Assert.Equal("staff.self_change", await ProblemType(self));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.PostAsync($"{Admin}/users/{Guid.NewGuid()}/disable", null)).StatusCode);
    }
}

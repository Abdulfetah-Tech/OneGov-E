using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using OneGov.Domain.Identity;

namespace OneGov.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class WorkbenchTests(PostgresApiFixture fixture)
{
    private const string Applications = "/api/v1/applications";

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<int> CountAsync(TestSession who, string state)
    {
        var response = await who.Client.GetAsync($"{Applications}/summary");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var match = (await Json(response)).EnumerateArray().FirstOrDefault(e => e.GetProperty("state").GetString() == state);
        return match.ValueKind == JsonValueKind.Undefined ? 0 : match.GetProperty("count").GetInt32();
    }

    private static async Task<Guid> DraftAsync(TestSession citizen)
    {
        var response = await citizen.Client.PostAsJsonAsync(Applications, new { serviceCode = "TAX-FILING" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetGuid();
    }

    private static async Task SubmitAsync(TestSession citizen, Guid id)
    {
        await TestForms.SaveValidTaxPayloadAsync(citizen, id);
        var response = await citizen.Client.PostAsJsonAsync($"{Applications}/{id}/transitions", new { transition = "submit" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<List<DateTimeOffset>> UpdatedTimesAsync(TestSession who, string query)
    {
        var response = await who.Client.GetAsync($"{Applications}?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await Json(response)).GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("updatedAt").GetDateTimeOffset()).ToList();
    }

    [Fact]
    public async Task A_citizens_summary_counts_only_their_own_applications_by_state()
    {
        var citizen = await TestUsers.CitizenAsync(fixture);
        Assert.Equal(0, await CountAsync(citizen, "draft"));

        var first = await DraftAsync(citizen);
        await DraftAsync(citizen);
        Assert.Equal(2, await CountAsync(citizen, "draft"));

        await SubmitAsync(citizen, first);
        Assert.Equal(1, await CountAsync(citizen, "draft"));
        Assert.Equal(1, await CountAsync(citizen, "submitted"));
    }

    [Fact]
    public async Task An_officers_summary_counts_their_agencys_queue_and_follows_the_work()
    {
        var agency = await TestUsers.TaxAgencyAsync(fixture);
        var officer = await TestUsers.StaffAsync(fixture, Roles.Officer, agency);
        var citizen = await TestUsers.CitizenAsync(fixture);
        var waitingBefore = await CountAsync(officer, "submitted");
        var reviewBefore = await CountAsync(officer, "under_review");

        var id = await DraftAsync(citizen);
        await SubmitAsync(citizen, id);
        Assert.Equal(waitingBefore + 1, await CountAsync(officer, "submitted"));

        var start = await officer.Client.PostAsJsonAsync($"{Applications}/{id}/transitions", new { transition = "start_review" });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        Assert.Equal(waitingBefore, await CountAsync(officer, "submitted"));
        Assert.Equal(reviewBefore + 1, await CountAsync(officer, "under_review"));
    }

    [Fact]
    public async Task Staff_of_another_agency_and_staff_without_a_second_factor_see_none_of_it()
    {
        var citizen = await TestUsers.CitizenAsync(fixture);
        var id = await DraftAsync(citizen);
        await SubmitAsync(citizen, id);
        var otherAgency = await TestUsers.StaffAsync(fixture, Roles.Officer, await TestUsers.OtherAgencyAsync(fixture));
        var noMfa = await TestUsers.StaffAsync(fixture, Roles.Officer, await TestUsers.TaxAgencyAsync(fixture), withMfa: false);

        Assert.Equal(0, await CountAsync(noMfa, "submitted"));
        var otherCount = await CountAsync(otherAgency, "submitted");
        var taxOfficer = await TestUsers.StaffAsync(fixture, Roles.Officer, await TestUsers.TaxAgencyAsync(fixture));
        Assert.True(await CountAsync(taxOfficer, "submitted") > otherCount);
    }

    [Fact]
    public async Task The_queue_can_be_worked_oldest_first_or_newest_first()
    {
        var agency = await TestUsers.TaxAgencyAsync(fixture);
        var officer = await TestUsers.StaffAsync(fixture, Roles.Officer, agency);
        var citizen = await TestUsers.CitizenAsync(fixture);
        for (var i = 0; i < 3; i++)
        {
            await SubmitAsync(citizen, await DraftAsync(citizen));
        }

        var oldest = await UpdatedTimesAsync(officer, "state=submitted&sort=oldest&pageSize=100");
        var newest = await UpdatedTimesAsync(officer, "state=submitted&sort=newest&pageSize=100");

        Assert.True(oldest.Count >= 3);
        Assert.Equal(oldest.Order().ToList(), oldest);
        Assert.Equal(newest.OrderDescending().ToList(), newest);
        Assert.Equal(oldest.Count, newest.Count);
        Assert.True(oldest[0] <= newest[0]);
    }

    [Fact]
    public async Task An_unknown_sort_order_is_refused()
    {
        var citizen = await TestUsers.CitizenAsync(fixture);

        var response = await citizen.Client.GetAsync($"{Applications}?sort=sideways");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_profile_says_whether_this_sign_in_used_a_second_factor()
    {
        var agency = await TestUsers.TaxAgencyAsync(fixture);
        var withMfa = await TestUsers.StaffAsync(fixture, Roles.Officer, agency);
        var withoutMfa = await TestUsers.StaffAsync(fixture, Roles.Officer, agency, withMfa: false);
        var citizen = await TestUsers.CitizenAsync(fixture);

        Assert.True((await Json(await withMfa.Client.GetAsync("/api/v1/me"))).GetProperty("mfaSession").GetBoolean());
        Assert.False((await Json(await withoutMfa.Client.GetAsync("/api/v1/me"))).GetProperty("mfaSession").GetBoolean());
        Assert.False((await Json(await citizen.Client.GetAsync("/api/v1/me"))).GetProperty("mfaSession").GetBoolean());
    }
}

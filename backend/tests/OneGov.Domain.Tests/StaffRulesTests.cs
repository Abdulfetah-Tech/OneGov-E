using OneGov.Domain.Identity;

namespace OneGov.Domain.Tests;

public class StaffRulesTests
{
    private static readonly Guid AgencyA = Guid.NewGuid();
    private static readonly Guid AgencyB = Guid.NewGuid();

    private static StaffPerson Person(Guid? agency, params string[] roles) =>
        new(Guid.NewGuid(), roles.ToHashSet(StringComparer.Ordinal), agency);

    private static StaffPerson PlatformAdmin() => Person(null, Roles.Citizen, Roles.PlatformAdmin);

    private static StaffPerson AgencyAdmin(Guid agency) => Person(agency, Roles.Citizen, Roles.AgencyAdmin);

    private static StaffPerson Citizen() => Person(null, Roles.Citizen);

    [Fact]
    public void Platform_administrators_may_grant_every_staff_role_and_agency_administrators_only_case_roles()
    {
        Assert.Equal(StaffRules.StaffRoles.Order(), StaffRules.GrantableBy(PlatformAdmin().Roles).Order());
        Assert.Equal(new[] { Roles.Approver, Roles.Officer }, StaffRules.GrantableBy(AgencyAdmin(AgencyA).Roles).Order());
        Assert.Empty(StaffRules.GrantableBy(Person(AgencyA, Roles.Officer).Roles));
        Assert.Empty(StaffRules.GrantableBy(Citizen().Roles));
    }

    [Fact]
    public void An_agency_administrator_can_make_a_citizen_an_officer_of_their_own_agency() =>
        Assert.Null(StaffRules.CheckAssignment(AgencyAdmin(AgencyA), Citizen(), Roles.Officer, AgencyA));

    [Fact]
    public void Nobody_can_change_their_own_role()
    {
        var admin = PlatformAdmin();

        Assert.Equal(StaffRules.SelfChange, StaffRules.CheckAssignment(admin, admin, Roles.Officer, AgencyA)!.Code);
        Assert.Equal(StaffRules.SelfChange, StaffRules.CheckActiveChange(admin, admin)!.Code);
    }

    [Theory]
    [InlineData(Roles.AgencyAdmin)]
    [InlineData(Roles.PlatformAdmin)]
    public void An_agency_administrator_cannot_hand_out_administrator_roles(string role) =>
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckAssignment(AgencyAdmin(AgencyA), Citizen(), role, AgencyA)!.Code);

    [Fact]
    public void An_agency_administrator_cannot_change_another_administrator()
    {
        Assert.Equal(
            StaffRules.NotAllowed,
            StaffRules.CheckAssignment(AgencyAdmin(AgencyA), AgencyAdmin(AgencyA), null, null)!.Code);
        Assert.Equal(
            StaffRules.NotAllowed,
            StaffRules.CheckAssignment(AgencyAdmin(AgencyA), PlatformAdmin(), Roles.Officer, AgencyA)!.Code);
    }

    [Fact]
    public void An_agency_administrator_cannot_reach_into_another_agency()
    {
        var officerOfB = Person(AgencyB, Roles.Citizen, Roles.Officer);

        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckAssignment(AgencyAdmin(AgencyA), officerOfB, null, null)!.Code);
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckAssignment(AgencyAdmin(AgencyA), Citizen(), Roles.Officer, AgencyB)!.Code);
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckActiveChange(AgencyAdmin(AgencyA), officerOfB)!.Code);
    }

    [Fact]
    public void An_agency_administrator_can_remove_the_role_of_their_own_agencys_staff()
    {
        var officer = Person(AgencyA, Roles.Citizen, Roles.Officer);

        Assert.Null(StaffRules.CheckAssignment(AgencyAdmin(AgencyA), officer, null, null));
    }

    [Fact]
    public void Roles_that_work_for_an_agency_need_one_but_platform_administrators_do_not()
    {
        Assert.Equal(StaffRules.AgencyRequired, StaffRules.CheckAssignment(PlatformAdmin(), Citizen(), Roles.Officer, null)!.Code);
        Assert.Equal(StaffRules.AgencyRequired, StaffRules.CheckAssignment(PlatformAdmin(), Citizen(), Roles.AgencyAdmin, null)!.Code);
        Assert.Null(StaffRules.CheckAssignment(PlatformAdmin(), Citizen(), Roles.PlatformAdmin, null));
        Assert.Null(StaffRules.CheckAssignment(PlatformAdmin(), Citizen(), Roles.Officer, AgencyB));
    }

    [Theory]
    [InlineData("citizen")]
    [InlineData("root")]
    [InlineData("")]
    public void Only_staff_roles_can_be_assigned(string role) =>
        Assert.Equal(StaffRules.InvalidRole, StaffRules.CheckAssignment(PlatformAdmin(), Citizen(), role, AgencyA)!.Code);

    [Fact]
    public void People_without_an_administrator_role_cannot_manage_anyone()
    {
        Assert.Equal(
            StaffRules.NotAllowed,
            StaffRules.CheckAssignment(Person(AgencyA, Roles.Officer), Citizen(), Roles.Approver, AgencyA)!.Code);
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckActiveChange(Person(AgencyA, Roles.Officer), Citizen())!.Code);
    }

    [Fact]
    public void Disabling_follows_the_same_reach_as_assigning()
    {
        var officerA = Person(AgencyA, Roles.Citizen, Roles.Officer);
        var approverA = Person(AgencyA, Roles.Citizen, Roles.Approver);

        Assert.Null(StaffRules.CheckActiveChange(PlatformAdmin(), Person(AgencyB, Roles.AgencyAdmin)));
        Assert.Null(StaffRules.CheckActiveChange(AgencyAdmin(AgencyA), officerA));
        Assert.Null(StaffRules.CheckActiveChange(AgencyAdmin(AgencyA), approverA));
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckActiveChange(AgencyAdmin(AgencyA), AgencyAdmin(AgencyA))!.Code);
        Assert.Equal(StaffRules.NotAllowed, StaffRules.CheckActiveChange(AgencyAdmin(AgencyA), Citizen())!.Code);
    }

    [Fact]
    public void A_person_has_at_most_one_staff_role()
    {
        Assert.Null(StaffRules.StaffRoleOf([Roles.Citizen]));
        Assert.Equal(Roles.Officer, StaffRules.StaffRoleOf([Roles.Citizen, Roles.Officer]));
    }
}

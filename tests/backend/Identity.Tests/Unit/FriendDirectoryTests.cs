using FluentAssertions;
using NUnit.Framework;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class FriendDirectoryTests
{
    [Test]
    public async Task Nickname_search_and_direct_requests_use_the_same_membership_boundary()
    {
        using var database = InMemoryDbContextFactory.Create();
        var people = Enumerable.Range(1, 5).Select(index => new User
        {
            Id = Guid.NewGuid(),
            DisplayName = "Sam",
            Nickname = $"сам_{index}",
            Email = $"sam{index}@example.invalid"
        }).ToArray();
        database.Users.AddRange(people);
        var company = Guid.NewGuid();
        database.Memberships.AddRange(
            new Membership { UserId = people[2].Id, OrganizationId = company },
            new Membership { UserId = people[3].Id, OrganizationId = company },
            new Membership { UserId = people[4].Id, OrganizationId = company, Status = MembershipStatus.Deactivated });
        await database.SaveChangesAsync();

        var personal = await FriendDirectory.FindAsync(database, people[0].Id, people[0].Id, " @САМ_ ", null, default);
        personal.Select(person => person.UserId).Should().BeEquivalentTo([people[1].Id, people[4].Id]);
        var formerMember = await FriendDirectory.FindAsync(database, people[4].Id, people[4].Id, null, people[0].Id, default);
        formerMember.Should().ContainSingle().Which.UserId.Should().Be(people[0].Id);
        var colleagues = await FriendDirectory.FindAsync(database, company, people[2].Id, "сам_", null, default);
        colleagues.Should().ContainSingle().Which.UserId.Should().Be(people[3].Id);
        (await FriendDirectory.FindAsync(database, company, people[2].Id, null, people[0].Id, default)).Should().BeEmpty();
        (await FriendDirectory.FindAsync(database, people[0].Id, people[0].Id, null, people[2].Id, default)).Should().BeEmpty();
        (await FriendDirectory.FindAsync(database, company, people[4].Id, null, people[2].Id, default)).Should().BeEmpty();
    }
}

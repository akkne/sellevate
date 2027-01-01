using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Membership;
using Sellevate.Identity.Features.Membership.Models;
using Sellevate.Identity.Features.Organizations.Models;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class IdentityNotificationsTests
{
    private static readonly DateTime Cutover = new(2026, 12, 14, 11, 0, 0, DateTimeKind.Utc);

    private static IMonolithActivation Activation()
    {
        var activation = Substitute.For<IMonolithActivation>();
        activation.SinceUtc.Returns(Cutover);
        return activation;
    }

    private static User NewUser(DateTime createdAt) => new()
    {
        Id = Guid.NewGuid(),
        Email = $"{Guid.NewGuid():N}@example.invalid",
        DisplayName = "Пользователь",
        CreatedAt = createdAt,
    };

    [TestCase(true)]
    [TestCase(false)]
    public async Task Directory_OnlySystemCanRead_EvenBeforeArgumentValidation(bool platform)
    {
        var tenant = new TenantContext();
        if (platform)
        {
            tenant.EnterPlatformMode();
        }
        else
        {
            tenant.SetOrganization(Guid.NewGuid());
        }

        await using var db = InMemoryDbContextFactory.Create(tenantContext: tenant);
        var directory = new IdentityNotifications(db, tenant, Activation());
        Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await directory.FindAsync(Guid.Empty, Guid.Empty));
        Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await directory.RegisteredAsync(default, default, null, 0));
    }

    [Test]
    public async Task Find_TeamRequiresBothActiveOrganizationAndMembership_DeletedUserHasNoContact()
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        await using var db = InMemoryDbContextFactory.Create(tenantContext: tenant);
        var directory = new IdentityNotifications(db, tenant, Activation());
        var user = NewUser(Cutover);
        var org = new OrganizationReplica { OrganizationId = Guid.NewGuid(), Name = "Команда", Slug = "team" };
        var membership = new Membership { UserId = user.Id, OrganizationId = org.OrganizationId };
        db.Users.Add(user);
        db.OrganizationReplicas.Add(org);
        await db.SaveChangesAsync();

        Assert.That((await directory.FindAsync(user.Id, user.Id))?.Email, Is.EqualTo(user.Email));
        Assert.That(await directory.FindAsync(user.Id, org.OrganizationId), Is.Null);
        db.Memberships.Add(membership);
        await db.SaveChangesAsync();
        Assert.That((await directory.FindAsync(user.Id, org.OrganizationId))?.Email, Is.EqualTo(user.Email));
        Assert.That(await directory.FindAsync(user.Id, Guid.NewGuid()), Is.Null);

        membership.Status = MembershipStatus.Deactivated;
        await db.SaveChangesAsync();
        Assert.That(await directory.FindAsync(user.Id, org.OrganizationId), Is.Null);
        membership.Status = MembershipStatus.Active;
        org.Status = OrganizationReplicaStatus.Suspended;
        await db.SaveChangesAsync();
        Assert.That(await directory.FindAsync(user.Id, org.OrganizationId), Is.Null);

        db.Users.Remove(user);
        await db.SaveChangesAsync();
        Assert.That(await directory.FindAsync(user.Id, user.Id), Is.Null);
        Assert.That(await directory.RegisteredAsync(Cutover, Cutover.AddHours(1), null, 1), Is.Empty);
    }

    [Test]
    public async Task Registrations_RespectCutoverUtcHalfOpenIntervalAndStableBoundedCursor()
    {
        var tenant = new TenantContext();
        tenant.EnterSystemMode();
        await using var db = InMemoryDbContextFactory.Create(tenantContext: tenant);
        var directory = new IdentityNotifications(db, tenant, Activation());
        var from = Cutover.AddHours(-1);
        var until = Cutover.AddHours(1);
        var recent = new[] { NewUser(Cutover), NewUser(Cutover), NewUser(until.AddSeconds(-1)) };
        db.Users.AddRange(recent);
        db.Users.AddRange(NewUser(Cutover.AddTicks(-1)), NewUser(until));
        await db.SaveChangesAsync();

        var page = await directory.RegisteredAsync(from, until, null, 2);
        Assert.That(page.Count, Is.EqualTo(2));
        var last = await directory.RegisteredAsync(from, until, page[^1].UserId, 2);
        Assert.That(last.Count, Is.EqualTo(1));
        Assert.That(page.Concat(last).Select(user => user.UserId), Is.EqualTo(recent.Select(user => user.Id).Order()));
        Assert.That(await directory.RegisteredAsync(from, until, last[^1].UserId, 2), Is.Empty);
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await directory.RegisteredAsync(from, until, null, 501));
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await directory.RegisteredAsync(from, until, null, 0));
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await directory.RegisteredAsync(from, from, null, 1));
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await directory.RegisteredAsync(from, from.AddDays(1).AddTicks(1), null, 1));
        Assert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
            await directory.RegisteredAsync(from.ToLocalTime(), until, null, 1));
    }
}

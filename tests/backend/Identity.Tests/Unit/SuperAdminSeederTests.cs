using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Infrastructure.Configuration;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class SuperAdminSeederTests
{
    [TestCase("owner@example.test")]
    [TestCase("another@example.test")]
    public async Task Imported_accounts_are_neither_promoted_nor_replaced(string configuredEmail)
    {
        await using var database = InMemoryDbContextFactory.Create();
        database.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            Email = "owner@example.test",
            DisplayName = "Existing",
            PasswordHash = "original",
            Role = UserRole.User,
        });
        await database.SaveChangesAsync();

        await Build(database, configuredEmail).SeedAsync();

        var imported = await database.Users.AsNoTracking().SingleAsync();
        imported.Role.Should().Be(UserRole.User);
        imported.PasswordHash.Should().Be("original");
        imported.Email.Should().Be("owner@example.test");
    }

    [Test]
    public async Task Explicit_initial_seed_is_idempotent()
    {
        await using var database = InMemoryDbContextFactory.Create();
        var seeder = Build(database, "Owner@example.test");

        await seeder.SeedAsync();
        await seeder.SeedAsync();

        var created = await database.Users.AsNoTracking().SingleAsync();
        created.Role.Should().Be(UserRole.SuperAdmin);
        created.Email.Should().Be("owner@example.test");
    }

    [TestCase("")]
    [TestCase("INJECTED_FROM_ENV")]
    [TestCase("CHANGE_ME")]
    public async Task Never_create_an_account_with_template_credentials(string placeholder)
    {
        await using var database = InMemoryDbContextFactory.Create();
        var seeder = Build(database, "owner@example.test", placeholder);
        await FluentActions.Awaiting(() => seeder.SeedAsync()).Should().ThrowAsync<InvalidOperationException>();
        (await database.Users.CountAsync()).Should().Be(0);
    }

    private static SuperAdminSeeder Build(IdentityDbContext database, string email, string password = "LocalFixture123!")
        => new(database, Substitute.For<IUserEventPublisher>(), Options.Create(new SuperAdminConfiguration
        {
            Email = email,
            Password = password,
            DisplayName = "Admin",
        }), NullLogger<SuperAdminSeeder>.Instance);
}

using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NUnit.Framework;
using Sellevate.BuildingBlocks.DependencyInjection;
using Sellevate.BuildingBlocks.Tenancy;
using Sellevate.Identity.Contracts.Storage;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Features.Avatars;
using Sellevate.Identity.Features.Avatars.Models;
using Sellevate.Identity.Infrastructure.Configuration;
using Sellevate.Identity.Infrastructure.Data;
using Sellevate.Identity.Tests.Helpers;

namespace Sellevate.Identity.Tests.Unit;

[TestFixture]
public sealed class IdentityBootstrapTests
{
    [Test]
    public async Task A_bucket_failure_reaches_the_host_and_leaves_the_catalog_uncommitted()
    {
        var storage = Substitute.For<IObjectStorage>();
        storage.EnsureBucketExistsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("Bucket unavailable")));
        await using var app = BuildApp(storage, new RecordingUserEventPublisher());

        await FluentActions.Awaiting(() => app.InitializeIdentityAsync())
            .Should().ThrowAsync<IOException>().WithMessage("Bucket unavailable");

        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        (await database.DefaultAvatars.AnyAsync()).Should().BeFalse();
    }

    [Test]
    public async Task Retry_after_a_partial_upload_preserves_administrator_objects_and_catalog_ids()
    {
        var storage = Substitute.For<IObjectStorage>();
        var objects = new Dictionary<string, byte[]>();
        var failUpload = true;
        storage.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => objects.ContainsKey(call.ArgAt<string>(0)));
        storage.CreateAsync(Arg.Any<string>(), Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var key = call.ArgAt<string>(0);
                if (failUpload && key == AvatarObjectKeys.ForDefaultAvatar(3))
                {
                    throw new IOException("Upload interrupted");
                }

                using var buffer = new MemoryStream();
                await call.Arg<Stream>().CopyToAsync(buffer, call.Arg<CancellationToken>());
                objects.Add(key, buffer.ToArray());
            });

        var events = new RecordingUserEventPublisher();
        await using var app = BuildApp(storage, events);
        await FluentActions.Awaiting(() => app.InitializeIdentityAsync())
            .Should().ThrowAsync<IOException>().WithMessage("Upload interrupted");
        objects.Should().HaveCount(3);

        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var owner = await database.Users.AsNoTracking().SingleAsync();
        owner.Role.Should().Be(UserRole.SuperAdmin);
        (await database.DefaultAvatars.AnyAsync()).Should().BeFalse();

        failUpload = false;
        await app.InitializeIdentityAsync();
        var catalog = await database.DefaultAvatars.AsNoTracking().OrderBy(row => row.Index).ToListAsync();
        catalog.Should().HaveCount(7);
        catalog.Select(row => row.Index).Should().Equal(Enumerable.Range(0, 7));
        catalog.Select(row => row.ObjectKey).Should().BeEquivalentTo(objects.Keys);
        objects.Values.Should().OnlyContain(bytes => bytes.Length > 0);

        // A later module can fail while the installation is still pending. Recheck storage
        // even when a previous Identity attempt already committed every catalog row.
        objects.Remove(catalog[5].ObjectKey);
        await app.InitializeIdentityAsync();
        objects.Keys.Should().BeEquivalentTo(catalog.Select(row => row.ObjectKey));
        (await database.DefaultAvatars.AsNoTracking().ToListAsync()).Should().BeEquivalentTo(catalog);
        (await database.Users.AsNoTracking().SingleAsync()).Should().BeEquivalentTo(owner);
        events.Registered.Should().ContainSingle().Which.UserId.Should().Be(owner.Id);
        await storage.DidNotReceiveWithAnyArgs().PutAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task An_acknowledged_but_missing_upload_does_not_complete_the_seed()
    {
        var storage = Substitute.For<IObjectStorage>();
        storage.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        await using var database = InMemoryDbContextFactory.Create();
        var seeder = new DefaultAvatarSeeder(database, storage, NullLogger<DefaultAvatarSeeder>.Instance);

        await FluentActions.Awaiting(() => seeder.SeedAsync()).Should().ThrowAsync<IOException>()
            .WithMessage("*avatar-00.png*");
        (await database.DefaultAvatars.AnyAsync()).Should().BeFalse();
    }

    [Test]
    public async Task Existing_catalog_mapping_is_never_replaced()
    {
        await using var database = InMemoryDbContextFactory.Create();
        var original = new DefaultAvatar
        {
            Id = Guid.NewGuid(),
            Index = 4,
            ObjectKey = "custom/portrait.png",
            CreatedAt = DateTime.UtcNow
        };
        database.DefaultAvatars.Add(original);
        await database.SaveChangesAsync();
        var storage = Substitute.For<IObjectStorage>();
        var seeder = new DefaultAvatarSeeder(database, storage, NullLogger<DefaultAvatarSeeder>.Instance);

        await FluentActions.Awaiting(() => seeder.SeedAsync()).Should().ThrowAsync<InvalidOperationException>();

        (await database.DefaultAvatars.AsNoTracking().SingleAsync()).ObjectKey.Should().Be("custom/portrait.png");
        storage.ReceivedCalls().Should().BeEmpty();
    }

    private static WebApplication BuildApp(IObjectStorage storage, RecordingUserEventPublisher events)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        var databaseName = Guid.NewGuid().ToString();
        builder.Configuration["Database:Seed"] = "true";
        builder.Configuration["Database:AllowCreate"] = "true";
        builder.Services.AddSellevateTenancy();
        builder.Services.AddScoped(provider =>
            InMemoryDbContextFactory.Create(databaseName, provider.GetRequiredService<ITenantContext>()));
        builder.Services.AddSingleton(storage);
        builder.Services.AddSingleton<IUserEventPublisher>(events);
        builder.Services.AddSingleton(Options.Create(new SuperAdminConfiguration
        {
            Email = "owner@example.test",
            Password = "LocalFixture123!",
            DisplayName = "Owner"
        }));
        builder.Services.AddScoped<SuperAdminSeeder>();
        builder.Services.AddScoped<DefaultAvatarSeeder>();
        return builder.Build();
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sellevate.Identity.Eventing;
using Sellevate.Identity.Features.Auth.Models;
using Sellevate.Identity.Infrastructure.Configuration;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Auth;

/// <summary>
/// Bootstraps the first administrator on an empty installation. Imported accounts and
/// subsequent role assignments are managed through the authenticated administration API.
/// </summary>
internal sealed class SuperAdminSeeder(
    IdentityDbContext databaseContext,
    IUserEventPublisher userEventPublisher,
    IOptions<SuperAdminConfiguration> superAdminOptions,
    ILogger<SuperAdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await databaseContext.Users.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Existing accounts found, skipping first administrator creation");
            return;
        }

        var email = superAdminOptions.Value.Email
            ?? throw new InvalidOperationException("SuperAdmin:Email is not configured.");
        var password = superAdminOptions.Value.Password
            ?? throw new InvalidOperationException("SuperAdmin:Password is not configured.");
        var displayName = superAdminOptions.Value.DisplayName
            ?? throw new InvalidOperationException("SuperAdmin:DisplayName is not configured.");

        if (new[] { email, password, displayName }.Any(value =>
                string.IsNullOrWhiteSpace(value) || value is "INJECTED_FROM_ENV" or "CHANGE_ME"))
        {
            throw new InvalidOperationException("Set the initial administrator credentials before seeding.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var superAdmin = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
            DisplayName = displayName,
            CreatedAt = DateTime.UtcNow,
            IsEmailVerified = true,
            Role = UserRole.SuperAdmin
        };
        databaseContext.Users.Add(superAdmin);

        await userEventPublisher.PublishRegisteredAsync(
            new UserRegisteredEvent(superAdmin.Id, superAdmin.Email, superAdmin.DisplayName, superAdmin.AvatarKey),
            cancellationToken);

        await databaseContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Initial administrator created UserId={UserId}", superAdmin.Id);
    }
}

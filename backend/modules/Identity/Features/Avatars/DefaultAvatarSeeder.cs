using Microsoft.EntityFrameworkCore;
using Sellevate.Identity.Contracts.Storage;
using Sellevate.Identity.Features.Avatars.Models;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Features.Avatars;

/// <summary>
/// Prepare the entire stock catalog before committing its rows. Object uploads survive a failed
/// seed, so a retry checks each key and fills only the missing objects and rows.
/// </summary>
internal sealed class DefaultAvatarSeeder(
    IdentityDbContext database,
    IObjectStorage objectStorage,
    ILogger<DefaultAvatarSeeder> logger)
{
    public const int DefaultAvatarCount = 7;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existing = await database.DefaultAvatars.AsNoTracking()
            .Where(avatar => avatar.Index >= 0 && avatar.Index < DefaultAvatarCount)
            .ToDictionaryAsync(avatar => avatar.Index, avatar => avatar.ObjectKey, cancellationToken);

        foreach (var (index, key) in existing)
        {
            if (key != AvatarObjectKeys.ForDefaultAvatar(index))
            {
                throw new InvalidOperationException($"Refusing to replace an existing avatar mapping at index {index}.");
            }
        }

        await objectStorage.EnsureBucketExistsAsync(cancellationToken);
        var missingRows = new List<DefaultAvatar>();
        for (var index = 0; index < DefaultAvatarCount; index++)
        {
            var key = AvatarObjectKeys.ForDefaultAvatar(index);
            if (!await objectStorage.ExistsAsync(key, cancellationToken))
            {
                var path = Path.Combine(AppContext.BaseDirectory, "SeedAssets", AvatarObjectKeys.DefaultAvatarFileName(index));
                await using var stream = File.OpenRead(path);
                if (stream.Length == 0)
                {
                    throw new InvalidDataException($"Stock avatar asset '{path}' is empty.");
                }

                await objectStorage.CreateAsync(key, stream, AvatarObjectKeys.DefaultAvatarContentType, cancellationToken);
                if (!await objectStorage.ExistsAsync(key, cancellationToken))
                {
                    throw new IOException($"Uploaded stock avatar '{key}' is missing.");
                }
            }

            if (!existing.ContainsKey(index))
            {
                missingRows.Add(new DefaultAvatar
                {
                    Id = Guid.NewGuid(),
                    Index = index,
                    ObjectKey = key,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        if (missingRows.Count != 0)
        {
            database.DefaultAvatars.AddRange(missingRows);
            await database.SaveChangesAsync(cancellationToken);
        }

        logger.LogInformation("Verified {Count} stock avatars", DefaultAvatarCount);
    }
}

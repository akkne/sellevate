namespace Sellevate.Social.Features.Friends.Services.Abstract;

internal sealed record DirectoryPerson(Guid UserId, string DisplayName, string? Nickname);

internal interface IFriendDirectory
{
    Task<List<DirectoryPerson>> FindAsync(Guid callerId, string? query, Guid? targetId, CancellationToken cancellationToken, bool existingRequest = false);
}

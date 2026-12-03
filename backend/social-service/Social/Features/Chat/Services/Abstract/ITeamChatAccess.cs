namespace Sellevate.Social.Features.Chat.Services.Abstract;

public interface ITeamChatAccess
{
    Task<bool> CanContactAsync(Guid callerId, Guid colleagueId, CancellationToken cancellationToken);
}

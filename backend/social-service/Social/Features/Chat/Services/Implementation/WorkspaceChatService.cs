using Sellevate.Social.Common.Constants;
using Sellevate.Social.Features.Chat.Models;
using Sellevate.Social.Features.Chat.Services.Abstract;
using Sellevate.Social.Infrastructure.Identity;

namespace Sellevate.Social.Features.Chat.Services.Implementation;

internal sealed class WorkspaceChatService(ChatService current, PersonalWorkspace workspace,
    IChatConversationRepository conversations) : IChatService
{
    public async Task<ChatConversationSummaryDto> GetOrCreateConversationAsync(Guid userId, Guid friendUserId, CancellationToken cancellationToken)
    {
        try
        {
            return await current.GetOrCreateConversationAsync(userId, friendUserId, cancellationToken);
        }
        catch (InvalidOperationException exception) when (exception.Message == ErrorMessages.ChatRequiresAcceptedFriendship && workspace.Available)
        {
            return await workspace.Get<ChatService>().GetOrCreateConversationAsync(userId, friendUserId, cancellationToken);
        }
    }

    public Task<ChatConversationSummaryDto> GetOrCreateTeamConversationAsync(Guid userId, Guid colleagueId, CancellationToken cancellationToken) =>
        current.GetOrCreateTeamConversationAsync(userId, colleagueId, cancellationToken);

    private async Task<ChatService> ForConversationAsync(Guid userId, string conversationId, CancellationToken cancellationToken) =>
        workspace.Available && !await conversations.HasParticipantAsync(conversationId, userId, cancellationToken)
            ? workspace.Get<ChatService>() : current;

    public async Task<ChatMessageDto> SendMessageAsync(Guid senderId, string conversationId, string content, CancellationToken cancellationToken)
    {
        var service = await ForConversationAsync(senderId, conversationId, cancellationToken);
        return await service.SendMessageAsync(senderId, conversationId, content, cancellationToken);
    }

    public async Task<List<ChatMessageDto>> GetMessagesAsync(Guid userId, string conversationId, int limit, string? beforeMessageId,
        CancellationToken cancellationToken)
    {
        var service = await ForConversationAsync(userId, conversationId, cancellationToken);
        return await service.GetMessagesAsync(userId, conversationId, limit, beforeMessageId, cancellationToken);
    }

    public async Task MarkConversationReadAsync(Guid userId, string conversationId, CancellationToken cancellationToken)
    {
        var service = await ForConversationAsync(userId, conversationId, cancellationToken);
        await service.MarkConversationReadAsync(userId, conversationId, cancellationToken);
    }

    public async Task<List<ChatConversationSummaryDto>> GetConversationListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var list = await current.GetConversationListAsync(userId, cancellationToken);
        if (workspace.Available)
        {
            list.AddRange(await workspace.Get<ChatService>().GetConversationListAsync(userId, cancellationToken));
        }

        return list.OrderByDescending(conversation => conversation.LastMessageAt).ToList();
    }
}

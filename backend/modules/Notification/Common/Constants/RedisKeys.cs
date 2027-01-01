namespace Sellevate.Notification.Common.Constants;

/// <summary>Keep the original Redis namespaces and scope all inbox and delivery records by tenant.</summary>
public static class RedisKeys
{
    /// <summary>Existing due-time schedule. The organization is carried in the member itself.</summary>
    public const string ChatEmailPendingQueue = "notifications:chat-email:pending";

    /// <summary>Identity and per-user settings are independent of the current membership.</summary>
    public static string UserProfile(Guid userId) => $"notifications:user:{userId:N}";

    /// <summary>
    /// Q-4 (<c>docs/NIGHT_AUDIT_QUESTIONS.md</c>). Un-prefixed for the same reason as
    /// <see cref="UserProfile"/>, and it is a deliberate product decision rather than an omission:
    /// "do not send me practice reminders" is a statement a person makes about their own inbox, not
    /// about their seat in one customer's organization. An identity here is cross-organization
    /// (docs/operations/tenancy.md §4.2), so an org-prefixed key would mean a salesperson who belongs
    /// to two organizations has to switch off reminders twice and could silently keep receiving them
    /// from the organization they were not looking at. Holds nothing org-scoped: two booleans and
    /// the timestamp they were last written.
    /// </summary>
    public static string NotificationPreferences(Guid userId) => $"notifications:preferences:{userId:N}";

    public static string Inbox(Guid organizationId, Guid recipientUserId) =>
        $"{OrganizationPrefix(organizationId)}notifications:inbox:{recipientUserId:N}";

    public static string UnreadCount(Guid organizationId, Guid recipientUserId) =>
        $"{OrganizationPrefix(organizationId)}notifications:unread:{recipientUserId:N}";

    public static string ChatEmailReadWatermark(
        Guid organizationId, Guid recipientUserId, Guid? conversationId, string? chatId = null)
    {
        var key = conversationId?.ToString("N")
            ?? (string.IsNullOrEmpty(chatId) ? "none" : $"chat:{Uri.EscapeDataString(chatId)}");
        return $"{OrganizationPrefix(organizationId)}notifications:chat-email:read:{recipientUserId:N}:{key}";
    }

    public static string ChatEmailReceipt(Guid organizationId, Guid recipientUserId, string message) =>
        $"{OrganizationPrefix(organizationId)}notifications:chat-email:receipt:{recipientUserId:N}:{Uri.EscapeDataString(message)}";

    public static string LatestChatMessage(Guid organizationId, Guid recipientUserId, string conversation) =>
        $"{OrganizationPrefix(organizationId)}notifications:chat:latest:{recipientUserId:N}:{Uri.EscapeDataString(conversation)}";

    public static string Delivery(Guid organizationId, Guid recipientUserId, int type, string deliveryKey) =>
        $"{OrganizationPrefix(organizationId)}notifications:delivery:{recipientUserId:N}:{type}:{Uri.EscapeDataString(deliveryKey)}";

    /// <summary>
    /// Fails closed and loudly, with the same wording as <c>TenantSaveChangesInterceptor</c> so
    /// operators grep once. Without this an unset tenant would silently build
    /// <c>org:00000000-...:notifications:inbox:{user}</c> — one shared bucket collecting every
    /// caller whose context was missing, which is worse than the un-prefixed key it replaced.
    /// </summary>
    private static string OrganizationPrefix(Guid organizationId)
    {
        if (organizationId == Guid.Empty)
        {
            throw new InvalidOperationException(ErrorMessages.OrganizationContextNotSet);
        }

        return $"org:{organizationId:N}:";
    }
}

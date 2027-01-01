using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Sellevate.Social.Features.Chat.Models;

public sealed class ChatMessage
{
    [BsonElement("id")]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    [BsonElement("senderId")]
    [BsonRepresentation(BsonType.String)]
    public Guid SenderId { get; set; }

    [BsonElement("content")]
    public string Content { get; set; } = "";

    /// <summary>
    /// A missing flag on a historical message never triggers a new notification.
    /// </summary>
    [BsonElement("notificationPending")]
    [BsonIgnoreIfDefault]
    public bool NotificationPending { get; set; }

    [BsonElement("sentAt")]
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}

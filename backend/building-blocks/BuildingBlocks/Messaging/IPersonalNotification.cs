namespace Sellevate.BuildingBlocks.Messaging;

/// <summary>
/// Personal friendship and chat effects address the participant's own inbox. Only these
/// notifications may target a different scope, and only the recipient named in the payload.
/// </summary>
public interface IPersonalNotification
{
    Guid RecipientId { get; }
}

using Sellevate.BuildingBlocks.Email.Models;

namespace Sellevate.BuildingBlocks.Email.Abstract;

/// <summary>
/// Provider-agnostic outbound email port. Implementations deliver an
/// <see cref="EmailMessage"/> through a concrete provider (e.g. MailerSend).
/// Shared across services via <c>Sellevate.BuildingBlocks</c> so the wiring and
/// provider configuration live in one place.
/// </summary>
public interface IEmailSender
{
    /// <summary>
    /// False when this sender intentionally skips delivery, for example in local development.
    /// Check before reserving an external attempt. This does not predict provider acceptance.
    /// </summary>
    bool IsConfigured => true;

    Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

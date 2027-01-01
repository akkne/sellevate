using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Sellevate.BuildingBlocks.Email.Abstract;
using Sellevate.BuildingBlocks.Email.Configuration;
using Sellevate.BuildingBlocks.Email.Models;

namespace Sellevate.BuildingBlocks.Email.Implementation;

/// <summary>
/// <see cref="IEmailSender"/> backed by the MailerSend transactional email API. When the
/// API token is not configured (placeholder value) the sender logs and returns instead of
/// throwing, so a missing credential never breaks a flow in local/dev.
/// </summary>
internal sealed class MailerSendEmailSender : IEmailSender
{
    public const string HttpClientName = "MailerSend";
    private const string SendEmailPath = "/v1/email";
    private const string AuthenticationScheme = "Bearer";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly MailerSendConfiguration _configuration;
    private readonly string? _apiToken;
    private readonly ILogger<MailerSendEmailSender> _logger;

    public MailerSendEmailSender(
        IHttpClientFactory httpClientFactory,
        IOptions<MailerSendConfiguration> mailerSendOptions,
        ILogger<MailerSendEmailSender> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = mailerSendOptions.Value;
        _apiToken = _configuration.ApiToken?.Trim();
        IsConfigured = !string.IsNullOrEmpty(_apiToken) && !IsPlaceholder(_apiToken) && !IsMalformed(_apiToken);
        _logger = logger;
    }

    /// <summary>Preflight and sending use the same credentials for this sender's entire scope.</summary>
    public bool IsConfigured { get; }

    private static bool IsPlaceholder(string token) =>
        token.StartsWith("INJECTED", StringComparison.OrdinalIgnoreCase)
        || token.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
        || token.StartsWith("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
        || token.StartsWith("REPLACE_WITH_", StringComparison.OrdinalIgnoreCase);

    /// <summary>Reject whitespace, control characters and non-ASCII text before building the header.</summary>
    private static bool IsMalformed(string token) => token.Any(character => character is < '!' or > '~');

    /// <summary>
    /// Log configuration errors and HTTP status only. Email content and provider responses
    /// may contain personal data, verification codes or single-use invitation links.
    /// </summary>
    public async Task SendEmailAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!IsConfigured)
        {
            if (!string.IsNullOrEmpty(_apiToken) && !IsPlaceholder(_apiToken))
            {
                _logger.LogError("MailerSend ApiToken contains whitespace or invalid characters. Email skipped.");
            }
            else
            {
                _logger.LogWarning("MailerSend is not configured. Email skipped.");
            }
            return;
        }

        var requestPayload = new
        {
            from = new { email = _configuration.FromEmail, name = _configuration.FromName },
            to = new[] { new { email = message.RecipientEmail, name = message.RecipientName } },
            subject = message.Subject,
            text = message.TextBody,
            html = message.HtmlBody
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_configuration.BaseUrl.TrimEnd('/')}{SendEmailPath}")
        {
            Content = JsonContent.Create(requestPayload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(AuthenticationScheme, _apiToken);

        using var response = await _httpClientFactory.CreateClient(HttpClientName)
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("MailerSend rejected the email with HTTP status {StatusCode}", (int)response.StatusCode);
            throw new InvalidOperationException(
                $"MailerSend returned {(int)response.StatusCode} while sending the email.");
        }

        _logger.LogInformation("MailerSend accepted the email");
    }
}

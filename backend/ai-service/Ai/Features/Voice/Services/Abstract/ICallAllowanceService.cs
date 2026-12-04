using Sellevate.Ai.Features.Voice.Models;

namespace Sellevate.Ai.Features.Voice.Services.Abstract;

public interface ICallAllowanceService
{
    Task<CallAllowance> ReadAsync(Guid account, CancellationToken cancellationToken);
    Task<CallAllowance?> ConnectAsync(Guid account, string session, Guid connection, bool renew,
        CancellationToken cancellationToken);
    Task DisconnectAsync(Guid account, string session, Guid connection, CancellationToken cancellationToken);
}

using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Sellevate.Ai.Features.Voice.Models;
using Sellevate.Ai.Features.Voice.Services.Abstract;
using Sellevate.Ai.Infrastructure.Configuration;
using Sellevate.Ai.Infrastructure.Mongo;

namespace Sellevate.Ai.Features.Voice.Services.Implementation;

/// <summary>Serializes leases for one account with Mongo's unique document id and revision checks.</summary>
internal sealed class CallAllowanceService(MongoDbContext mongo, TimeProvider clock,
    IOptions<VoiceFeatureConfiguration> options) : ICallAllowanceService
{
    private readonly IMongoCollection<CallAllowance> _accounts =
        mongo.Database.GetCollection<CallAllowance>("voice_call_allowances");

    public async Task<CallAllowance> ReadAsync(Guid account, CancellationToken cancellationToken)
    {
        var id = account.ToString();
        var current = await _accounts.Find(row => row.Id == id).FirstOrDefaultAsync(cancellationToken) ?? new CallAllowance(id);
        return current with { Unlimited = options.Value.IsUnlimited(account) };
    }

    public async Task<CallAllowance?> ConnectAsync(Guid account, string session, Guid connection, bool renew,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var current = await ReadAsync(account, cancellationToken);
            var now = clock.GetUtcNow().ToUnixTimeMilliseconds();
            var owned = current.Connection == connection.ToString() && current.Session == session;
            var live = current.IsLive(now);
            if ((live && !owned) || (renew && (!live || !owned)))
            {
                return null;
            }

            var remaining = current.Remaining(now);
            if (remaining == 0)
            {
                throw new VoiceUsageLimitException("account", CallAllowance.LimitSeconds, CallAllowance.LimitSeconds);
            }

            var next = current.Settle(now) with
            {
                Connection = connection.ToString(),
                Session = session,
                Since = now,
                Until = now + Math.Min(remaining, CallAllowance.LeaseMilliseconds)
            };
            if (await SaveAsync(current, next, cancellationToken))
            {
                return next;
            }
        }
    }

    public async Task DisconnectAsync(Guid account, string session, Guid connection, CancellationToken cancellationToken)
    {
        while (true)
        {
            var current = await ReadAsync(account, cancellationToken);
            if (current.Session != session || current.Connection != connection.ToString())
            {
                return;
            }

            var next = current.Settle(clock.GetUtcNow().ToUnixTimeMilliseconds());
            if (await SaveAsync(current, next, cancellationToken))
            {
                return;
            }
        }
    }

    private async Task<bool> SaveAsync(CallAllowance current, CallAllowance next, CancellationToken cancellationToken)
    {
        if (current.Revision == 0)
        {
            try
            {
                await _accounts.InsertOneAsync(next, cancellationToken: cancellationToken);
                return true;
            }
            catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
            {
                return false;
            }
        }

        var result = await _accounts.ReplaceOneAsync(row => row.Id == current.Id && row.Revision == current.Revision,
            next, cancellationToken: cancellationToken);
        return result.ModifiedCount == 1;
    }
}

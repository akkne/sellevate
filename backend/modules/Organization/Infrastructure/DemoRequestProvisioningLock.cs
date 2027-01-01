using Npgsql;
using Sellevate.BuildingBlocks.Persistence;
using Sellevate.Organization.Features.DemoRequests.Services.Abstract;

namespace Sellevate.Organization.Infrastructure;

/// <summary>
/// A singleton limits this administrative operation to one extra PostgreSQL session per host.
/// The shared runtime pool remains available to both Organization and Identity, even at size one.
/// Closing the unpooled session releases the advisory lock on completion or cancellation.
/// </summary>
internal sealed class DemoRequestProvisioningLock(IConfiguration configuration) : IDemoRequestProvisioningLock, IDisposable
{
    private readonly SemaphoreSlim _slot = new(1, 1);

    public async Task<T> RunAsync<T>(Guid leadId, Func<Task<T>> provision, CancellationToken cancellationToken)
    {
        await _slot.WaitAsync(cancellationToken);
        try
        {
            var settings = new NpgsqlConnectionStringBuilder(PostgresConnectionStrings.Workload(configuration, system: false))
            {
                Pooling = false,
                Multiplexing = false,
                Enlist = false,
            };

            await using var connection = new NpgsqlConnection(settings.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT pg_advisory_lock(hashtextextended($1, 0))";
                command.Parameters.AddWithValue($"organization:provision:{leadId:D}");
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return await provision();
        }
        finally
        {
            _slot.Release();
        }
    }

    public void Dispose() => _slot.Dispose();
}

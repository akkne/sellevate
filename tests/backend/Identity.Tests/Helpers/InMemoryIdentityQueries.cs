using Sellevate.BuildingBlocks.Messaging;
using Sellevate.Identity.Infrastructure.Data;

namespace Sellevate.Identity.Tests.Helpers;

internal sealed class InMemoryIdentityQueries(IdentityDbContext database) : IModuleQueries<IdentityDbContext>
{
    public Task<TResult> ReadAsync<TResult>(Func<IdentityDbContext, Task<TResult>> read, CancellationToken cancellationToken)
        => read(database);
}

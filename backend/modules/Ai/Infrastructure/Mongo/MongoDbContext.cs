using MongoDB.Driver;

namespace Sellevate.Ai.Infrastructure.Mongo;

/// <summary>
/// AI's handle to the existing MongoDB database. Access <c>dialog_sessions</c>
/// through <c>DialogSessionRepository</c> so queries and writes enforce the
/// current scope. Only a dedicated system scope can scan pending evaluation IDs.
/// </summary>
public sealed class MongoDbContext
{
    public MongoDbContext(IMongoClient mongoClient, IConfiguration configuration)
    {
        var databaseName = configuration["Mongo:DatabaseName"] ?? "sallevate";
        Database = mongoClient.GetDatabase(databaseName);
    }

    public IMongoDatabase Database { get; }
}

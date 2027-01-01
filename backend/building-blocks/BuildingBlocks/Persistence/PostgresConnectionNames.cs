namespace Sellevate.BuildingBlocks.Persistence;

public static class PostgresConnectionNames
{
    /// <summary>The request role has no ownership or BYPASSRLS privileges.</summary>
    public const string Runtime = "Postgres";

    /// <summary>Explicitly system-scoped operations and scheduled jobs.</summary>
    public const string SystemJobs = "PostgresSystem";

    /// <summary>Owner role for the migration process, omitted from the serving container.</summary>
    public const string Migrations = "PostgresMigrations";
}

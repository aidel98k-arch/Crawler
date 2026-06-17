namespace CrawlDomain.Configuration;

/// <summary>
/// Strongly-typed MSSQL connection settings.
/// Sourced from the <c>MSSQL_CONNECTION</c> environment variable (see <c>.env.example</c>).
/// Defined in CrawlDomain so both the API and the Worker bind the exact same shape.
/// </summary>
public sealed class MssqlOptions
{
    /// <summary>Environment variable that carries the full ADO.NET connection string.</summary>
    public const string EnvVar = "MSSQL_CONNECTION";

    /// <summary>Full SQL Server connection string. Never hardcoded — always read from the environment.</summary>
    public string ConnectionString { get; set; } = string.Empty;
}

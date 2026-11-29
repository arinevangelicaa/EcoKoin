namespace EcoKoin.Services
{
    /// <summary>
    /// Reads the remote database connection string. The environment variable wins; otherwise the git-ignored
    /// <c>ecokoin.local.json</c> next to the executable is used (see <see cref="LocalSettings"/>), so the app can be
    /// started by double-clicking it. No credentials are ever stored in the repository.
    /// </summary>
    public static class DatabaseConfig
    {
        /// <summary>Name of the environment variable holding the PostgreSQL (Npgsql) connection string.</summary>
        public const string ConnectionStringVariable = "ECOKOIN_DB_CONNECTION";

        /// <summary>
        /// Returns the trimmed connection string from the environment variable, else from <paramref name="local"/>
        /// (defaults to the file next to the executable), or null when neither is set.
        /// </summary>
        public static string? GetConnectionString(LocalSettings? local = null)
        {
            string? value = Environment.GetEnvironmentVariable(ConnectionStringVariable)?.Trim();
            return string.IsNullOrEmpty(value) ? (local ?? LocalSettings.Current).DatabaseConnection : value;
        }

        /// <summary>
        /// Creates the production repository (<see cref="PostgresRepository"/>) from the environment.
        /// Throws <see cref="InvalidOperationException"/> with an actionable message when the variable is not set.
        /// The connection string itself is never included in messages.
        /// </summary>
        public static IAppRepository CreateFromEnvironment()
        {
            string? connectionString = GetConnectionString();
            if (connectionString is null)
            {
                throw new InvalidOperationException(
                    $"The database connection is not configured. Set the environment variable {ConnectionStringVariable}, " +
                    $"or add \"DatabaseConnection\" to {LocalSettings.FileName} next to the application, " +
                    "to a PostgreSQL connection string, e.g. \"Host=<host>;Port=5432;Database=<db>;Username=<user>;Password=<password>;SSL Mode=Require\".");
            }

            return new PostgresRepository(connectionString);
        }
    }
}

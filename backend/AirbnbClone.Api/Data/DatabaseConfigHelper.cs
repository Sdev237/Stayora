using Npgsql;

namespace AirbnbClone.Api.Data;

/// <summary>
/// Resolves PostgreSQL connection strings from standard ASP.NET Core configuration or DATABASE_URL / Neon URIs.
/// </summary>
public static class DatabaseConfigHelper
{
    public static string ResolvePostgresConnectionString(IConfiguration configuration)
    {
        var rawConnection = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(rawConnection))
        {
            rawConnection = configuration["DATABASE_URL"]
                ?? Environment.GetEnvironmentVariable("DATABASE_URL");
        }

        if (string.IsNullOrWhiteSpace(rawConnection))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is missing. Configure 'ConnectionStrings:DefaultConnection' (env: ConnectionStrings__DefaultConnection) or 'DATABASE_URL'.");
        }

        return NormalizeConnectionString(rawConnection.Trim());
    }

    public static string NormalizeConnectionString(string rawConnection)
    {
        if (!rawConnection.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !rawConnection.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return rawConnection;
        }

        var uri = new Uri(rawConnection);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : "postgres";
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = username,
            Password = password,
            SslMode = SslMode.Require
        };

        // Parse optional query string parameters (e.g. ?sslmode=require&channel_binding=require)
        if (!string.IsNullOrEmpty(uri.Query))
        {
            var pairs = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
            foreach (var pair in pairs)
            {
                var kv = pair.Split('=', 2);
                if (kv.Length != 2) continue;

                var key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                var value = Uri.UnescapeDataString(kv[1]);

                if (key == "sslmode" && Enum.TryParse<SslMode>(value, ignoreCase: true, out var sslMode))
                {
                    builder.SslMode = sslMode;
                }
                else if (key == "channel_binding" && Enum.TryParse<ChannelBinding>(value, ignoreCase: true, out var channelBinding))
                {
                    builder.ChannelBinding = channelBinding;
                }
            }
        }

        return builder.ConnectionString;
    }
}

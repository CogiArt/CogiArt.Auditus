// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace CogiArt.Auditus.Api.Infrastructure.Persistence;

/// <summary>
/// Registers the database context of Auditus (PostgreSQL, snake case names) with the connection string <c>ConnectionStrings:Default</c>;
/// the API and the reset from the command line use the same registration, so they always reach the same database.
/// </summary>
public static class AuditusDatabaseSetup
{
    public const string ConnectionStringName = "Default";

    private const string ConnectionStringsSection = "ConnectionStrings";

    /// <summary>The full configuration key of the connection string (the Windows installer writes its secret file under this name).</summary>
    public static readonly string ConnectionSettingKey = ConfigurationPath.Combine(ConnectionStringsSection, ConnectionStringName);

    /// <param name="services">The service collection that receives the context</param>
    /// <param name="configuration">Application configuration; supplies the connection string</param>
    public static IServiceCollection AddAuditusDatabase(this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<AuditusDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString(ConnectionStringName))
            .UseSnakeCaseNamingConvention());
}

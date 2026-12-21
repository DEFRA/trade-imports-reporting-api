using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using AdaskoTheBeAsT.MongoDbMigrations;
using Medallion.Threading.MongoDB;
using MongoDB.Driver;

namespace Defra.TradeImportsReportingApi.Api.Data.Mongo;

/// <summary>
/// Runs in StartAsync (rather than as a BackgroundService) so host startup waits for migrations
/// to finish. It is registered before the message bus, so no consumer runs until data is migrated.
/// </summary>
[ExcludeFromCodeCoverage]
public class MongoMigrationHostedService(ILogger<MongoMigrationHostedService> logger, IMongoDatabase mongoDatabase)
    : IHostedService
{
    private readonly MongoDistributedLock _lock = new("reporting-api-mongo-migration", mongoDatabase);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Mongo Migrations starting.");

        await using (await _lock.AcquireAsync(cancellationToken: cancellationToken))
        {
            using var engine = new MigrationEngineBuilder().UseDatabase(
                mongoDatabase.Client,
                mongoDatabase.DatabaseNamespace.DatabaseName
            );

            var result = await engine
                .UseAssembly(Assembly.GetExecutingAssembly())
                .UseSchemeValidation(false)
                .RunAsync(cancellationToken);

            if (!result.Success)
                throw new InvalidOperationException("Mongo Migrations Failed");
        }

        logger.LogInformation("Mongo Migrations completed.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

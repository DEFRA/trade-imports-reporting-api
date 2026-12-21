using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace Defra.TradeImportsReportingApi.Api.Data.Mongo.Migrations;

public abstract class BtmsMigration(string name, Version version) : IMigration
{
    public abstract Task UpAsync(MigrationContext context);

    public abstract Task DownAsync(MigrationContext context);

    public Version Version { get; } = version;
    public string Name { get; } = name;
}

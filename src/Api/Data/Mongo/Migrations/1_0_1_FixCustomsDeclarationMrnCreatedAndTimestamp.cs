using System.Diagnostics.CodeAnalysis;
using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Defra.TradeImportsReportingApi.Api.Data.Entities;
using MongoDB.Bson;
using MongoDB.Driver;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace Defra.TradeImportsReportingApi.Api.Data.Mongo.Migrations;

/// <summary>
/// ToCustomsDeclaration previously wrote MrnCreated and Timestamp swapped: mrnCreated held
/// ClearanceRequest.MessageSentAt (or DateTime.MinValue) and timestamp held the event Created.
/// This swaps them back to match what the API now writes.
///
/// The swap is not safe to repeat. It relies on the migration engine running each version once,
/// and on MongoMigrationHostedService completing before the message consumers start, so no
/// correctly mapped document exists in the collection when it runs.
/// </summary>
[ExcludeFromCodeCoverage]
public class FixCustomsDeclarationMrnCreatedAndTimestamp()
    : BtmsMigration("Fix Customs Declaration mrnCreated and timestamp", new Version(1, 0, 1))
{
    // Anything before this is treated as DateTime.MinValue, i.e. no clearance request had been received
    private static readonly DateTime s_minValueThreshold = DateTime.UnixEpoch;

    public override async Task UpAsync(MigrationContext context)
    {
        var pipeline = new[]
        {
            // Expressions are evaluated against the document before the update, so the fields swap in one step
            new BsonDocument(
                "$set",
                new BsonDocument
                {
                    { "mrnCreated", "$timestamp" },
                    {
                        "timestamp",
                        new BsonDocument(
                            "$cond",
                            new BsonArray
                            {
                                new BsonDocument("$gt", new BsonArray { "$mrnCreated", s_minValueThreshold }),
                                "$mrnCreated",
                                // No clearance request: keep Created so the TTL index does not expire the document
                                "$timestamp",
                            }
                        )
                    },
                }
            ),
        };

        var collection = context.Database.GetCollection<BsonDocument>(typeof(CustomsDeclaration).DataEntityName());

        await collection.UpdateManyAsync(
            Builders<BsonDocument>.Filter.Empty,
            Builders<BsonDocument>.Update.Pipeline(pipeline),
            cancellationToken: context.CancellationToken
        );
    }

    public override Task DownAsync(MigrationContext context)
    {
        // No down migration needed as this is a data correction task
        return Task.CompletedTask;
    }
}

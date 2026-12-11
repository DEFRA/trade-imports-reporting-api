using System.Text.Json;
using Amazon.SQS.Model;
using Defra.TradeImportsDataApi.Domain.CustomsDeclaration;
using Defra.TradeImportsDataApi.Domain.Events;
using Defra.TradeImportsDataApi.Domain.Ipaffs;
using Defra.TradeImportsReportingApi.Api.Data.Entities;
using Defra.TradeImportsReportingApi.Api.Data.Extensions;
using Defra.TradeImportsReportingApi.Api.Extensions;
using Defra.TradeImportsReportingApi.Api.Models;
using MongoDB.Driver;
using SlimMessageBus.Host;
using Trade.Gateway.Api.Contract.Certificate;
using Assert = Xunit.Assert;
using BtmsToCdsActivity = Defra.TradeImportsDataApi.Domain.Events.BtmsToCdsActivity;
using CommodityCheck = Defra.TradeImportsDataApi.Domain.CustomsDeclaration.CommodityCheck;
using CustomsDeclaration = Defra.TradeImportsReportingApi.Api.Data.Entities.CustomsDeclaration;
using Decision = Defra.TradeImportsReportingApi.Api.Data.Entities.Decision;
using Finalisation = Defra.TradeImportsReportingApi.Api.Data.Entities.Finalisation;
using ImportPreNotification = Defra.TradeImportsDataApi.Domain.Ipaffs.ImportPreNotification;

namespace Defra.TradeImportsReportingApi.Api.IntegrationTests.Scenarios;

public class ScenarioTestBase(SqsTestFixture sqsTestFixture) : SqsTestBase, IAsyncLifetime
{
    public required IMongoCollection<CustomsDeclaration> CustomsDeclarations { get; set; }
    public required IMongoCollection<Defra.TradeImportsReportingApi.Api.Data.Entities.ImportPreNotification> ImportPreNotifications { get; set; }
    public required IMongoCollection<TracesChed> TracesCheds { get; set; }
    public required IMongoCollection<Finalisation> Finalisations { get; set; }
    public required IMongoCollection<Decision> Decisions { get; set; }
    public required IMongoCollection<Request> Requests { get; set; }
    public required IMongoCollection<Notification> Notifications { get; set; }
    public required IMongoCollection<Defra.TradeImportsReportingApi.Api.Data.Entities.BtmsToCdsActivity> BtmsToCdsActivities { get; set; }
    public required IMongoCollection<ChedReservation> ChedReservations { get; set; }
    public required VerifySettings JsonVerifySettings { get; set; }

    public async Task InitializeAsync()
    {
        Finalisations = GetMongoCollection<Finalisation>();
        Decisions = GetMongoCollection<Decision>();
        Requests = GetMongoCollection<Request>();
        Notifications = GetMongoCollection<Notification>();
        TracesCheds = GetMongoCollection<TracesChed>();
        BtmsToCdsActivities = GetMongoCollection<Defra.TradeImportsReportingApi.Api.Data.Entities.BtmsToCdsActivity>();
        CustomsDeclarations = GetMongoCollection<CustomsDeclaration>();
        ImportPreNotifications =
            GetMongoCollection<Defra.TradeImportsReportingApi.Api.Data.Entities.ImportPreNotification>();
        ChedReservations = GetMongoCollection<ChedReservation>();

        await WaitForReportsToSettle();

        await Finalisations.DeleteManyAsync(FilterDefinition<Finalisation>.Empty);
        await Decisions.DeleteManyAsync(FilterDefinition<Decision>.Empty);
        await Requests.DeleteManyAsync(FilterDefinition<Request>.Empty);
        await Notifications.DeleteManyAsync(FilterDefinition<Notification>.Empty);
        await TracesCheds.DeleteManyAsync(FilterDefinition<TracesChed>.Empty);
        await BtmsToCdsActivities.DeleteManyAsync(
            FilterDefinition<Defra.TradeImportsReportingApi.Api.Data.Entities.BtmsToCdsActivity>.Empty
        );
        await CustomsDeclarations.DeleteManyAsync(FilterDefinition<CustomsDeclaration>.Empty);
        await ImportPreNotifications.DeleteManyAsync(
            FilterDefinition<Defra.TradeImportsReportingApi.Api.Data.Entities.ImportPreNotification>.Empty
        );
        await ChedReservations.DeleteManyAsync(FilterDefinition<ChedReservation>.Empty);

        JsonVerifySettings = new VerifySettings();
        JsonVerifySettings.UseStrictJson();
        JsonVerifySettings.DontScrubDateTimes();
        JsonVerifySettings.DontIgnoreEmptyCollections();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task WaitForReportsToSettle()
    {
        var previous = -1L;

        for (var i = 0; i < 40; i++)
        {
            var total =
                await Finalisations.CountDocumentsAsync(FilterDefinition<Finalisation>.Empty)
                + await Decisions.CountDocumentsAsync(FilterDefinition<Decision>.Empty)
                + await Requests.CountDocumentsAsync(FilterDefinition<Request>.Empty)
                + await Notifications.CountDocumentsAsync(FilterDefinition<Notification>.Empty)
                + await TracesCheds.CountDocumentsAsync(FilterDefinition<TracesChed>.Empty)
                + await ChedReservations.CountDocumentsAsync(FilterDefinition<ChedReservation>.Empty)
                + await BtmsToCdsActivities.CountDocumentsAsync(
                    FilterDefinition<Defra.TradeImportsReportingApi.Api.Data.Entities.BtmsToCdsActivity>.Empty
                )
                + await CustomsDeclarations.CountDocumentsAsync(FilterDefinition<CustomsDeclaration>.Empty);

            if (total == previous)
                return;

            previous = total;
            await Task.Delay(250);
        }
    }

    protected static Dictionary<string, MessageAttributeValue> CreateMessageAttributes<T>(
        ResourceEvent<T> resourceEvent
    )
    {
        var messageAttributes = new Dictionary<string, MessageAttributeValue>
        {
            {
                "MessageType",
                new MessageAttributeValue
                {
                    DataType = "String",
                    StringValue = new AssemblyQualifiedNameMessageTypeResolver().ToName(typeof(ResourceEvent<T>)),
                }
            },
            {
                MessageBusHeaders.ResourceId,
                new MessageAttributeValue { DataType = "String", StringValue = resourceEvent.ResourceId }
            },
            {
                MessageBusHeaders.ResourceType,
                new MessageAttributeValue { DataType = "String", StringValue = resourceEvent.ResourceType }
            },
        };

        if (resourceEvent.SubResourceType is not null)
        {
            messageAttributes.Add(
                MessageBusHeaders.SubResourceType,
                new MessageAttributeValue { DataType = "String", StringValue = resourceEvent.SubResourceType }
            );
        }

        return messageAttributes;
    }

    protected static Dictionary<string, MessageAttributeValue> CreateMessageAttributes<T>(
        BtmsActivityEvent<T> activityEvent
    )
    {
        var messageAttributes = new Dictionary<string, MessageAttributeValue>
        {
            {
                "MessageType",
                new MessageAttributeValue
                {
                    DataType = "String",
                    StringValue = new AssemblyQualifiedNameMessageTypeResolver().ToName(typeof(BtmsActivityEvent<T>)),
                }
            },
            {
                MessageBusHeaders.ResourceId,
                new MessageAttributeValue { DataType = "String", StringValue = activityEvent.ResourceId }
            },
            {
                MessageBusHeaders.ResourceType,
                new MessageAttributeValue { DataType = "String", StringValue = activityEvent.ResourceType }
            },
        };

        if (activityEvent.SubResourceType is not null)
        {
            messageAttributes.Add(
                MessageBusHeaders.SubResourceType,
                new MessageAttributeValue { DataType = "String", StringValue = activityEvent.SubResourceType }
            );
        }

        return messageAttributes;
    }

    protected async Task SendMessage<T>(
        ResourceEvent<T> resourceEvent,
        Dictionary<string, MessageAttributeValue>? messageAttributes = null
    ) =>
        await sqsTestFixture.ResourceEventsQueue.SendMessage(
            JsonSerializer.Serialize(resourceEvent),
            messageAttributes
        );

    protected async Task SendTracesChedMessage(
        ResourceEvent<TracesChedEvent> resourceEvent,
        Dictionary<string, MessageAttributeValue>? messageAttributes = null
    ) =>
        await sqsTestFixture.TracesChedEventsQueue.SendMessage(
            JsonSerializer.Serialize(resourceEvent),
            messageAttributes
        );

    protected static ResourceEvent<T> CreateResourceEvent<T>(
        string resourceId,
        string resourceType,
        T resource,
        string? subResourceType = null
    ) =>
        new()
        {
            ResourceId = resourceId,
            ResourceType = resourceType,
            SubResourceType = subResourceType,
            Operation = "Created",
            Resource = resource,
        };

    protected async Task WaitForRequestMrn(string mrn, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var requests = await Requests.FindAsync(Builders<Request>.Filter.Eq(x => x.Mrn, mrn));

                return (await requests.ToListAsync()).Count == count;
            })
        );
    }

    protected async Task WaitForDecisionMrn(string mrn, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var decisions = await Decisions.FindAsync(Builders<Decision>.Filter.Eq(x => x.Mrn, mrn));

                return (await decisions.ToListAsync()).Count == count;
            })
        );
    }

    protected async Task WaitForFinalisationMrn(string mrn, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var finalisations = await Finalisations.FindAsync(Builders<Finalisation>.Filter.Eq(x => x.Mrn, mrn));

                return (await finalisations.ToListAsync()).Count == count;
            })
        );
    }

    protected async Task WaitForNotificationChed(string ched, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var notifications = await Notifications.FindAsync(
                    Builders<Notification>.Filter.Eq(x => x.ReferenceNumber, ched)
                );

                return (await notifications.ToListAsync()).Count == count;
            })
        );
    }

    protected async Task WaitForTracesChed(string ched, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var tracesCheds = await TracesCheds.FindAsync(Builders<TracesChed>.Filter.Eq(x => x.Id, ched));

                return (await tracesCheds.ToListAsync()).Count == count;
            })
        );
    }

    protected Task WaitForTracesChedQueueEmpty() => sqsTestFixture.TracesChedEventsQueue.WaitForEmpty();

    protected async Task WaitForActivity(string mrn, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var decisions = await BtmsToCdsActivities.FindAsync(
                    Builders<Defra.TradeImportsReportingApi.Api.Data.Entities.BtmsToCdsActivity>.Filter.Eq(
                        x => x.Mrn,
                        mrn
                    )
                );

                return (await decisions.ToListAsync()).Count == count;
            })
        );
    }

    protected static DateTime[] CreateIntervals(DateTime from, DateTime to, int numberRequired = 1)
    {
        var totalTicks = to.Ticks - from.Ticks;
        var denominator = numberRequired + 1;
        var result = new DateTime[numberRequired];

        for (var i = 1; i <= numberRequired; i++)
        {
            var ticks = from.Ticks + totalTicks * i / denominator;

            result[i - 1] = new DateTime(ticks, from.Kind);
        }

        return result;
    }

    protected async Task SendNotification(
        DateTime created,
        string? ched = null,
        DateTime? updated = null,
        string type = ImportPreNotificationType.CVEDA,
        bool wait = true
    )
    {
        ched ??= Guid.NewGuid().ToString();

        var resourceEvent = CreateResourceEvent(
            ched,
            ResourceEventResourceTypes.ImportPreNotification,
            new ImportPreNotificationEvent
            {
                Id = "test",
                Created = created,
                Updated = updated ?? created,
                ImportPreNotification = new ImportPreNotification { ImportNotificationType = type },
            }
        );

        await SendMessage(resourceEvent, CreateMessageAttributes(resourceEvent));

        if (wait)
            await WaitForNotificationChed(ched);
    }

    protected async Task SendTracesChed(
        DateTime issued,
        string? ched = null,
        DateTime? lastUpdated = null,
        string type = "CHEDA",
        bool wait = true
    )
    {
        ched ??= Guid.NewGuid().ToString();

        var resourceEvent = CreateResourceEvent(
            ched,
            "TracesChed",
            new TracesChedEvent
            {
                Id = ched,
                Created = issued,
                Updated = lastUpdated ?? issued,
                Ched = new DefraUNVTDCHEDProfile
                {
                    LastUpdated = lastUpdated ?? issued,
                    ExchangedDocument = new ExchangedDocument
                    {
                        Identifier = $"{type}.GB.2025.{ched}",
                        IssueDateTime = issued,
                    },
                    SpecifiedConsignment = new Consignment(),
                },
            }
        );

        await sqsTestFixture.TracesChedEventsQueue.SendMessage(
            JsonSerializer.Serialize(resourceEvent),
            CreateMessageAttributes(resourceEvent)
        );

        if (wait)
            await WaitForTracesChed(ched);
    }

    protected async Task SendClearanceRequest(DateTime messageSentAt, string? mrn = null, bool wait = true)
    {
        mrn ??= Guid.NewGuid().ToString();

        var resourceEvent = CreateResourceEvent(
            mrn,
            ResourceEventResourceTypes.CustomsDeclaration,
            new CustomsDeclarationEvent
            {
                Id = "test",
                ClearanceRequest = new ClearanceRequest { MessageSentAt = messageSentAt },
            },
            ResourceEventSubResourceTypes.ClearanceRequest
        );

        await SendMessage(resourceEvent, CreateMessageAttributes(resourceEvent));

        if (wait)
            await WaitForRequestMrn(mrn);
    }

    protected async Task SendDecision(
        DateTime mrnCreated,
        DateTime decisionCreated,
        string? mrn = null,
        string decisionCode = DecisionCode.NoMatch,
        bool wait = true
    )
    {
        mrn ??= Guid.NewGuid().ToString();

        var resourceEvent = CreateResourceEvent(
            mrn,
            ResourceEventResourceTypes.CustomsDeclaration,
            new CustomsDeclarationEvent
            {
                Id = mrn,
                Created = mrnCreated,
                ClearanceRequest = new ClearanceRequest
                {
                    MessageSentAt = mrnCreated,
                    Commodities =
                    [
                        new Commodity()
                        {
                            ItemNumber = 1,
                            TaricCommodityCode = "1234856",
                            GoodsDescription = "This is goods description",
                            SupplementaryUnits = 4,
                            Documents =
                            [
                                new ImportDocument()
                                {
                                    DocumentCode = "N853",
                                    DocumentReference = new ImportDocumentReference("GBCHD2024.5343259"),
                                },
                            ],
                            Checks = [new CommodityCheck() { CheckCode = "H222", DepartmentCode = "PHA" }],
                        },
                    ],
                },
                ClearanceDecision = new ClearanceDecision
                {
                    Created = decisionCreated,
                    Items =
                    [
                        new ClearanceDecisionItem
                        {
                            ItemNumber = 1,
                            Checks = [new ClearanceDecisionCheck { CheckCode = "H222", DecisionCode = decisionCode }],
                        },
                    ],
                    Results =
                    [
                        new ClearanceDecisionResult
                        {
                            ItemNumber = 1,
                            Level = 1,
                            RuleName = "DecisionResultTestRuleName",
                            Mode = "Active",
                            DecisionCode = decisionCode,
                            CheckCode = "H222",
                            DocumentCode = "N853",
                            DocumentReference = "GBCHD2024.5343259",
                        },
                    ],
                },
                Finalisation = new TradeImportsDataApi.Domain.CustomsDeclaration.Finalisation()
                {
                    MessageSentAt = mrnCreated,
                    IsManualRelease = false,
                    FinalState = "0",
                    ExternalVersion = 1,
                },
            },
            ResourceEventSubResourceTypes.ClearanceDecision
        );

        await SendMessage(resourceEvent, CreateMessageAttributes(resourceEvent));

        if (wait)
            await WaitForDecisionMrn(mrn);
    }

    protected async Task SendFinalisation(
        DateTime messageSentAt,
        string? mrn = null,
        bool isCancelled = false,
        bool isManualRelease = false,
        bool wait = true,
        DateTime? mrnCreated = null
    )
    {
        mrn ??= Guid.NewGuid().ToString();

        var resourceEvent = CreateResourceEvent(
            mrn,
            ResourceEventResourceTypes.CustomsDeclaration,
            new CustomsDeclarationEvent
            {
                Id = mrn,
                Created = mrnCreated ?? messageSentAt,
                ClearanceRequest = new ClearanceRequest
                {
                    MessageSentAt = messageSentAt,
                    Commodities =
                    [
                        new Commodity()
                        {
                            ItemNumber = 1,
                            TaricCommodityCode = "1234856",
                            GoodsDescription = "This is goods description",
                            SupplementaryUnits = 4,
                            Documents =
                            [
                                new ImportDocument()
                                {
                                    DocumentCode = "N853",
                                    DocumentReference = new ImportDocumentReference("GBCHD2024.5343259"),
                                },
                            ],
                            Checks =
                            [
                                new CommodityCheck() { CheckCode = "H222", DepartmentCode = "PHA" },
                                new CommodityCheck() { CheckCode = "H224", DepartmentCode = "PHA" },
                            ],
                        },
                    ],
                },
                ClearanceDecision = new ClearanceDecision()
                {
                    Items =
                    [
                        new ClearanceDecisionItem()
                        {
                            ItemNumber = 1,
                            Checks =
                            [
                                new ClearanceDecisionCheck() { CheckCode = "H222", DecisionCode = "C03" },
                                new ClearanceDecisionCheck()
                                {
                                    CheckCode = "H224",
                                    DecisionCode = "X00",
                                    DecisionReasons = ["No match decision Reason"],
                                },
                            ],
                        },
                    ],
                    Results =
                    [
                        new ClearanceDecisionResult
                        {
                            ItemNumber = 1,
                            Mode = "Active",
                            DecisionCode = "C03",
                            CheckCode = "H222",
                            Level = 1,
                            DocumentCode = "N853",
                            DocumentReference = "GBCHD2024.5343259",
                        },
                        new ClearanceDecisionResult
                        {
                            ItemNumber = 1,
                            Mode = "Active",
                            DecisionCode = "X00",
                            CheckCode = "H224",
                            Level = 1,
                            DocumentCode = "N853",
                            DocumentReference = "GBCHD2024.5343259",
                        },
                    ],
                },
                Finalisation = new Defra.TradeImportsDataApi.Domain.CustomsDeclaration.Finalisation
                {
                    ExternalVersion = 1,
                    FinalState = isCancelled ? "1" : "0",
                    IsManualRelease = isManualRelease,
                    MessageSentAt = messageSentAt,
                },
            },
            ResourceEventSubResourceTypes.Finalisation
        );

        await SendMessage(resourceEvent, CreateMessageAttributes(resourceEvent));

        if (wait)
            await WaitForFinalisationMrn(mrn);
    }

    protected async Task SendBtmsToCdsActivity(DateTime sent, string? mrn = null, bool wait = true)
    {
        mrn ??= Guid.NewGuid().ToString();
        var @event = new BtmsActivityEvent<BtmsToCdsActivity>()
        {
            ResourceId = mrn,
            ResourceType = ResourceEventResourceTypes.CustomsDeclaration,
            SubResourceType = ResourceEventSubResourceTypes.ClearanceDecision,
            OriginatingServiceName = "int-tests",
            Activity = new BtmsToCdsActivity()
            {
                CorrelationId = "123",
                ResponseStatusCode = 200,
                ResponseTimestamp = sent,
            },
        };

        await sqsTestFixture.ActivityEventsQueue.SendMessage(
            JsonSerializer.Serialize(@event),
            CreateMessageAttributes(@event)
        );

        if (wait)
            await WaitForActivity(mrn);
    }

    protected async Task SendChedReservation(
        DateTime timestamp,
        string chedId,
        string mrn,
        bool wait = true,
        string status = "Reserved"
    )
    {
        var resourceId = $"{chedId}_{mrn}";

        var resourceEvent = CreateResourceEvent(
            resourceId,
            ResourceEventResourceTypes.ChedReservation,
            new ChedReservationEvent
            {
                Id = resourceId,
                Reservation = new Defra.TradeImportsDataApi.Domain.Traces.Reservation
                {
                    ChedId = chedId,
                    Mrn = mrn,
                    Status = status,
                    Timestamp = timestamp,
                    Commodities = [],
                },
            }
        ) with
        {
            Timestamp = timestamp,
        };

        await sqsTestFixture.ChedReservationsQueue.SendMessage(
            JsonSerializer.Serialize(resourceEvent),
            CreateMessageAttributes(resourceEvent)
        );

        if (wait)
            await WaitForChedReservation(resourceId);
    }

    protected async Task SendChedReservationDeleted(DateTime timestamp, string chedId, string mrn)
    {
        var resourceId = $"{chedId}_{mrn}";

        var resourceEvent = new ResourceEvent<ChedReservationEvent>
        {
            ResourceId = resourceId,
            ResourceType = ResourceEventResourceTypes.ChedReservation,
            Operation = ResourceEventOperations.Deleted,
            Timestamp = timestamp,
        };

        await sqsTestFixture.ChedReservationsQueue.SendMessage(
            JsonSerializer.Serialize(resourceEvent),
            CreateMessageAttributes(resourceEvent)
        );
    }

    protected async Task WaitForChedReservation(string resourceId, int count = 1)
    {
        Assert.True(
            await AsyncWaiter.WaitForAsync(async () =>
            {
                var reservations = await ChedReservations.FindAsync(
                    Builders<ChedReservation>.Filter.Eq(x => x.ResourceId, resourceId)
                );

                return (await reservations.ToListAsync()).Count == count;
            })
        );
    }
}

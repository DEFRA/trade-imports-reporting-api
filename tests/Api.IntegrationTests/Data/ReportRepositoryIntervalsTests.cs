using Defra.TradeImportsReportingApi.Api.Data;
using Defra.TradeImportsReportingApi.Api.Data.Entities;
using FluentAssertions;
using MongoDB.Driver;

namespace Defra.TradeImportsReportingApi.Api.IntegrationTests.Repository;

public class ReportRepositoryIntervalsTests : IntegrationTestBase, IAsyncLifetime
{
    private readonly IMongoCollection<Finalisation> _finalisations;
    private readonly IMongoCollection<Decision> _decisions;
    private readonly IMongoCollection<Request> _requests;
    private readonly IMongoCollection<Notification> _notifications;
    private readonly ReportRepository _repository;

    public ReportRepositoryIntervalsTests()
    {
        _finalisations = GetMongoCollection<Finalisation>();
        _decisions = GetMongoCollection<Decision>();
        _requests = GetMongoCollection<Request>();
        _notifications = GetMongoCollection<Notification>();
        _repository = new ReportRepository(new MongoDbContext(_finalisations.Database));
    }

    [Fact]
    public async Task Intervals_ShouldReturnExpectedResults()
    {
        var from = new DateTime(2025, 9, 3, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(1);
        DateTime[] intervals = [from.AddHours(8), from.AddHours(16)];

        await _finalisations.InsertManyAsync(
            [
                new Finalisation
                {
                    Id = "F1",
                    Timestamp = from.AddHours(1),
                    Mrn = "MRN1",
                    ReleaseType = ReleaseType.Automatic,
                },
                new Finalisation
                {
                    Id = "F2",
                    Timestamp = from.AddHours(2),
                    Mrn = "MRN1",
                    ReleaseType = ReleaseType.Manual,
                },
                new Finalisation
                {
                    Id = "F3",
                    Timestamp = from.AddHours(8),
                    Mrn = "MRN1",
                    ReleaseType = ReleaseType.Automatic,
                },
                new Finalisation
                {
                    Id = "F4",
                    Timestamp = from.AddHours(9),
                    Mrn = "RELEASE_ONLY",
                    ReleaseType = ReleaseType.Manual,
                },
                new Finalisation
                {
                    Id = "F5",
                    Timestamp = from.AddHours(17),
                    Mrn = "MRN3",
                    ReleaseType = ReleaseType.Automatic,
                },
            ]
        );
        await _decisions.InsertManyAsync(
            [
                new Decision
                {
                    Id = "D1",
                    MrnCreated = from.AddHours(1),
                    Timestamp = from.AddHours(1),
                    Mrn = "MRN1",
                    Match = true,
                },
                new Decision
                {
                    Id = "D2",
                    MrnCreated = from.AddHours(2),
                    Timestamp = from.AddHours(2),
                    Mrn = "MRN1",
                    Match = false,
                },
                new Decision
                {
                    Id = "D3",
                    MrnCreated = from.AddHours(9),
                    Timestamp = from.AddHours(9),
                    Mrn = "MRN1",
                    Match = true,
                },
                new Decision
                {
                    Id = "D4",
                    MrnCreated = from.AddHours(10),
                    Timestamp = from.AddHours(10),
                    Mrn = "NO_FINALISATION",
                    Match = false,
                },
                new Decision
                {
                    Id = "D5",
                    MrnCreated = from.AddHours(17),
                    Timestamp = from.AddHours(17),
                    Mrn = "MRN3",
                    Match = true,
                },
            ]
        );
        await _requests.InsertManyAsync(
            [
                new Request
                {
                    Id = "R1",
                    Timestamp = from.AddHours(1),
                    Mrn = "MRN1",
                },
                new Request
                {
                    Id = "R2",
                    Timestamp = from.AddHours(2),
                    Mrn = "MRN1",
                },
                new Request
                {
                    Id = "R3",
                    Timestamp = from.AddHours(9),
                    Mrn = "MRN1",
                },
                new Request
                {
                    Id = "R4",
                    Timestamp = from.AddHours(3),
                    Mrn = "MRN2",
                },
                new Request
                {
                    Id = "R5",
                    Timestamp = from.AddHours(17),
                    Mrn = "MRN3",
                },
            ]
        );
        await _notifications.InsertManyAsync(
            [
                new Notification
                {
                    Id = "N1",
                    NotificationCreated = from.AddHours(1),
                    Timestamp = from.AddHours(1),
                    ReferenceNumber = "CHED1",
                    NotificationType = NotificationType.ChedA,
                },
                new Notification
                {
                    Id = "N2",
                    NotificationCreated = from.AddHours(9),
                    Timestamp = from.AddHours(10),
                    ReferenceNumber = "CHED1",
                    NotificationType = NotificationType.ChedP,
                },
                new Notification
                {
                    Id = "N3",
                    NotificationCreated = from.AddHours(2),
                    Timestamp = from.AddHours(11),
                    ReferenceNumber = "CHED2",
                    NotificationType = NotificationType.ChedD,
                },
                new Notification
                {
                    Id = "N4",
                    NotificationCreated = from.AddHours(17),
                    Timestamp = from.AddHours(18),
                    ReferenceNumber = "CHED3",
                    NotificationType = NotificationType.ChedPP,
                },
            ]
        );

        var releasesTask = _repository.GetReleasesIntervals(from, to, intervals, CancellationToken.None);
        var matchesTask = _repository.GetMatchesIntervals(from, to, intervals, CancellationToken.None);
        var requestsTask = _repository.GetClearanceRequestsIntervals(from, to, intervals, CancellationToken.None);
        var notificationsTask = _repository.GetNotificationsIntervals(from, to, intervals, CancellationToken.None);

        await Task.WhenAll(releasesTask, matchesTask, requestsTask, notificationsTask);

        (await releasesTask)
            .Should()
            .Equal(
                new ReleasesBucket(from, new ReleasesSummary(0, 1, 1)),
                new ReleasesBucket(from.AddHours(8), new ReleasesSummary(1, 1, 2)),
                new ReleasesBucket(from.AddHours(16), new ReleasesSummary(1, 0, 1))
            );
        (await matchesTask)
            .Should()
            .Equal(
                new MatchesBucket(from, new MatchesSummary(0, 1, 1)),
                new MatchesBucket(from.AddHours(8), new MatchesSummary(1, 1, 2)),
                new MatchesBucket(from.AddHours(16), new MatchesSummary(1, 0, 1))
            );
        (await requestsTask)
            .Should()
            .Equal(
                new ClearanceRequestsBucket(from, new ClearanceRequestsSummary(1, 3)),
                new ClearanceRequestsBucket(from.AddHours(8), new ClearanceRequestsSummary(1, 1)),
                new ClearanceRequestsBucket(from.AddHours(16), new ClearanceRequestsSummary(1, 1))
            );
        (await notificationsTask)
            .Should()
            .Equal(
                new NotificationsBucket(from, new NotificationsSummary(0, 0, 0, 1, 1)),
                new NotificationsBucket(from.AddHours(8), new NotificationsSummary(0, 1, 0, 0, 1)),
                new NotificationsBucket(from.AddHours(16), new NotificationsSummary(0, 0, 1, 0, 1))
            );
    }

    [Fact]
    public async Task MatchesIntervals_ShouldNotLoseDecisionsWhenFilteringByMrn()
    {
        var from = new DateTime(2025, 9, 3, 0, 0, 0, DateTimeKind.Utc);
        var to = from.AddDays(1);
        DateTime[] intervals = [from.AddHours(8), from.AddHours(16)];

        await _finalisations.InsertManyAsync(
            [
                new Finalisation
                {
                    Id = "FM1",
                    Timestamp = from.AddHours(23),
                    Mrn = "MIXED",
                    ReleaseType = ReleaseType.Manual,
                },
                new Finalisation
                {
                    Id = "FC1",
                    Timestamp = from.AddHours(23),
                    Mrn = "CANCELLED",
                    ReleaseType = ReleaseType.Cancelled,
                },
            ]
        );
        await _decisions.InsertManyAsync(
            [
                new Decision
                {
                    Id = "DM1",
                    MrnCreated = from.AddHours(1),
                    Timestamp = from.AddHours(1),
                    Mrn = "MIXED",
                    Match = true,
                },
                new Decision
                {
                    Id = "DM2",
                    MrnCreated = from.AddHours(2),
                    Timestamp = from.AddHours(2),
                    Mrn = "MIXED",
                    Match = false,
                },
                new Decision
                {
                    Id = "DM3",
                    MrnCreated = from.AddHours(9),
                    Timestamp = from.AddHours(9),
                    Mrn = "MIXED",
                    Match = false,
                },
                new Decision
                {
                    Id = "DM4",
                    MrnCreated = from.AddHours(10),
                    Timestamp = from.AddHours(10),
                    Mrn = "MIXED",
                    Match = true,
                },
                new Decision
                {
                    Id = "DM5",
                    MrnCreated = from.AddHours(17),
                    Timestamp = from.AddHours(17),
                    Mrn = "MIXED",
                    Match = false,
                },
                new Decision
                {
                    Id = "DC1",
                    MrnCreated = from.AddHours(3),
                    Timestamp = from.AddHours(3),
                    Mrn = "CANCELLED",
                    Match = false,
                },
                new Decision
                {
                    Id = "DC2",
                    MrnCreated = from.AddHours(11),
                    Timestamp = from.AddHours(11),
                    Mrn = "CANCELLED",
                    Match = true,
                },
            ]
        );

        var results = await _repository.GetMatchesIntervals(from, to, intervals, CancellationToken.None);

        results
            .Should()
            .Equal(
                new MatchesBucket(from, new MatchesSummary(1, 0, 1)),
                new MatchesBucket(from.AddHours(8), new MatchesSummary(2, 0, 2)),
                new MatchesBucket(from.AddHours(16), MatchesSummary.Empty)
            );
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _finalisations.DeleteManyAsync(FilterDefinition<Finalisation>.Empty),
            _decisions.DeleteManyAsync(FilterDefinition<Decision>.Empty),
            _requests.DeleteManyAsync(FilterDefinition<Request>.Empty),
            _notifications.DeleteManyAsync(FilterDefinition<Notification>.Empty)
        );
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

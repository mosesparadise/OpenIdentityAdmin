using System.Diagnostics.Metrics;
using IdentityPlatform.Host.Tests.Features.Accounts;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using BrowserSetup = IdentityPlatform.Admin.Bff.Features.Storage.Setup;
using WorkerSetup = IdentityPlatform.Worker.Features.Storage.Setup;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Verify the real meter subscriptions and fail-safe queue alert transitions without external exporters.</summary>
[Collection(AdministratorTelemetryIsolation.Name)]
public sealed class QueueDiagnosticsTests
{
    private const string PlatformQueue = "Platform", BrowserQueue = "Browser", TicketQueue = "Ticket";
    private const int OutcomeTags = 2, TimeoutSeconds = 10;
    private const string Worker = "IdentityPlatform.Worker.Queues", Sessions = "IdentityPlatform.Sessions.Queues";
    private const string Canary = "IdentityPlatform.Unapproved.Queues", Unapproved = "unapproved.measurement";
    private const string Enabled = "AuditDelivery:Enabled", Destination = "AuditDelivery:Directory", Provider = "Database:Provider";
    private const string Postgres = "PostgreSql", Platform = "ConnectionStrings:platform", Browser = "ConnectionStrings:adminsessions";
    private const string Connection = "Host=localhost;Database=unused", Queue = "queue", Outcome = "outcome", Retry = "Retry";
    private const string Pending = "identity.queue.pending", Age = "identity.queue.sample.age", Delay = "identity.queue.delay";
    private const string Available = "identity.queue.available", Capped = "identity.queue.capped", Polls = "identity.queue.polls";
    private const string Delivery = "identity.audit.outcomes", Discovered = "identity.audit.discovered";
    private const int FlushMilliseconds = 5000, Threshold = 300, Limit = 64, AgeSeconds = 20;
    private const long Now = 1800000000;
    private static readonly string[] Jobs = ["ApplicationGrants", "SubjectGrants", "CatalogueDeletion", "AccountDeletion"];

    /// <summary>Check each owner separately so the SDK cannot aggregate measurements from a second live test host.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Given_QueueOwners_When_Flushed_Then_OnlyLocalEnabledMeasurementsAreExported(bool worker, bool enabled)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.Configuration[Provider] = Postgres;
            builder.Configuration[worker ? Platform : Browser] = Connection;
            builder.Configuration[Enabled] = enabled.ToString();
            builder.Configuration[Destination] = directory.FullName;
            builder.Services.AddSingleton<TimeProvider>(new Clock());
            if (worker)
            {
                WorkerSetup.AddStorage(builder);
            }
            else
            {
                BrowserSetup.AddStorage(builder);
            }
            var exported = new List<Metric>();
            builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddReader(
                new BaseExportingMetricReader(new InMemoryExporter<Metric>(exported))));
            await using var app = builder.Build();
            var provider = app.Services.GetRequiredService<MeterProvider>();
            using var canary = new Meter(Canary);
            canary.CreateCounter<long>(Unapproved).Add(1);
            var metrics = app.Services.GetService<QueueMetrics>();
            if (!worker && !enabled)
            {
                Assert.Null(metrics);
                Assert.True(provider.ForceFlush(FlushMilliseconds));
                Assert.Empty(exported);
                return;
            }
            Emit(Assert.IsType<QueueMetrics>(metrics), worker, enabled);
            Assert.True(provider.ForceFlush(FlushMilliseconds));
            RequireMeasurements(exported, worker, enabled);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Populate representative measurements using only the registration's own queues.</summary>
    private static void Emit(QueueMetrics metrics, bool worker, bool enabled)
    {
        var logger = new Events();
        foreach (var health in metrics.Queues)
        {
            health.Observe(new QueueSample(Limit, true, Threshold, Now - AgeSeconds), logger);
            metrics.Poll(health.Queue);
        }
        if (enabled)
        {
            var journal = worker ? AuditJournal.Platform : AuditJournal.Ticket;
            metrics.Discover(journal, Limit);
            metrics.Record(journal, DeliveryOutcome.Retry);
        }
    }

    /// <summary>Reject unexpected streams, destinations and tag dimensions including those from unrelated meters.</summary>
    private static void RequireMeasurements(List<Metric> exported, bool worker, bool enabled)
    {
        string[] queues = !worker ? [BrowserQueue, TicketQueue] : enabled ? [.. Jobs, PlatformQueue] : Jobs;
        string[] sorted = [.. queues.Order(StringComparer.Ordinal)];
        string[] expected = [Pending, Capped, Age, Available, Delay, Polls];
        if (enabled)
        {
            expected = [.. expected, Delivery, Discovered];
        }
        Assert.Equal(expected.Order(), exported.Select(metric => metric.Name).Order());
        foreach (var metric in exported)
        {
            Assert.Equal(worker ? Worker : Sessions, metric.MeterName);
            var actual = new List<string>();
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var tags = new Dictionary<string, object?>();
                foreach (var tag in point.Tags)
                {
                    tags.Add(tag.Key, tag.Value);
                }
                Assert.Equal(metric.Name == Delivery ? OutcomeTags : 1, tags.Count);
                if (metric.Name == Delivery)
                {
                    Assert.Equal(Retry, tags[Outcome]);
                }
                actual.Add(Assert.IsType<string>(tags[Queue]));
                if (metric.Name is not (Polls or Delivery or Discovered))
                {
                    var value = metric.Name switch
                    {
                        Pending => Limit,
                        Delay => Threshold,
                        Age => AgeSeconds,
                        _ => 1
                    };
                    Assert.Equal(value, point.GetGaugeLastValueLong());
                }
            }
            string[] targets = metric.Name is Delivery or Discovered ? [worker ? PlatformQueue : TicketQueue] : sorted;
            Assert.Equal(targets, actual.Order(StringComparer.Ordinal));
        }
    }

    /// <summary>Do not conflate failed measurements with a draining queue or emit the same alert every sample.</summary>
    [Fact]
    public void Given_DelayedWork_When_ObservationsFail_Then_RecoveryIsIndependentAndDeduplicated()
    {
        var events = new Events();
        var health = new QueueHealth(WorkQueue.Ticket);
        Assert.False(health.Healthy);
        var delayed = new QueueSample(1, false, Threshold, Now);
        health.Observe(delayed, events);
        health.Observe(delayed, events);
        health.Observe(null, events);
        health.Observe(null, events);
        Assert.False(health.Healthy);
        Assert.Equal(delayed, health.Last);
        Assert.Equal([2201], events.Ids);
        health.Observe(null, events);
        health.Observe(null, events);
        health.Observe(delayed, events);
        Assert.True(health.Healthy);
        Assert.Equal([2201, 2203, 2204], events.Ids);
        health.Observe(delayed with
        {
            Delay = Threshold - 1
        }, events);
        health.Observe(new QueueSample(0, false, 0, Now), events);
        Assert.Equal([2201, 2203, 2204, 2202], events.Ids);
    }

    /// <summary>A missing store must surface as unavailable without echoing an exception or blocking clean shutdown.</summary>
    [Fact]
    public async Task Given_MissingStore_When_SamplerRuns_Then_NoFalseZeroOrShutdownFailureIsReported()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        var events = new Events();
        var token = TestContext.Current.CancellationToken;
        using var metrics = new QueueMetrics(Worker, new Clock(), WorkQueue.Platform);
        using var sampler = new QueueSampler<PlatformDbContext>(services.GetRequiredService<IServiceScopeFactory>(), metrics, new Clock(), events);
        await sampler.SampleAsync(token);
        await sampler.SampleAsync(token);
        await sampler.StartAsync(token);
        try
        {
            await events.Alert.Task.WaitAsync(TimeSpan.FromSeconds(TimeoutSeconds), token);
        }
        finally { await sampler.StopAsync(token); }
        Assert.Equal([2203], events.Ids);
        Assert.Null(Assert.Single(metrics.Queues).Last);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sampler.SampleAsync(cancelled.Token));
        Assert.True(sampler.ExecuteTask?.IsCompleted);
    }

    /// <summary>A synchronous subscriber throwing on every counter must never block the worker or its failure path.</summary>
    [Fact]
    public void Given_BrokenListener_When_WorkIsMeasured_Then_ProcessingCanContinue()
    {
        var callbacks = 0;
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, target) =>
        {
            if (instrument.Meter.Name == Worker && instrument is Counter<long>)
            {
                target.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, _, _) =>
        {
            callbacks++;
            throw new InvalidOperationException();
        });
        listener.Start();
        using var metrics = new QueueMetrics(Worker, new Clock(), WorkQueue.Platform, WorkQueue.AccountDeletion);
        metrics.Poll(WorkQueue.AccountDeletion);
        metrics.Discover(AuditJournal.Platform, Limit);
        metrics.Record(AuditJournal.Platform, DeliveryOutcome.ReadFailure);
        Assert.Equal(4, callbacks);
    }

    /// <summary>Failures on alert and recovery writes must not stop background processing or freeze queue health.</summary>
    [Fact]
    public void Given_BrokenLogSink_When_AlertsChange_Then_QueueHealthStillUpdates()
    {
        var events = new Events { ThrowOnWrite = true };
        var health = new QueueHealth(WorkQueue.ApplicationGrants);
        health.Observe(null, events);
        health.Observe(null, events);
        health.Observe(null, events);
        Assert.False(health.Healthy);
        health.Observe(new QueueSample(1, false, Threshold, Now), events);
        Assert.True(health.Healthy);
        health.Observe(new QueueSample(0, false, 0, Now), events);
        Assert.Equal([2203, 2204, 2201, 2202], events.Ids);
        Assert.Equal(0, health.Last?.Pending);
    }

    private sealed class Clock : TimeProvider
    {
        /// <summary>Provide deterministic sample ages.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }

    private sealed class Events : ILogger<QueueSampler<PlatformDbContext>>
    {
        internal bool ThrowOnWrite
        {
            get; init;
        }
        internal List<int> Ids { get; } = [];
        internal TaskCompletionSource Alert { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Accept all severity levels.</summary>
        public bool IsEnabled(LogLevel logLevel) => true;

        /// <summary>No application scope is required.</summary>
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        /// <summary>Keep only fixed event codes and reject provider detail.</summary>
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Assert.Null(exception);
            Ids.Add(eventId.Id);
            Alert.TrySetResult();
            if (ThrowOnWrite)
            {
                throw new InvalidOperationException();
            }
        }
    }
}

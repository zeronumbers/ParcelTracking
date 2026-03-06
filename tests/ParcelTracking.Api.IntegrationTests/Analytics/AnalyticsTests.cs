using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.Analytics;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.Analytics;

[Collection("Integration")]
public class ExceptionReasonsTests : IAsyncLifetime
{
    const string Endpoint = "/api/v1/analytics/exception-reasons"; // ← confirm this

    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ExceptionReasonsTests(ParcelApiFactory factory)
    {
        this.factory = factory;
        client = factory.CreateClient();

        var config = factory.Services.GetRequiredService<IConfiguration>();
        client.DefaultRequestHeaders.Add("X-Api-Key", config["Authentication:ApiKey"]);
        client.DefaultRequestHeaders.CacheControl =
            new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };

        jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    public async Task InitializeAsync() => await factory.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // Seeds DeliveryAttempted events with controlled reasons directly into the DB.
    // The default seeder doesn't produce these, so we insert them explicitly.
    async Task<int> SeedParcelWithExceptionEventsAsync(
    IEnumerable<ExceptionReason> reasons)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();

        // Create minimal address stubs required by Parcel FK
        var address = new Address
        {
            Street1 = "123 Test St",
            City = "Testville",
            State = "CA",
            PostalCode = "90210",
            CountryCode = "US",
            ContactName = "Test User",
            Phone = "555-000-0000",
            Email = "test@test.com",
        };
        _ = db.Addresses.Add(address);
        _ = await db.SaveChangesAsync();

        var parcel = new Parcel
        {
            TrackingNumber = $"TEST{Guid.NewGuid():N}"[..12],
            ServiceType = ServiceType.Standard,
            Status = ParcelStatus.Exception,
            ShipperAddressId = address.Id,
            RecipientAddressId = address.Id,
            Weight = 1m,
            WeightUnit = WeightUnit.Lb,
            Length = 10m,
            Width = 10m,
            Height = 10m,
            DimensionUnit = DimensionUnit.In,
            DeclaredValue = 100m,
            Currency = "USD",
            TimeZoneId = "America/New_York",
        };
        _ = db.Parcels.Add(parcel);
        _ = await db.SaveChangesAsync();

        foreach (var reason in reasons)
        {
            _ = db.TrackingEvents.Add(new TrackingEvent
            {
                ParcelId = parcel.Id,
                EventType = EventType.DeliveryAttempted,
                Description = $"Delivery exception: {reason}",
                DelayReason = reason.ToString(),
                Timestamp = DateTimeOffset.UtcNow,
            });
        }
        _ = await db.SaveChangesAsync();

        return parcel.Id;
    }

    // --- Shape and status ---
    [Fact]
    public async Task WithSingleReason_ReturnsOneEntry()
    {
        _ = await SeedParcelWithExceptionEventsAsync([
            ExceptionReason.WeatherDelay,
        ExceptionReason.WeatherDelay,
    ]);

        var body = await client
            .GetFromJsonAsync<List<ExceptionReasonDto>>(Endpoint, jsonOptions);

        _ = body.Should().HaveCount(1);
        _ = body[0].Reason.Should().Be(nameof(ExceptionReason.WeatherDelay));
        _ = body[0].Count.Should().Be(2);
    }

    [Fact]
    public async Task WithMultipleReasons_ReturnsOneEntryPerReason()
    {
        _ = await SeedParcelWithExceptionEventsAsync([
            ExceptionReason.AddressNotFound,
        ExceptionReason.RecipientUnavailable,
        ExceptionReason.WeatherDelay,
    ]);

        var body = await client
            .GetFromJsonAsync<List<ExceptionReasonDto>>(Endpoint, jsonOptions);

        _ = body.Should().HaveCount(3);
        _ = body.Select(static e => e.Reason).Should()
            .BeEquivalentTo([
                nameof(ExceptionReason.AddressNotFound),
            nameof(ExceptionReason.RecipientUnavailable),
            nameof(ExceptionReason.WeatherDelay),
            ]);
    }

    [Fact]
    public async Task Percentages_SumToOneHundred()
    {
        _ = await SeedParcelWithExceptionEventsAsync([
            ExceptionReason.AddressNotFound,
        ExceptionReason.AddressNotFound,
        ExceptionReason.AddressNotFound,
        ExceptionReason.WeatherDelay,
    ]);

        var body = await client
            .GetFromJsonAsync<List<ExceptionReasonDto>>(Endpoint, jsonOptions);

        _ = body!.Sum(static e => e.Percentage).Should().BeApproximately(100.0, 0.2);
    }

    [Fact]
    public async Task Percentage_IsCalculatedCorrectly()
    {
        _ = await SeedParcelWithExceptionEventsAsync([
             ExceptionReason.AddressNotFound,
        ExceptionReason.AddressNotFound,
        ExceptionReason.AddressNotFound,
        ExceptionReason.WeatherDelay,
    ]);

        var body = await client
            .GetFromJsonAsync<List<ExceptionReasonDto>>(Endpoint, jsonOptions);

        var addressNotFound = body!
            .Single(static e => e.Reason == nameof(ExceptionReason.AddressNotFound));

        _ = addressNotFound.Count.Should().Be(3);
        _ = addressNotFound.Percentage.Should().BeApproximately(75.0, 0.1);
    }

    [Fact]
    public async Task NonDeliveryAttemptedEvents_AreNotCounted()
    {
        int parcelId = await SeedParcelWithExceptionEventsAsync([]);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        _ = db.TrackingEvents.Add(new TrackingEvent
        {
            ParcelId = parcelId,
            EventType = EventType.InTransit,
            Description = "Some transit event",
            DelayReason = ExceptionReason.WeatherDelay.ToString(),
            Timestamp = DateTimeOffset.UtcNow,
        });
        _ = await db.SaveChangesAsync();

        var body = await client
            .GetFromJsonAsync<List<ExceptionReasonDto>>(Endpoint, jsonOptions);

        _ = body.Should().BeEmpty();
    }
}

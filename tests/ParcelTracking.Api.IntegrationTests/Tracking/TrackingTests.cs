using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.TrackingEvents;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.Tracking;

[Collection("Integration")]
public class TrackingTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public TrackingTests(ParcelApiFactory factory)
    {
        this.factory = factory;
        client = factory.CreateClient();

        var config = factory.Services.GetRequiredService<IConfiguration>();
        client.DefaultRequestHeaders.Add("X-Api-Key", config["Authentication:ApiKey"]);

        jsonOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        jsonOptions.Converters.Add(new JsonStringEnumConverter());
    }

    public async Task InitializeAsync() => await factory.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    async Task<string> GetSeededTrackingNumberAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FirstAsync();
        return parcel.TrackingNumber;
    }

    async Task<string> GetSeededTrackingNumberWithStatusAsync(ParcelStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FirstOrDefaultAsync(p => p.Status == status)
            ?? throw new InvalidOperationException($"No parcel with status {status} found in seed data");
        return parcel.TrackingNumber;
    }

    async Task<string> GetSeededTrackingNumberWithInTransitEventAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        int parcelId = await db.TrackingEvents
            .Where(static e => e.EventType == EventType.InTransit)
            .Select(static e => e.ParcelId)
            .FirstOrDefaultAsync();
        var parcel = await db.Parcels.FindAsync(parcelId)
            ?? throw new InvalidOperationException("No parcel with InTransit event found in seed data");
        return parcel.TrackingNumber;
    }

    // ---- GET /api/tracking/{trackingNumber} ----

    [Fact]
    public async Task GetByTrackingNumber_WithExistingParcel_Returns200()
    {
        string trackingNumber = await GetSeededTrackingNumberAsync();

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetByTrackingNumber_WithExistingParcel_ReturnsCorrectTrackingNumber()
    {
        string trackingNumber = await GetSeededTrackingNumberAsync();

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");
        var body = await response.Content.ReadFromJsonAsync<TrackingResponse>(jsonOptions);

        _ = body!.TrackingNumber.Should().Be(trackingNumber);
    }

    [Fact]
    public async Task GetByTrackingNumber_WithExistingParcel_ReturnsExpectedFields()
    {
        string trackingNumber = await GetSeededTrackingNumberAsync();

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");
        var body = await response.Content.ReadFromJsonAsync<TrackingResponse>(jsonOptions);

        _ = body!.Status.Should().BeOneOf(Enum.GetValues<ParcelStatus>());
        _ = body.RecipientCity.Should().NotBeNullOrEmpty();
        _ = body.RecipientState.Should().NotBeNullOrEmpty();
        _ = body.RecipientCountry.Should().NotBeNullOrEmpty();
        _ = body.Weight.Should().BeGreaterThan(0);
        _ = body.DaysInTransit.Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public async Task GetByTrackingNumber_WithDeliveredParcel_ReturnsIsDeliveredTrue()
    {
        string trackingNumber = await GetSeededTrackingNumberWithStatusAsync(ParcelStatus.Delivered);

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");
        var body = await response.Content.ReadFromJsonAsync<TrackingResponse>(jsonOptions);

        _ = body!.IsDelivered.Should().BeTrue();
        _ = body.DeliveredAt.Should().NotBeNull();
    }

    [Fact]
    public async Task GetByTrackingNumber_WithNonDeliveredParcel_ReturnsIsDeliveredFalse()
    {
        string trackingNumber = await GetSeededTrackingNumberWithStatusAsync(ParcelStatus.InTransit);

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");
        var body = await response.Content.ReadFromJsonAsync<TrackingResponse>(jsonOptions);

        _ = body!.IsDelivered.Should().BeFalse();
        _ = body.DeliveredAt.Should().BeNull();
    }

    [Fact]
    public async Task GetByTrackingNumber_WithInTransitEvent_ReturnsShippedAt()
    {
        string trackingNumber = await GetSeededTrackingNumberWithInTransitEventAsync();

        var response = await client.GetAsync($"/api/v1/tracking/{trackingNumber}");
        var body = await response.Content.ReadFromJsonAsync<TrackingResponse>(jsonOptions);

        _ = body!.ShippedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task GetByTrackingNumber_WithNonExistentTrackingNumber_Returns404()
    {
        var response = await client.GetAsync("/api/v1/tracking/PKT-DOESNOTEXIST");

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetByTrackingNumber_IsPublic_NoApiKeyRequired()
    {
        string trackingNumber = await GetSeededTrackingNumberAsync();

        // No API key set on this client
        using var publicClient = factory.CreateClient();
        var response = await publicClient.GetAsync($"/api/v1/tracking/{trackingNumber}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}

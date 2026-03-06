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

namespace ParcelTracking.Api.IntegrationTests.TrackingEvents;

[Collection("Integration")]
public class TrackingEventsTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public TrackingEventsTests(ParcelApiFactory factory)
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

    // Returns a parcel at LabelCreated status — guaranteed by the domain to have
    // no events yet, so PickedUp is the only valid (and accepted) first transition.
    async Task<int> GetFreshParcelIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels
            .Where(p => p.Status == ParcelStatus.LabelCreated)
            .FirstOrDefaultAsync();

        if (parcel is not null)
            return parcel.Id;

        // No LabelCreated parcel exists in seed data — create one via the API
        // so this helper is self-sufficient regardless of seed contents.
        var createRequest = new
        {
            TrackingNumber = $"TEST-{Guid.NewGuid():N}",
            Sender = new { Name = "Test Sender", Address = "1 Main St", City = "Chicago", State = "IL", Country = "US", PostalCode = "60601" },
            Recipient = new { Name = "Test Recipient", Address = "2 Main St", City = "Denver", State = "CO", Country = "US", PostalCode = "80201" },
            EstimatedDelivery = DateTimeOffset.UtcNow.AddDays(3)
        };
        var response = await client.PostAsJsonAsync("/api/v1/parcels", createRequest);
        response.EnsureSuccessStatusCode();
        var created = await response.Content.ReadFromJsonAsync<JsonElement>(jsonOptions);
        return created.GetProperty("id").GetInt32();
    }

    async Task<(int parcelId, DateTimeOffset earliestTimestamp, DateTimeOffset latestTimestamp)> GetParcelWithEventsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        int parcelId = await db.TrackingEvents.GroupBy(e => e.ParcelId).Select(g => g.Key).FirstAsync();
        var earliest = await db.TrackingEvents.Where(e => e.ParcelId == parcelId).MinAsync(e => e.Timestamp);
        var latest = await db.TrackingEvents.Where(e => e.ParcelId == parcelId).MaxAsync(e => e.Timestamp);
        return (parcelId, earliest, latest);
    }

    // Fresh parcels are at LabelCreated; the only allowed first transition is PickedUp.
    static CreateTrackingEventRequest BuildValidRequest(DateTimeOffset? timestamp = null, EventType eventType = EventType.PickedUp) => new()
    {
        EventType = eventType,
        Timestamp = timestamp ?? DateTimeOffset.UtcNow,
        Description = "Package picked up",
        LocationCity = "Chicago",
        LocationState = "IL",
        LocationCountry = "US"
    };

    static string EncodeDate(DateTimeOffset dt) => Uri.EscapeDataString(dt.ToString("O"));

    // Walks a fresh parcel through LabelCreated → PickedUp → InTransit → OutForDelivery,
    // returning its id so the caller can post the next event (e.g. Delivered).
    async Task<int> AdvanceParcelToOutForDeliveryAsync()
    {
        int parcelId = await GetFreshParcelIdAsync();
        var now = DateTimeOffset.UtcNow;

        var r1 = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            BuildValidRequest(now, EventType.PickedUp));
        r1.EnsureSuccessStatusCode();

        var r2 = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            BuildValidRequest(now.AddMinutes(1), EventType.InTransit));
        r2.EnsureSuccessStatusCode();

        var r3 = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            BuildValidRequest(now.AddMinutes(2), EventType.OutForDelivery));
        r3.EnsureSuccessStatusCode();

        return parcelId;
    }

    [Fact]
    public async Task Create_WithValidRequest_Returns201WithEvent()
    {
        int parcelId = await GetFreshParcelIdAsync();
        var request = BuildValidRequest();
        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", request);
        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<TrackingEventDto>(jsonOptions);
        _ = body!.ParcelId.Should().Be(parcelId);
        _ = body.EventType.Should().Be(request.EventType);
        _ = body.LocationCity.Should().Be(request.LocationCity);
    }

    [Fact]
    public async Task Create_WithValidRequest_ReturnsLocationHeader()
    {
        int parcelId = await GetFreshParcelIdAsync();
        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", BuildValidRequest());
        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        _ = response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task Create_WithValidRequest_PersistsEventToDatabase()
    {
        int parcelId = await GetFreshParcelIdAsync();
        var request = BuildValidRequest();
        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", request);
        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<TrackingEventDto>(jsonOptions);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var saved = await db.TrackingEvents.FindAsync(body!.Id);
        _ = saved.Should().NotBeNull();
        _ = saved!.ParcelId.Should().Be(parcelId);
    }

    [Fact]
    public async Task Create_WithDeliveredEvent_UpdatesParcelStatusToDelivered()
    {
        // Must walk the full valid transition chain before Delivered is allowed:
        // LabelCreated → PickedUp → InTransit → OutForDelivery → Delivered
        int parcelId = await AdvanceParcelToOutForDeliveryAsync();

        var request = BuildValidRequest(DateTimeOffset.UtcNow.AddMinutes(3), EventType.Delivered);
        _ = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", request);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FindAsync(parcelId);
        _ = parcel!.Status.Should().Be(ParcelStatus.Delivered);
    }

    [Fact]
    public async Task Create_WithDisallowedStatusTransition_Returns400()
    {
        // A fresh parcel is at LabelCreated; jumping straight to InTransit is not allowed
        int parcelId = await GetFreshParcelIdAsync();
        var request = BuildValidRequest(eventType: EventType.InTransit);
        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", request);
        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_WithOutOfOrderTimestamp_Returns400()
    {
        // Create a fresh parcel and give it one PickedUp event, then try to post
        // another event with an earlier timestamp — this is the out-of-order case.
        int parcelId = await GetFreshParcelIdAsync();
        var firstEventTime = DateTimeOffset.UtcNow;
        var r = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events",
            BuildValidRequest(firstEventTime, EventType.PickedUp));
        r.EnsureSuccessStatusCode();

        // Timestamp is before the first event — should be rejected
        var request = BuildValidRequest(timestamp: firstEventTime.AddHours(-1), eventType: EventType.InTransit);
        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", request);
        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Create_WithNonExistentParcel_Returns404()
    {
        var response = await client.PostAsJsonAsync("/api/v1/parcels/99999/events", BuildValidRequest());
        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_WithoutApiKey_Returns401()
    {
        int parcelId = await GetFreshParcelIdAsync();
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/events", BuildValidRequest());
        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetEventHistory_WithExistingParcel_Returns200WithEvents()
    {
        var (parcelId, _, _) = await GetParcelWithEventsAsync();
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/events");
        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(jsonOptions);
        _ = events.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetEventHistory_ReturnsEventsInChronologicalOrder()
    {
        var (parcelId, _, _) = await GetParcelWithEventsAsync();
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/events");
        var events = (await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(jsonOptions))!;
        _ = events.Select(static e => e.Timestamp).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetEventHistory_WithFromFilter_ReturnsOnlyEventsAfterDate()
    {
        var (parcelId, _, latestTimestamp) = await GetParcelWithEventsAsync();
        var from = latestTimestamp.AddSeconds(-1);
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/events?from={EncodeDate(from)}");
        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(jsonOptions);
        _ = events.Should().NotBeEmpty();
        _ = events.Should().AllSatisfy(e => e.Timestamp.Should().BeOnOrAfter(from));
    }

    [Fact]
    public async Task GetEventHistory_WithToFilter_ReturnsOnlyEventsBeforeDate()
    {
        var (parcelId, earliestTimestamp, _) = await GetParcelWithEventsAsync();
        var to = earliestTimestamp.AddSeconds(1);
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/events?to={EncodeDate(to)}");
        var events = await response.Content.ReadFromJsonAsync<List<TrackingEventDto>>(jsonOptions);
        _ = events.Should().NotBeEmpty();
        _ = events.Should().AllSatisfy(e => e.Timestamp.Should().BeOnOrBefore(to));
    }

    [Fact]
    public async Task GetEventHistory_WithNonExistentParcel_Returns404()
    {
        var response = await client.GetAsync("/api/v1/parcels/99999/events");
        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetEventHistory_WithoutApiKey_Returns401()
    {
        var (parcelId, _, _) = await GetParcelWithEventsAsync();
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync($"/api/v1/parcels/{parcelId}/events");
        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

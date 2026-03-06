using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.DeliveryEstimate;

[Collection("Integration")]
public class DeliveryEstimateTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public DeliveryEstimateTests(ParcelApiFactory factory)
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

    async Task<int> GetSeededParcelIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels
            .Include(static p => p.ShipperAddress)
            .Include(static p => p.RecipientAddress)
            .FirstAsync();
        return parcel.Id;
    }

    // ---- GET /api/v1/parcels/{id}/delivery-estimate ----

    [Fact]
    public async Task GetEstimate_WithExistingParcel_Returns200()
    {
        int parcelId = await GetSeededParcelIdAsync();

        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/delivery-estimate");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetEstimate_WithExistingParcel_ReturnsEstimateFields()
    {
        int parcelId = await GetSeededParcelIdAsync();

        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/delivery-estimate");
        var body = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(jsonOptions);

        _ = body!.EarliestDelivery.Should().NotBe(default);
        _ = body.LatestDelivery.Should().NotBe(default);
        _ = body.EarliestDelivery.Should().BeOnOrBefore(body.LatestDelivery);
        _ = body.Confidence.Should().NotBeNullOrEmpty();
        _ = body.ServiceType.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetEstimate_WithExistingParcel_ReturnsIsInternational()
    {
        int parcelId = await GetSeededParcelIdAsync();

        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}/delivery-estimate");
        var body = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(jsonOptions);

        // Seeded addresses all have CountryCode = "US" so should not be international
        _ = body!.IsInternational.Should().BeFalse();
    }

    [Fact]
    public async Task GetEstimate_WithNonExistentParcel_Returns404()
    {
        var response = await client.GetAsync("/api/v1/parcels/99999/delivery-estimate");

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetEstimate_WithoutApiKey_Returns401()
    {
        int parcelId = await GetSeededParcelIdAsync();

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync($"/api/v1/parcels/{parcelId}/delivery-estimate");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- PUT /api/v1/parcels/{id}/delivery-estimate/recalculate ----

    [Fact]
    public async Task Recalculate_WithExistingParcel_Returns200()
    {
        int parcelId = await GetSeededParcelIdAsync();

        var response = await client.PutAsync($"/api/v1/parcels/{parcelId}/delivery-estimate/recalculate", null);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Recalculate_WithExistingParcel_ReturnsEstimateFields()
    {
        int parcelId = await GetSeededParcelIdAsync();

        var response = await client.PutAsync($"/api/v1/parcels/{parcelId}/delivery-estimate/recalculate", null);
        var body = await response.Content.ReadFromJsonAsync<EstimatedDeliveryDto>(jsonOptions);

        _ = body!.EarliestDelivery.Should().NotBe(default);
        _ = body.LatestDelivery.Should().NotBe(default);

        _ = body.EarliestDelivery.Should().BeOnOrBefore(body.LatestDelivery);
        _ = body.Confidence.Should().NotBeNullOrEmpty();
        _ = body.ServiceType.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Recalculate_UpdatesEstimatedDeliveryDateInDatabase()
    {
        int parcelId = await GetSeededParcelIdAsync();

        _ = await client.PutAsync($"/api/v1/parcels/{parcelId}/delivery-estimate/recalculate", null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FindAsync(parcelId);
        _ = parcel!.EstimatedDeliveryDate.Should().NotBeNull();
    }

    [Fact]
    public async Task Recalculate_WithNonExistentParcel_Returns404()
    {
        var response = await client.PutAsync("/api/v1/parcels/99999/delivery-estimate/recalculate", null);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Recalculate_WithoutApiKey_Returns401()
    {
        int parcelId = await GetSeededParcelIdAsync();

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PutAsync($"/api/v1/parcels/{parcelId}/delivery-estimate/recalculate", null);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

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

namespace ParcelTracking.Api.IntegrationTests.Parcels;

[Collection("Integration")]
public class ParcelGetByIdTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ParcelGetByIdTests(ParcelApiFactory factory)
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
        var parcel = await db.Parcels.FirstAsync();
        return parcel.Id;
    }

    [Fact]
    public async Task GetById_WithExistingParcel_Returns200WithParcel()
    {
        int parcelId = await GetSeededParcelIdAsync();
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}");
        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(jsonOptions);
        _ = parcel!.Id.Should().Be(parcelId);
        _ = parcel.TrackingNumber.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetById_WithExistingParcel_ReturnsAddresses()
    {
        int parcelId = await GetSeededParcelIdAsync();
        var response = await client.GetAsync($"/api/v1/parcels/{parcelId}");
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDetailResponse>(jsonOptions);
        _ = parcel!.ShipperAddress.Should().NotBeNull();
        _ = parcel.RecipientAddress.Should().NotBeNull();
    }

    [Fact]
    public async Task GetById_WithNonExistentId_Returns404()
    {
        var response = await client.GetAsync("/api/v1/parcels/99999");
        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_WithoutApiKey_Returns401()
    {
        int parcelId = await GetSeededParcelIdAsync();
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync($"/api/v1/parcels/{parcelId}");
        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

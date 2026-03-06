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
using ParcelTracking.Domain.Enums;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.Parcels;

[Collection("Integration")]
public class ParcelRegistrationTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ParcelRegistrationTests(ParcelApiFactory factory)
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

    async Task<(int shipperId, int recipientId)> GetSeededAddressIdsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var addresses = await db.Addresses.Take(2).ToListAsync();
        return (addresses[0].Id, addresses[1].Id);
    }

    static RegisterParcelRequest BuildValidRequest(int shipperId, int recipientId) => new()
    {
        ShipperAddressId = shipperId,
        RecipientAddressId = recipientId,
        ServiceType = ServiceType.Express,
        Description = "Test parcel",
        Weight = new WeightDto { Value = 1.5m, Unit = WeightUnit.Kg },
        Dimensions = new DimensionsDto { Length = 20, Width = 15, Height = 10, Unit = DimensionUnit.Cm },
        DeclaredValue = new DeclaredValueDto { Amount = 50.00m, Currency = "USD" },
        IsTimeSensitive = false,
        ContentItems =
        [
            new ContentItemDto
            {
                HsCode = "6109.10",
                Description = "T-shirt",
                Quantity = 1,
                UnitValue = 10.00m,
                Currency = "USD",
                Weight = 0.2m,
                WeightUnit = WeightUnit.Kg,
                CountryOfOrigin = "US"
            }
        ]
    };

    [Fact]
    public async Task Register_WithValidRequest_Returns201WithParcel()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.TrackingNumber.Should().StartWith("PKT").And.HaveLength(15);
        _ = parcel.Status.Should().Be(ParcelStatus.LabelCreated);
    }

    [Fact]
    public async Task Register_WithValidRequest_ReturnsLocationHeader()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        _ = response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task Register_WithValidRequest_PersistsParcelToDatabase()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var saved = await db.Parcels.FindAsync(parcel!.Id);
        _ = saved.Should().NotBeNull();
        _ = saved!.TrackingNumber.Should().Be(parcel.TrackingNumber);
    }

    [Fact]
    public async Task Register_WithMissingShipperAddress_Returns404()
    {
        var request = BuildValidRequest(shipperId: 99999, recipientId: 99998);

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Register_WithMissingRecipientAddress_Returns404()
    {
        var (shipperId, _) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId: 99999);

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Register_WithNoContentItems_Returns400()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);
        request.ContentItems = [];

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_WithInvalidHsCode_Returns400()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);
        request.ContentItems[0].HsCode = "INVALID";

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_WithInvalidCountryOfOrigin_Returns400()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);
        request.ContentItems[0].CountryOfOrigin = "USA"; // must be 2 chars

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_WithZeroQuantity_Returns400()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);
        request.ContentItems[0].Quantity = 0;

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Register_WithoutApiKey_Returns401()
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();
        var request = BuildValidRequest(shipperId, recipientId);

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PostAsJsonAsync("/api/v1/parcels", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

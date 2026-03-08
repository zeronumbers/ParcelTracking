using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Entities;
using ParcelTracking.Domain.Enums;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.Parcels;

[Collection("Integration")]
public class ParcelUpdateTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ParcelUpdateTests(ParcelApiFactory factory)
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

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    async Task<(int shipperId, int recipientId)> GetSeededAddressIdsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var addresses = await db.Addresses.Take(2).ToListAsync();
        return (addresses[0].Id, addresses[1].Id);
    }

    async Task<int> RegisterParcelAsync(ParcelStatus? forceStatus = null)
    {
        var (shipperId, recipientId) = await GetSeededAddressIdsAsync();

        var request = new RegisterParcelRequest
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

        var response = await client.PostAsJsonAsync("/api/v1/parcels", request);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        int id = parcel!.Id;

        if (forceStatus.HasValue && forceStatus.Value != ParcelStatus.LabelCreated)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
            var entity = await db.Parcels.FindAsync(id);
            entity!.Status = forceStatus.Value;
            _ = await db.SaveChangesAsync();
        }

        return id;
    }

    // Builds a JSON Patch request using Newtonsoft (required by ASP.NET Core JsonPatch)
    static HttpContent BuildPatchContent(Action<JsonPatchDocument<Parcel>> configure)
    {
        var patch = new JsonPatchDocument<Parcel>();
        configure(patch);
        string json = JsonConvert.SerializeObject(patch);
        return new StringContent(json, Encoding.UTF8, "application/json-patch+json");
    }

    static UpdateParcelRecipientAddressRequest BuildValidAddressRequest(int id = 0) => new()
    {
        Id = id,
        Street1 = "456 New Street",
        City = "New City",
        State = "NC",
        PostalCode = "67890",
        CountryCode = "US",
        IsResidential = true,
        ContactName = "Jane Doe",
        Phone = "+1-555-0200"
    };

    // -------------------------------------------------------------------------
    // PUT /{id}/address
    // -------------------------------------------------------------------------

    [Fact]
    public async Task UpdateAddress_WithValidRequest_Returns200()
    {
        int id = await RegisterParcelAsync();
        var request = BuildValidAddressRequest();

        var response = await client.PutAsJsonAsync($"/api/v1/parcels/{id}/address", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UpdateAddress_WithValidRequest_ReturnsUpdatedAddress()
    {
        int id = await RegisterParcelAsync();
        var request = BuildValidAddressRequest();

        var response = await client.PutAsJsonAsync($"/api/v1/parcels/{id}/address", request);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);

        _ = parcel!.RecipientAddress.City.Should().Be("New City");
        _ = parcel.RecipientAddress.Street1.Should().Be("456 New Street");
        _ = parcel.RecipientAddress.PostalCode.Should().Be("67890");
    }

    [Fact]
    public async Task UpdateAddress_WithNonExistentParcel_Returns404()
    {
        var request = BuildValidAddressRequest();

        var response = await client.PutAsJsonAsync("/api/v1/parcels/99999/address", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UpdateAddress_WhenParcelIsDelivered_Returns422()
    {
        int id = await RegisterParcelAsync(forceStatus: ParcelStatus.Delivered);
        var request = BuildValidAddressRequest();

        var response = await client.PutAsJsonAsync($"/api/v1/parcels/{id}/address", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateAddress_WhenParcelIsReturned_Returns422()
    {
        int id = await RegisterParcelAsync(forceStatus: ParcelStatus.Returned);
        var request = BuildValidAddressRequest();

        var response = await client.PutAsJsonAsync($"/api/v1/parcels/{id}/address", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task UpdateAddress_WithoutApiKey_Returns401()
    {
        int id = await RegisterParcelAsync();
        var request = BuildValidAddressRequest();

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PutAsJsonAsync($"/api/v1/parcels/{id}/address", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // -------------------------------------------------------------------------
    // PATCH /{id}  — status transitions
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Patch_StatusTransition_LabelCreatedToPickedUp_Returns200()
    {
        int id = await RegisterParcelAsync(); // starts as LabelCreated
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.PickedUp));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.Status.Should().Be(ParcelStatus.PickedUp);
    }

    [Fact]
    public async Task Patch_StatusTransition_PickedUpToInTransit_Returns200()
    {
        int id = await RegisterParcelAsync(forceStatus: ParcelStatus.PickedUp);
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.InTransit));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.Status.Should().Be(ParcelStatus.InTransit);
    }

    [Fact]
    public async Task Patch_StatusTransition_CreatesTrackingEvent()
    {
        int id = await RegisterParcelAsync();
        var content = BuildPatchContent(p =>
            p.Replace(x => x.Status, ParcelStatus.PickedUp));

        _ = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var events = await db.TrackingEvents
            .Where(e => e.ParcelId == id && e.EventType == EventType.PickedUp)
            .ToListAsync();

        _ = events.Should().HaveCount(1);
    }

    [Fact]
    public async Task Patch_InvalidStatusTransition_Returns422()
    {
        int id = await RegisterParcelAsync(); // LabelCreated
        // Cannot jump straight from LabelCreated to Delivered
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.Delivered));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Patch_WhenParcelIsInTerminalState_Returns422()
    {
        int id = await RegisterParcelAsync(forceStatus: ParcelStatus.Delivered);
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.InTransit));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Patch_WithNonExistentParcel_Returns404()
    {
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.PickedUp));

        var response = await client.PatchAsync("/api/v1/parcels/99999", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Patch_CannotOverwriteTrackingNumber()
    {
        int id = await RegisterParcelAsync();
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.TrackingNumber, "HACKED000000000"));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        // Should succeed (patch applied) but tracking number must be unchanged
        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.TrackingNumber.Should().NotBe("HACKED000000000");
        _ = parcel.TrackingNumber.Should().StartWith("PKT");
    }

    [Fact]
    public async Task Patch_CannotOverwriteId()
    {
        int id = await RegisterParcelAsync();
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Id, 99999));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.Id.Should().Be(id);
    }

    [Fact]
    public async Task Patch_Description_Returns200WithUpdatedValue()
    {
        int id = await RegisterParcelAsync();
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Description, "Updated description"));

        var response = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var parcel = await response.Content.ReadFromJsonAsync<ParcelDto>(jsonOptions);
        _ = parcel!.Description.Should().Be("Updated description");
    }

    [Fact]
    public async Task Patch_WithoutApiKey_Returns401()
    {
        int id = await RegisterParcelAsync();
        var content = BuildPatchContent(static p =>
            p.Replace(static x => x.Status, ParcelStatus.PickedUp));

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PatchAsync($"/api/v1/parcels/{id}", content);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Patch_StatusNotChanged_DoesNotCreateTrackingEvent()
    {
        int id = await RegisterParcelAsync(); // LabelCreated
        int initialEventCount = 0;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
            initialEventCount = await db.TrackingEvents.CountAsync(e => e.ParcelId == id);
        }

        // Patch something other than status
        var content = BuildPatchContent(p =>
            p.Replace(x => x.Description, "No status change"));

        _ = await client.PatchAsync($"/api/v1/parcels/{id}", content);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
            int finalEventCount = await db.TrackingEvents.CountAsync(e => e.ParcelId == id);
            _ = finalEventCount.Should().Be(initialEventCount);
        }
    }
}

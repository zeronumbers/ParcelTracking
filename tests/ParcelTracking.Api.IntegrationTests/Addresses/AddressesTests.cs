using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.Addresses;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Infrastructure.Data;

namespace ParcelTracking.Api.IntegrationTests.Addresses;

[Collection("Integration")]
public class AddressesTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public AddressesTests(ParcelApiFactory factory)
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

    async Task<int> GetSeededAddressIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var address = await db.Addresses.FirstAsync();
        return address.Id;
    }

    async Task<int> CreateUnreferencedAddressAsync()
    {
        var request = BuildValidCreateRequest();
        var response = await client.PostAsJsonAsync("/api/v1/addresses", request);
        var address = await response.Content.ReadFromJsonAsync<AddressDto>(jsonOptions);
        return address!.Id;
    }

    static CreateAddressRequest BuildValidCreateRequest() => new()
    {
        Street1 = "123 Test Street",
        Street2 = null,
        City = "Testville",
        State = "CA",
        PostalCode = "90210",
        CountryCode = "US",
        IsResidential = true,
        ContactName = "John Doe",
        CompanyName = null,
        Phone = "555-123-4567",
        Email = "john@example.com"
    };

    // ---- GET /api/v1/addresses ----

    [Fact]
    public async Task GetAll_Returns200WithPagedAddresses()
    {
        var response = await client.GetAsync("/api/v1/addresses");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<AddressDto>>(jsonOptions);
        _ = result!.Items.Should().NotBeEmpty();
        _ = result.TotalCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetAll_WithPageSize_ReturnsCorrectNumberOfItems()
    {
        var response = await client.GetAsync("/api/v1/addresses?pageSize=5");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<PagedResult<AddressDto>>(jsonOptions);
        _ = result!.Items.Count.Should().BeLessThanOrEqualTo(5);
    }

    [Fact]
    public async Task GetAll_SecondPage_ReturnsDifferentItems()
    {
        var firstResponse = await client.GetAsync("/api/v1/addresses?page=1&pageSize=5");
        var firstPage = await firstResponse.Content.ReadFromJsonAsync<PagedResult<AddressDto>>(jsonOptions);

        var secondResponse = await client.GetAsync("/api/v1/addresses?page=2&pageSize=5");
        var secondPage = await secondResponse.Content.ReadFromJsonAsync<PagedResult<AddressDto>>(jsonOptions);

        _ = secondPage!.Items.Select(static a => a.Id)
            .Should().NotIntersectWith(firstPage!.Items.Select(static a => a.Id));
    }

    [Fact]
    public async Task GetAll_WithoutApiKey_Returns401()
    {
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync("/api/v1/addresses");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- GET /api/v1/addresses/{id} ----

    [Fact]
    public async Task GetById_WithExistingAddress_Returns200WithAddress()
    {
        int addressId = await GetSeededAddressIdAsync();

        var response = await client.GetAsync($"/api/v1/addresses/{addressId}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var address = await response.Content.ReadFromJsonAsync<AddressDto>(jsonOptions);
        _ = address!.Id.Should().Be(addressId);
        _ = address.Street1.Should().NotBeNullOrEmpty();
        _ = address.City.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetById_WithNonExistentId_Returns404()
    {
        var response = await client.GetAsync("/api/v1/addresses/99999");

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_WithoutApiKey_Returns401()
    {
        int addressId = await GetSeededAddressIdAsync();

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync($"/api/v1/addresses/{addressId}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- POST /api/v1/addresses ----

    [Fact]
    public async Task Create_WithValidRequest_Returns201WithAddress()
    {
        var request = BuildValidCreateRequest();

        var response = await client.PostAsJsonAsync("/api/v1/addresses", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        var address = await response.Content.ReadFromJsonAsync<AddressDto>(jsonOptions);
        _ = address!.Id.Should().BeGreaterThan(0);
        _ = address.Street1.Should().Be(request.Street1);
        _ = address.City.Should().Be(request.City);
        _ = address.ContactName.Should().Be(request.ContactName);
    }

    [Fact]
    public async Task Create_WithValidRequest_ReturnsLocationHeader()
    {
        var request = BuildValidCreateRequest();

        var response = await client.PostAsJsonAsync("/api/v1/addresses", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Created);
        _ = response.Headers.Location.Should().NotBeNull();
    }

    [Fact]
    public async Task Create_WithValidRequest_PersistsToDatabase()
    {
        var request = BuildValidCreateRequest();

        var response = await client.PostAsJsonAsync("/api/v1/addresses", request);
        var address = await response.Content.ReadFromJsonAsync<AddressDto>(jsonOptions);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var saved = await db.Addresses.FindAsync(address!.Id);
        _ = saved.Should().NotBeNull();
        _ = saved!.Street1.Should().Be(request.Street1);
    }

    [Fact]
    public async Task Create_WithoutApiKey_Returns401()
    {
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PostAsJsonAsync("/api/v1/addresses", BuildValidCreateRequest());

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- PUT /api/v1/addresses/{id} ----

    [Fact]
    public async Task Update_WithExistingAddress_Returns200WithUpdatedAddress()
    {
        int addressId = await GetSeededAddressIdAsync();
        var request = new UpdateAddressRequest
        {
            Street1 = "999 Updated Ave",
            Street2 = null,
            City = "UpdatedCity",
            State = "TX",
            PostalCode = "75001",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Jane Updated",
            CompanyName = "Acme Corp",
            Phone = "555-999-0000",
            Email = "jane@acme.com"
        };

        var response = await client.PutAsJsonAsync($"/api/v1/addresses/{addressId}", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var address = await response.Content.ReadFromJsonAsync<AddressDto>(jsonOptions);
        _ = address!.Street1.Should().Be(request.Street1);
        _ = address.City.Should().Be(request.City);
        _ = address.ContactName.Should().Be(request.ContactName);
    }

    [Fact]
    public async Task Update_WithExistingAddress_PersistsChangesToDatabase()
    {
        int addressId = await GetSeededAddressIdAsync();
        var request = new UpdateAddressRequest
        {
            Street1 = "999 Persisted Ave",
            City = "PersistedCity",
            State = "TX",
            PostalCode = "75001",
            CountryCode = "US",
            IsResidential = false,
            ContactName = "Persisted Name",
            Phone = "555-000-0001",
            Email = "persisted@test.com"
        };

        _ = await client.PutAsJsonAsync($"/api/v1/addresses/{addressId}", request);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var saved = await db.Addresses.FindAsync(addressId);
        _ = saved!.Street1.Should().Be(request.Street1);
        _ = saved.City.Should().Be(request.City);
    }

    [Fact]
    public async Task Update_WithNonExistentId_Returns404()
    {
        var request = new UpdateAddressRequest
        {
            Street1 = "999 Ghost Street",
            City = "Nowhere",
            State = "CA",
            PostalCode = "00000",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Ghost",
            Phone = "000-000-0000",
            Email = "ghost@nowhere.com"
        };

        var response = await client.PutAsJsonAsync("/api/v1/addresses/99999", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Update_WithoutApiKey_Returns401()
    {
        int addressId = await GetSeededAddressIdAsync();
        var request = new UpdateAddressRequest
        {
            Street1 = "1 Street",
            City = "City",
            State = "CA",
            PostalCode = "90000",
            CountryCode = "US",
            IsResidential = true,
            ContactName = "Name",
            Phone = "555-000-0000",
            Email = "a@b.com"
        };

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PutAsJsonAsync($"/api/v1/addresses/{addressId}", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- DELETE /api/v1/addresses/{id} ----

    [Fact]
    public async Task Delete_WithUnreferencedAddress_Returns204()
    {
        int addressId = await CreateUnreferencedAddressAsync();

        var response = await client.DeleteAsync($"/api/v1/addresses/{addressId}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Delete_WithUnreferencedAddress_RemovesFromDatabase()
    {
        int addressId = await CreateUnreferencedAddressAsync();

        _ = await client.DeleteAsync($"/api/v1/addresses/{addressId}");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var address = await db.Addresses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.Id == addressId);
        _ = address.Should().NotBeNull();
        _ = address.IsDeleted.Should().BeTrue();
        _ = address.DeletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Delete_WithAddressReferencedByParcel_Returns409()
    {
        // All seeded addresses are referenced by parcels
        int addressId = await GetSeededAddressIdAsync();

        var response = await client.DeleteAsync($"/api/v1/addresses/{addressId}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Delete_WithNonExistentId_Returns404()
    {
        var response = await client.DeleteAsync("/api/v1/addresses/99999");

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_WithoutApiKey_Returns401()
    {
        int addressId = await GetSeededAddressIdAsync();

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.DeleteAsync($"/api/v1/addresses/{addressId}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

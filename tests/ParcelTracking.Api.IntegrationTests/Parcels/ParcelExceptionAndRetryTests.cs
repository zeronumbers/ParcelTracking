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
public class ParcelExceptionAndRetryTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ParcelExceptionAndRetryTests(ParcelApiFactory factory)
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

    async Task<int> GetParcelIdWithStatusAsync(ParcelStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FirstOrDefaultAsync(p => p.Status == status);
        return parcel?.Id ?? throw new InvalidOperationException($"No parcel with status {status} found in seed data");
    }

    async Task SetParcelStatusAsync(int parcelId, ParcelStatus status, int deliveryAttempts = 0)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FindAsync(parcelId);
        parcel!.Status = status;
        parcel.DeliveryAttempts = deliveryAttempts;
        _ = await db.SaveChangesAsync();
    }

    // ---- ReportException ----

    [Fact]
    public async Task ReportException_WhenParcelInTransit_Returns200AndSetsExceptionStatus()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.InTransit);
        var request = new ReportExceptionRequest { Reason = ExceptionReason.AddressNotFound };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ParcelResponse>(jsonOptions);
        _ = body!.Status.Should().Be(ParcelStatus.Exception);
    }

    [Fact]
    public async Task ReportException_WhenParcelOutForDelivery_Returns200AndSetsExceptionStatus()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.OutForDelivery);
        var request = new ReportExceptionRequest { Reason = ExceptionReason.AddressNotFound };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ParcelResponse>(jsonOptions);
        _ = body!.Status.Should().Be(ParcelStatus.Exception);
    }

    [Fact]
    public async Task ReportException_WhenParcelInWrongStatus_Returns400()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.LabelCreated);
        var request = new ReportExceptionRequest { Reason = ExceptionReason.AddressNotFound };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/exception", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ReportException_WithNonExistentParcel_Returns404()
    {
        var request = new ReportExceptionRequest { Reason = ExceptionReason.AddressNotFound };

        var response = await client.PostAsJsonAsync("/api/v1/parcels/99999/exception", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---- RetryDelivery ----

    [Fact]
    public async Task RetryDelivery_WhenParcelInException_Returns200AndSetsInTransit()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.Exception);
        await SetParcelStatusAsync(parcelId, ParcelStatus.Exception, deliveryAttempts: 1);
        var request = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<ParcelResponse>(jsonOptions);
        _ = body!.Status.Should().Be(ParcelStatus.InTransit);
    }

    [Fact]
    public async Task RetryDelivery_WhenMaxAttemptsReached_Returns400AndSetsReturned()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.Exception);
        await SetParcelStatusAsync(parcelId, ParcelStatus.Exception, deliveryAttempts: 3);
        var request = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Verify DB was updated to Returned
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        var parcel = await db.Parcels.FindAsync(parcelId);
        _ = parcel!.Status.Should().Be(ParcelStatus.Returned);
    }

    [Fact]
    public async Task RetryDelivery_WhenParcelNotInException_Returns400()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.InTransit);
        var request = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        var response = await client.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RetryDelivery_WithNonExistentParcel_Returns404()
    {
        var request = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        var response = await client.PostAsJsonAsync("/api/v1/parcels/99999/retry", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RetryDelivery_WithoutApiKey_Returns401()
    {
        int parcelId = await GetParcelIdWithStatusAsync(ParcelStatus.Exception);
        var request = new RetryDeliveryRequest
        {
            NewEstimatedDeliveryDate = DateTimeOffset.UtcNow.AddDays(2)
        };

        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.PostAsJsonAsync($"/api/v1/parcels/{parcelId}/retry", request);

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

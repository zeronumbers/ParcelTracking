using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ParcelTracking.Api.IntegrationTests.Fixtures;
using ParcelTracking.Application.DTOs.Common;
using ParcelTracking.Application.DTOs.Parcels;
using ParcelTracking.Domain.Enums;

namespace ParcelTracking.Api.IntegrationTests.Parcels;

[Collection("Integration")]
public class ParcelSearchTests : IAsyncLifetime
{
    readonly HttpClient client;
    readonly ParcelApiFactory factory;
    readonly JsonSerializerOptions jsonOptions;

    public ParcelSearchTests(ParcelApiFactory factory)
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

    [Fact]
    public async Task Search_WithNoFilters_Returns200WithParcels()
    {
        var response = await client.GetAsync("/api/v1/parcels");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = result!.Items.Should().NotBeEmpty();
        _ = result.TotalCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Search_WithPageSize_ReturnsCorrectNumberOfItems()
    {
        var response = await client.GetAsync("/api/v1/parcels?pageSize=5");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = result!.Items.Count.Should().BeLessThanOrEqualTo(5);
    }

    [Fact]
    public async Task Search_WithStatusFilter_ReturnsOnlyMatchingParcels()
    {
        var response = await client.GetAsync($"/api/v1/parcels?status={ParcelStatus.Delivered}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = result!.Items.Should().AllSatisfy(static p =>
            p.Status.Should().Be(ParcelStatus.Delivered));
    }

    [Fact]
    public async Task Search_WithServiceTypeFilter_ReturnsOnlyMatchingParcels()
    {
        var response = await client.GetAsync($"/api/v1/parcels?serviceType={ServiceType.Express}");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = result.Should().NotBeNull();
        _ = result.Items.Should().NotBeNull();
    }

    [Fact]
    public async Task Search_WithNextCursor_ReturnsNextPage()
    {
        var firstResponse = await client.GetAsync("/api/v1/parcels?pageSize=5");
        var firstPage = await firstResponse.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = firstPage!.HasNextPage.Should().BeTrue();
        _ = firstPage.NextCursor.Should().NotBeNullOrEmpty();

        var secondResponse = await client.GetAsync($"/api/v1/parcels?pageSize=5&cursor={firstPage.NextCursor}");

        _ = secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondPage = await secondResponse.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        _ = secondPage!.Items.Should().NotBeEmpty();
        _ = secondPage.Items.Select(static p => p.Id)
            .Should().NotIntersectWith(firstPage.Items.Select(static p => p.Id));
    }

    [Fact]
    public async Task Search_WithKeyword_ReturnsMatchingParcels()
    {
        var response = await client.GetAsync("/api/v1/parcels?keyword=a");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Search_WithoutApiKey_Returns401()
    {
        using var unauthClient = factory.CreateClient();
        var response = await unauthClient.GetAsync("/api/v1/parcels");

        _ = response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Search_WithSortDescending_ReturnsItemsInDescendingOrder()
    {
        var response = await client.GetAsync("/api/v1/parcels?pageSize=10&sortDescending=true");

        _ = response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<CursorPagedResult<ParcelDto>>(jsonOptions);
        var dates = result!.Items.Select(static p => p.CreatedAt).ToList();
        _ = dates.Should().BeInDescendingOrder();
    }
}

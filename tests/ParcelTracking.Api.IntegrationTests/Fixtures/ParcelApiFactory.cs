using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using ParcelTracking.Infrastructure.Data;
using Respawn;
using Testcontainers.PostgreSql;

namespace ParcelTracking.Api.IntegrationTests.Fixtures;

public class ParcelApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    readonly PostgreSqlContainer db = new PostgreSqlBuilder()
        .WithImage("postgres:17")
        .Build();

    Respawner respawner = null!;
    NpgsqlConnection connection = null!;

    public async Task InitializeAsync()
    {
        await this.db.StartAsync();
        Console.WriteLine($"### Container started: {this.db.GetConnectionString()}");

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        _ = await db.Database.EnsureCreatedAsync();
        await DataSeeder.SeedAsync(db);

        // Set up Respawn after schema and seed data exist
        connection = new NpgsqlConnection(this.db.GetConnectionString());
        await connection.OpenAsync();
        respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"]
        });
    }

    public async Task ResetDatabaseAsync()
    {
        await respawner.ResetAsync(connection);

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ParcelTrackingDbContext>();
        await DataSeeder.SeedAsync(db);
    }

    public override async ValueTask DisposeAsync()
    {
        await connection.DisposeAsync();
        await db.DisposeAsync();
        await base.DisposeAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {

        _ = builder.UseEnvironment("Testing");

        _ = builder.ConfigureLogging(logging =>
        {
            _ = logging.ClearProviders();
            _ = logging.SetMinimumLevel(LogLevel.None);
        });

        _ = builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<ParcelTrackingDbContext>));
            if (descriptor != null) services.Remove(descriptor);

            _ = services.AddDbContext<ParcelTrackingDbContext>(options =>
                                                             options.UseNpgsql(db.GetConnectionString()) //)
                                                             .EnableSensitiveDataLogging(false)
                                                             .LogTo(_ => { })); // suppress all EF logging
            ;
        });
        _ = builder.ConfigureAppConfiguration(config =>
        {
            _ = config.AddJsonFile("appsettings.Development.json", optional: false);
        });
    }
}

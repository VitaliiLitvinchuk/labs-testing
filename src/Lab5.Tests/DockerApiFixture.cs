using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;
using Lab5.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace Lab5.Tests;

/// <summary>
/// Shared fixture that starts PostgreSQL and API Docker containers once
/// and reuses them across all integration test classes in the collection.
///
/// Optimization vs. per-class IAsyncLifetime:
///   - Docker image is built only once per test run (not per class)
///   - Containers start once and are shared, saving 15-30 seconds per class
///   - Tests clean up their own data (TRUNCATE) instead of recreating containers
///   - Stable image tag enables Docker layer caching between runs
/// </summary>
public class DockerApiFixture : IAsyncLifetime
{
    private INetwork _network = null!;
    private PostgreSqlContainer _dbContainer = null!;
    private IContainer _apiContainer = null!;
    private IFutureDockerImage _apiImage = null!;

    /// <summary>
    /// Pre-configured HttpClient pointing at the running API container.
    /// </summary>
    public HttpClient HttpClient { get; private set; } = null!;

    /// <summary>
    /// Connection string for direct database access (host-side port).
    /// Use this for tests that need to verify DB state directly.
    /// </summary>
    public string DbConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        // 1. Create a shared Docker network
        _network = new NetworkBuilder()
            .WithName($"lab5-test-network-{Guid.NewGuid():N}")
            .Build();
        await _network.CreateAsync();

        // 2. Start PostgreSQL container on the network
        _dbContainer = new PostgreSqlBuilder()
            .WithImage("postgres:16-alpine")
            .WithDatabase("lab5db")
            .WithUsername("postgres")
            .WithPassword("postgres")
            .WithNetwork(_network)
            .WithNetworkAliases("db")
            .Build();
        await _dbContainer.StartAsync();

        DbConnectionString = _dbContainer.GetConnectionString();

        // Internal connection string the API uses via Docker network alias
        var apiDbConnectionString = "Host=db;Port=5432;Database=lab5db;Username=postgres;Password=postgres";

        // 3. Build the API Docker image (stable tag enables Docker layer caching)
        _apiImage = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(CommonDirectoryPath.GetSolutionDirectory(), ".")
            .WithDockerfile("Lab5.Api/Dockerfile")
            .WithName("lab5-api-test:latest")
            .WithCleanUp(true)
            .Build();
        await _apiImage.CreateAsync();

        // 4. Start the API container
        _apiContainer = new ContainerBuilder()
            .WithImage(_apiImage.FullName)
            .WithNetwork(_network)
            .WithPortBinding(8080, true)
            .DependsOn(_dbContainer)
            .WithEnvironment("ConnectionStrings__DefaultConnection", apiDbConnectionString)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
            .WithWaitStrategy(Wait.ForUnixContainer()
                .UntilHttpRequestIsSucceeded(r => r.ForPort(8080).ForPath("/api/students")))
            .Build();
        await _apiContainer.StartAsync();

        // 5. Create HttpClient pointing to the API container
        var host = _apiContainer.Hostname;
        var port = _apiContainer.GetMappedPublicPort(8080);
        HttpClient = new HttpClient
        {
            BaseAddress = new Uri($"http://{host}:{port}")
        };
    }

    /// <summary>
    /// Create a DbContext connected to the shared PostgreSQL container.
    /// Useful for direct DB verification and seeding in tests.
    /// </summary>
    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(DbConnectionString)
            .Options;

        return new AppDbContext(options);
    }

    /// <summary>
    /// Truncates all tables to ensure test isolation without restarting containers.
    /// Uses TRUNCATE CASCADE for efficiency (much faster than DROP/CREATE).
    /// </summary>
    public async Task CleanDatabaseAsync()
    {
        using var context = CreateDbContext();
        await context.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE "Enrollments", "Courses", "Students" RESTART IDENTITY CASCADE;
            """);
    }

    public async ValueTask DisposeAsync()
    {
        HttpClient?.Dispose();

        if (_apiContainer != null)
            await _apiContainer.DisposeAsync();

        if (_dbContainer != null)
            await _dbContainer.DisposeAsync();

        if (_network != null)
            await _network.DeleteAsync();
    }
}

/// <summary>
/// Collection definition that ensures DockerApiFixture is shared across all test classes
/// decorated with [Collection("DockerApi")].
/// </summary>
[CollectionDefinition("DockerApi")]
public class DockerApiCollection : ICollectionFixture<DockerApiFixture>
{
}

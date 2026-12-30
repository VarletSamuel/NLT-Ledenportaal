using System.Runtime.CompilerServices;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Ledenportaal.Tests.Setup;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Database))]

namespace Ledenportaal.Tests.Setup;

/// <summary>
/// One PostgreSQL container for the whole test run. The real deploy script fills it with the real SQL files and the
/// fictional club. Every test class works in its own copy, so the classes can run at the same time.
/// </summary>
public sealed class Database : IAsyncLifetime
{
    private const string Filled = "filled", Owner = "owner", ApiPassword = "api-password";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithUsername(Owner).WithPassword(Owner).WithDatabase(Filled)
        .WithTmpfsMount("/var/lib/postgresql")
        .WithResourceMapping(DirectoryPath.Of(Path.Combine(RepositoryFolder(), "data")), DirectoryPath.Of("/data"))
        .Build();
    private readonly SemaphoreSlim oneAtATime = new(1);
    private int copies;

    public async ValueTask InitializeAsync()
    {
        await container.StartAsync();
        var deployed = await DeployAsync(Filled, testData: true);
        Assert.True(deployed.ExitCode == 0, deployed.Stderr);
    }

    public ValueTask DisposeAsync() => container.DisposeAsync();

    public Task<ExecResult> DeployAsync(string database, bool testData, string folder = "/data") => RunAsync(
        $"PGHOST=/var/run/postgresql PGUSER={Owner} PGDATABASE={database} API_DB_PASSWORD={ApiPassword} LOAD_TESTDATA={(testData ? "true" : "false")} sh {folder}/deploy.sh");

    public Task<ExecResult> RunAsync(string command) => container.ExecAsync(["sh", "-c", command]);

    /// <summary>Runs SQL as the owner and gives the result as text.</summary>
    public async Task<string> SqlAsync(string database, string sql)
    {
        var result = await container.ExecAsync(["psql", "-U", Owner, "-d", database, "-v", "ON_ERROR_STOP=1", "-tAqc", sql]);
        Assert.True(result.ExitCode == 0, result.Stderr);
        return result.Stdout.Trim();
    }

    /// <summary>A new database: a copy of the fictional club, or completely empty.</summary>
    public async Task<string> CreateAsync(bool empty = false)
    {
        var name = $"copy_{Interlocked.Increment(ref copies)}";
        await oneAtATime.WaitAsync();
        try
        {
            await SqlAsync("postgres", $"CREATE DATABASE {name} TEMPLATE {(empty ? "template0" : Filled)}");
        }
        finally
        {
            oneAtATime.Release();
        }
        return name;
    }

    /// <summary>The limited account, like the real API: so the tests also show that its rights are enough.</summary>
    public string ApiConnection(string database) =>
        $"Host={container.Hostname};Port={container.GetMappedPublicPort(5432)};Database={database};Username=ledenportaal_api;Password={ApiPassword}";

    private static string RepositoryFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "../../.."));
}

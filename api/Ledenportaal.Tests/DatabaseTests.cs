using Ledenportaal.Api.Data;
using Ledenportaal.Tests.Setup;
using Microsoft.EntityFrameworkCore;

namespace Ledenportaal.Tests;

/// <summary>The SQL files, the script that deploys them, and the classes that follow them.</summary>
public sealed class DatabaseTests(Portal portal, Database database) : IClassFixture<Portal>
{
    [Fact]
    public async Task The_classes_match_the_tables()
    {
        var inDatabase = (await portal.SqlAsync("""
            SELECT table_name || '.' || column_name || CASE is_nullable WHEN 'YES' THEN '?' ELSE '' END
            FROM information_schema.columns WHERE table_schema = 'public' AND table_name <> 'deployed_files'
            """)).Split('\n').Order();
        var inClasses = await portal.WithDatabaseAsync(db => Task.FromResult(db.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties().Select(p => $"{e.GetTableName()}.{p.GetColumnName()}{(p.IsNullable ? "?" : "")}")).Order().ToList()));
        Assert.Equal(inDatabase, inClasses);
    }

    [Fact]
    public async Task Deploying_again_changes_nothing()
    {
        var before = await portal.SqlAsync("SELECT count(*), max(deployed_at) FROM deployed_files");
        var again = await database.DeployAsync(portal.DatabaseName, testData: true);
        Assert.Equal((0, before), (again.ExitCode, await portal.SqlAsync("SELECT count(*), max(deployed_at) FROM deployed_files")));
    }

    [Fact]
    public async Task A_schema_file_that_has_run_cant_be_changed()
    {
        await database.RunAsync("cp -r /data /tmp/changed && echo '-- changed' >> /tmp/changed/schema/003_members_guardians.sql");
        var result = await database.DeployAsync(portal.DatabaseName, testData: false, "/tmp/changed");
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("003_members_guardians.sql was changed", result.Stderr);
    }

    [Theory]
    [InlineData("PaceSPerKm", "pace_s_per_km")]
    [InlineData("T1S", "t1_s")]
    [InlineData("FtpProtocolCode", "ftp_protocol_code")]
    public void Names_are_translated_to_the_style_of_the_tables(string name, string expected) => Assert.Equal(expected, AppDb.SnakeCase(name));
}

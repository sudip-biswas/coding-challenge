using FanEvents.Api.DAL;
using Microsoft.Extensions.Configuration;

namespace FanEvents.Api.Tests;

/// <summary>The .env loader and the connection-string resolution it feeds.</summary>
public class EnvFileTests : IDisposable
{
    // Unique-ish names so a failed run cannot poison a later one.
    private const string Prefix = "FANEVENTS_TEST_ENVFILE_";
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Prefix + Guid.NewGuid().ToString("N"));
    private readonly List<string> _touchedKeys = new();

    private string WriteEnv(string contents)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, ".env");
        File.WriteAllText(path, contents);
        return path;
    }

    private string Track(string key)
    {
        _touchedKeys.Add(key);
        return key;
    }

    public void Dispose()
    {
        foreach (var key in _touchedKeys)
        {
            Environment.SetEnvironmentVariable(key, null);
        }

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Loads_simple_key_value_pairs()
    {
        var key = Track(Prefix + "SIMPLE");
        WriteEnv($"{key}=hello");

        EnvFile.Load(_directory);

        Assert.Equal("hello", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void Ignores_comments_and_blank_lines()
    {
        var key = Track(Prefix + "AFTER_COMMENT");
        WriteEnv($"# a comment\n\n   \n{key}=value\n");

        EnvFile.Load(_directory);

        Assert.Equal("value", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void Strips_surrounding_quotes()
    {
        var doubleQuoted = Track(Prefix + "DOUBLE");
        var singleQuoted = Track(Prefix + "SINGLE");
        WriteEnv($"{doubleQuoted}=\"quoted value\"\n{singleQuoted}='quoted value'");

        EnvFile.Load(_directory);

        Assert.Equal("quoted value", Environment.GetEnvironmentVariable(doubleQuoted));
        Assert.Equal("quoted value", Environment.GetEnvironmentVariable(singleQuoted));
    }

    [Fact]
    public void Keeps_equals_signs_inside_the_value()
    {
        // Connection strings and base64 secrets both contain '='.
        var key = Track(Prefix + "CONNECTION");
        WriteEnv($"{key}=Host=localhost;Password=a=b");

        EnvFile.Load(_directory);

        Assert.Equal("Host=localhost;Password=a=b", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void An_existing_environment_variable_wins()
    {
        var key = Track(Prefix + "PRESET");
        Environment.SetEnvironmentVariable(key, "from-the-real-environment");
        WriteEnv($"{key}=from-the-file");

        EnvFile.Load(_directory);

        Assert.Equal("from-the-real-environment", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void A_missing_env_file_is_not_an_error()
    {
        var empty = Path.Combine(Path.GetTempPath(), Prefix + "nowhere-" + Guid.NewGuid().ToString("N"));

        // No .env anywhere up the tree from a temp directory — deployed
        // environments set real variables instead, so this must stay quiet.
        EnvFile.Load(empty);
    }

    [Fact]
    public void Finds_the_env_file_in_a_parent_directory()
    {
        var key = Track(Prefix + "FROM_PARENT");
        WriteEnv($"{key}=found");
        var nested = Path.Combine(_directory, "bin", "Debug", "net8.0");
        Directory.CreateDirectory(nested);

        EnvFile.Load(nested);

        Assert.Equal("found", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void The_repository_env_file_is_discoverable_from_the_build_output()
    {
        // Guards the wiring itself: if .env stopped being found from bin/, the
        // app would fall back to defaults and quietly miss its configuration.
        Assert.NotNull(EnvFile.Find(AppContext.BaseDirectory));
    }

    [Fact]
    public void An_explicit_connection_string_wins_over_the_postgres_parts()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=explicit;Database=explicit;Username=u;Password=p",
                ["POSTGRES_HOST"] = "ignored",
                ["POSTGRES_DB"] = "ignored",
                ["POSTGRES_USER"] = "ignored",
                ["POSTGRES_PASSWORD"] = "ignored"
            })
            .Build();

        Assert.Equal("Host=explicit;Database=explicit;Username=u;Password=p",
            DatabaseHelper.ResolveConnectionString(config));
    }

    [Fact]
    public void Composes_a_connection_string_from_the_postgres_parts()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["POSTGRES_HOST"] = "db.example.com",
                ["POSTGRES_PORT"] = "6543",
                ["POSTGRES_DB"] = "fan_events",
                ["POSTGRES_USER"] = "fanuser",
                ["POSTGRES_PASSWORD"] = "fanpass"
            })
            .Build();

        var connectionString = DatabaseHelper.ResolveConnectionString(config);

        Assert.Contains("Host=db.example.com", connectionString);
        Assert.Contains("Port=6543", connectionString);
        Assert.Contains("Database=fan_events", connectionString);
        Assert.Contains("Username=fanuser", connectionString);
        Assert.Contains("Password=fanpass", connectionString);
    }

    [Fact]
    public void Missing_database_settings_fail_with_a_pointer_to_env_example()
    {
        var config = new ConfigurationBuilder().Build();

        var ex = Assert.Throws<InvalidOperationException>(
            () => DatabaseHelper.ResolveConnectionString(config));

        Assert.Contains(".env.example", ex.Message);
    }
}

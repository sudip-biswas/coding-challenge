namespace FanEvents.Api.DAL;

/// <summary>
/// Minimal .env loader: finds the .env file at the repository root and copies
/// its entries into the process environment, where the normal
/// AddEnvironmentVariables() configuration provider picks them up.
///
/// Call it before WebApplication.CreateBuilder() — the builder snapshots the
/// environment as it is built.
/// </summary>
public static class EnvFile
{
    private const int MaxLevelsUp = 8;

    /// <summary>
    /// Loads the nearest .env found by walking up from <paramref name="startDirectory"/>
    /// (the app's base directory by default). Missing file is not an error:
    /// deployed environments set real environment variables instead.
    /// Existing variables always win, so a real environment variable is never
    /// silently overwritten by a stale checkout.
    /// </summary>
    public static void Load(string? startDirectory = null)
    {
        var path = Find(startDirectory ?? AppContext.BaseDirectory);
        if (path is null)
        {
            return;
        }

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();

            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = Unquote(line[(separator + 1)..].Trim());

            if (Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    /// <summary>Walks up from a directory looking for a .env file.</summary>
    public static string? Find(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);

        for (var level = 0; level < MaxLevelsUp && directory is not null; level++)
        {
            var candidate = Path.Combine(directory.FullName, ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 &&
            ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }
}

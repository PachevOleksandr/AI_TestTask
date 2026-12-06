using Microsoft.Extensions.Configuration;

namespace ClaimsModule.Persistence;

public static class LocalSettingsConfiguration
{
    private const string SolutionFileName = "ClaimsModule.sln";
    private const string LocalSettingsFileName = "local.settings.json";

    public static IConfigurationBuilder AddBackendLocalSettings(this IConfigurationBuilder configuration)
    {
        var backendDirectory = FindBackendDirectory();
        if (backendDirectory is not null)
        {
            var localSettingsPath = Path.Combine(backendDirectory, LocalSettingsFileName);
            configuration.AddJsonFile(localSettingsPath, optional: true, reloadOnChange: false);
        }

        // Keep environment variables as the highest-priority configuration source.
        configuration.AddEnvironmentVariables();
        return configuration;
    }

    private static string? FindBackendDirectory()
    {
        foreach (var startingPath in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var directory = new DirectoryInfo(startingPath);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return null;
    }
}

namespace UrlShortener.Auth.Tests.TestSupport;

/// <summary>
/// Locates a file (e.g. the repo-root private_key.pem/public_key.pem) by walking up
/// from the test assembly's own output directory. Needed anywhere a test wires up real
/// JWT key material: the process working directory under the test runner is the test
/// assembly's bin output folder, not the project directory `dotnet run` uses, so a
/// relative appsettings.json path like "../private_key.pem" does not resolve.
/// </summary>
public static class RepoRootFileLocator
{
    public static string Find(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, fileName)))
        {
            directory = directory.Parent;
        }

        return directory is not null
            ? Path.Combine(directory.FullName, fileName)
            : throw new FileNotFoundException(
                $"Could not locate '{fileName}' by walking up from '{AppContext.BaseDirectory}'.");
    }
}

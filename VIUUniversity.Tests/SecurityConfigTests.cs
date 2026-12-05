namespace VIUUniversity.Tests;

public class SecurityConfigTests
{
    private static string RepoRoot()
    {
        // Walk up to the solution root (contains VIUUniversity.slnx).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "VIUUniversity.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root not found");
    }

    [Fact]
    public void BaseAppSettings_DoesNotContainLocalhostConnectionString()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "appsettings.json"));

        Assert.DoesNotContain("localhost", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Uid=root;Pwd=;", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BaseAppSettings_DoesNotUseWildcardAllowedHosts()
    {
        var json = File.ReadAllText(Path.Combine(RepoRoot(), "appsettings.json"));

        Assert.DoesNotContain("\"AllowedHosts\": \"*\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Program_DoesNotContainHardcodedApiKeyFallback()
    {
        var code = File.ReadAllText(Path.Combine(RepoRoot(), "Program.cs"));

        Assert.DoesNotContain("AQ.Ab8RN6", code, StringComparison.Ordinal);
        Assert.DoesNotContain("Last-resort fallback: the Gemini key", code, StringComparison.Ordinal);
    }

    [Fact]
    public void SeedData_DoesNotContainDefaultAdminPassword()
    {
        var code = File.ReadAllText(Path.Combine(RepoRoot(), "Data", "SeedData.cs"));

        Assert.DoesNotContain("Admin@123456", code, StringComparison.Ordinal);
    }
}

using EcoKoin.Services;

namespace EcoKoin.Core.Tests.Services;

public sealed class LocalSettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ecokoin-ls-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private void WriteFile(string content) => File.WriteAllText(Path.Combine(_dir, LocalSettings.FileName), content);

    [Fact]
    public void LoadFrom_MissingFile_ReturnsEmpty()
    {
        var settings = LocalSettings.LoadFrom(_dir);

        Assert.Null(settings.DatabaseConnection);
        Assert.Null(settings.WeatherApiKey);
    }

    [Fact]
    public void LoadFrom_ReadsAndTrimsBothValues()
    {
        WriteFile("""{"DatabaseConnection":"  Host=h;Password=p  ","WeatherApiKey":" KEY "}""");

        var settings = LocalSettings.LoadFrom(_dir);

        Assert.Equal("Host=h;Password=p", settings.DatabaseConnection);
        Assert.Equal("KEY", settings.WeatherApiKey);
    }

    [Fact]
    public void LoadFrom_BlankOrWrongTypedValues_AreNull()
    {
        WriteFile("""{"DatabaseConnection":"   ","WeatherApiKey":123}""");

        var settings = LocalSettings.LoadFrom(_dir);

        Assert.Null(settings.DatabaseConnection);
        Assert.Null(settings.WeatherApiKey);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("[]")]
    [InlineData("")]
    public void LoadFrom_MalformedFile_ReturnsEmptyWithoutThrowing(string content)
    {
        WriteFile(content);

        var settings = LocalSettings.LoadFrom(_dir);

        Assert.Null(settings.DatabaseConnection);
        Assert.Null(settings.WeatherApiKey);
    }

    [SkippableFact]
    public void DatabaseConfig_FallsBackToLocalSettings_WhenEnvironmentVariableUnset()
    {
        Skip.If(!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DatabaseConfig.ConnectionStringVariable)),
            "ECOKOIN_DB_CONNECTION is set on this machine; the environment variable wins by design.");

        var local = new LocalSettings("Host=file;Password=x", null);

        Assert.Equal("Host=file;Password=x", DatabaseConfig.GetConnectionString(local));
        Assert.Null(DatabaseConfig.GetConnectionString(LocalSettings.Empty));
    }
}

public class ApiConfigTests
{
    [Theory]
    [InlineData("https://ecokoin.example.com", "https://ecokoin.example.com/")]
    [InlineData("https://ecokoin.example.com/", "https://ecokoin.example.com/")]
    [InlineData("  https://x.up.railway.app/api  ", "https://x.up.railway.app/api/")]
    [InlineData("http://localhost:5080", "http://localhost:5080/")]
    [InlineData("http://127.0.0.1:5080/", "http://127.0.0.1:5080/")]
    public void Parse_AcceptsHttpsAndLocalhostAndAddsTrailingSlash(string raw, string expected)
        => Assert.Equal(expected, ApiConfig.Parse(raw).AbsoluteUri);

    [Theory]
    [InlineData("http://ecokoin.example.com")]
    [InlineData("ftp://ecokoin.example.com")]
    [InlineData("not a url")]
    [InlineData("ecokoin.example.com")]
    public void Parse_RejectsClearTextAndInvalidAddresses(string raw)
        => Assert.Throws<InvalidOperationException>(() => ApiConfig.Parse(raw));

    private static bool EnvSet(string name) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name));

    [SkippableFact]
    public void GetBaseUri_ExplicitSettingsFileWins()
    {
        Skip.If(EnvSet(ApiConfig.BaseUrlVariable), "ECOKOIN_API_URL is set on this machine; the environment variable wins by design.");

        var local = new LocalSettings(null, null, "https://api.example.com");

        Assert.True(ApiConfig.IsApiMode(local));
        Assert.Equal("https://api.example.com/", ApiConfig.GetBaseUri(local)!.AbsoluteUri);
    }

    [SkippableFact]
    public void GetBaseUri_WithNothingConfigured_UsesTheBuiltInAddress()
    {
        Skip.If(EnvSet(ApiConfig.BaseUrlVariable) || EnvSet(DatabaseConfig.ConnectionStringVariable),
            "ECOKOIN_API_URL or ECOKOIN_DB_CONNECTION is set on this machine.");

        Assert.True(ApiConfig.IsApiMode(LocalSettings.Empty));
        Assert.Equal(ApiConfig.DefaultBaseUrl + "/", ApiConfig.GetBaseUri(LocalSettings.Empty)!.AbsoluteUri);
    }

    [SkippableFact]
    public void GetBaseUri_WithOnlyADatabaseConnection_MeansDirectDatabaseMode()
    {
        Skip.If(EnvSet(ApiConfig.BaseUrlVariable), "ECOKOIN_API_URL is set on this machine.");

        var developer = new LocalSettings("Host=h;Password=p", null);

        Assert.False(ApiConfig.IsApiMode(developer));
        Assert.Null(ApiConfig.GetBaseUri(developer));
    }

    [SkippableFact]
    public void GetBaseUri_ExplicitAddressBeatsADatabaseConnection()
    {
        Skip.If(EnvSet(ApiConfig.BaseUrlVariable), "ECOKOIN_API_URL is set on this machine.");

        var both = new LocalSettings("Host=h;Password=p", null, "https://api.example.com");

        Assert.True(ApiConfig.IsApiMode(both));
    }

    [Fact]
    public void DefaultBaseUrl_IsAValidHttpsAddress()
        => Assert.StartsWith("https://", ApiConfig.Parse(ApiConfig.DefaultBaseUrl).AbsoluteUri);
}

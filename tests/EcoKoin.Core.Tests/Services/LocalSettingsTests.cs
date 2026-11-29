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

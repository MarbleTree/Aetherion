using System.Globalization;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Fixtures;
using Aetherion.MarketData.Validation;

namespace Aetherion.UnitTests;

public sealed class CsvMarketDataFixtureLoaderTests
{
    private const string Header = "SessionDate,Open,High,Low,Close,AdjustedClose,Volume,DataAvailableAtUtc,ProviderRevisionId";
    private static readonly Instrument Instrument = new("US:NYSE:FIXTURE", "FIXTURE", "NYSE", "USD");
    private static readonly CsvMarketDataFixtureLoader Loader = new();

    [Theory]
    [InlineData("valid-consecutive.csv", 3)]
    [InlineData("weekend-boundary.csv", 2)]
    [InlineData("holiday-boundary.csv", 2)]
    public async Task LoadAsync_LoadsValidFixtureSnapshots(string fileName, int expectedBars)
    {
        await using FileStream stream = File.OpenRead(FixturePath(fileName));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Snapshot);
        Assert.Equal(expectedBars, result.Snapshot.Bars.Length);
        Assert.Empty(result.Validation.Diagnostics.Where(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error));
    }

    [Fact]
    public async Task LoadAsync_ReportsMissingSessionWithoutRepairingData()
    {
        await using FileStream stream = File.OpenRead(FixturePath("missing-session.csv"));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Snapshot!.Bars.Length);
        MarketDataDiagnostic missing = Assert.Single(result.Validation.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session"));
        Assert.Equal(new DateOnly(2024, 1, 4), missing.SessionDate);
        Assert.Equal(MarketDataDiagnosticSeverity.Warning, missing.Severity);
    }

    [Fact]
    public async Task LoadAsync_StrictCompletenessMakesMissingSessionBlocking()
    {
        await using FileStream stream = File.OpenRead(FixturePath("missing-session.csv"));
        CsvFixtureLoadOptions options = CreateOptions(new MarketDataValidationOptions { RequireCompleteSessions = true });

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, options);

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        Assert.Equal(
            MarketDataDiagnosticSeverity.Error,
            Assert.Single(result.Validation.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session")).Severity);
    }

    [Fact]
    public async Task LoadAsync_RejectsDuplicateSessionRowsWithSourceLine()
    {
        await using FileStream stream = File.OpenRead(FixturePath("duplicate-session.csv"));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        MarketDataDiagnostic duplicate = Assert.Single(result.Validation.Diagnostics.Where(diagnostic => diagnostic.Code == "data.duplicate_session"));
        Assert.Equal(4, duplicate.RowNumber);
    }

    [Fact]
    public async Task LoadAsync_RejectsInvalidOhlcvWithoutReturningPartialSnapshot()
    {
        await using FileStream stream = File.OpenRead(FixturePath("invalid-ohlcv.csv"));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.invalid_market_bar" && diagnostic.RowNumber == 3);
    }

    [Fact]
    public async Task LoadAsync_PreservesUnknownAvailabilityAndMissingAdjustedClose()
    {
        await using FileStream availabilityStream = File.OpenRead(FixturePath("unknown-availability.csv"));
        CsvFixtureLoadResult availability = await Loader.LoadAsync(availabilityStream, CreateOptions());

        await using FileStream adjustedStream = File.OpenRead(FixturePath("missing-adjusted-close.csv"));
        CsvFixtureLoadResult adjustedClose = await Loader.LoadAsync(adjustedStream, CreateOptions());

        Assert.True(availability.Succeeded);
        Assert.Null(availability.Snapshot!.Bars[0].Provenance!.DataAvailableAtUtc);
        Assert.Contains(availability.Validation.Diagnostics, diagnostic => diagnostic.Code == "data.availability_unknown");
        Assert.True(adjustedClose.Succeeded);
        Assert.Null(adjustedClose.Snapshot!.Bars[0].AdjustedClose);
        Assert.Contains(adjustedClose.Validation.Diagnostics, diagnostic => diagnostic.Code == "data.adjusted_close_missing");
    }

    [Fact]
    public async Task LoadAsync_UsesConfigurableSuspiciousValueThresholds()
    {
        await using FileStream stream = File.OpenRead(FixturePath("suspicious-move.csv"));
        CsvFixtureLoadOptions options = CreateOptions(new MarketDataValidationOptions
        {
            SuspiciousPriceChangeFraction = 0.5m,
            SuspiciousVolumeChangeFraction = 2m
        });

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, options);

        Assert.True(result.Succeeded);
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "data.suspicious_price_change");
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "data.suspicious_volume_change");
    }

    [Fact]
    public async Task LoadAsync_PreservesProviderRevisionAndParsesQuotedEscapes()
    {
        string csv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n{Header}\n2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,\"rev, \"\"A\"\"\"";
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(csv));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.True(result.Succeeded);
        Assert.Equal("rev, \"A\"", result.Snapshot!.Bars[0].Provenance!.ProviderRevisionId);
    }

    [Fact]
    public async Task LoadAsync_ParsesValidMultilineQuotedFieldButRejectsItsInvalidNumericValue()
    {
        string csv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n{Header}\n2024-01-03,\"1\n00\",102,99,101,101,1000,2024-01-03T22:00:00Z,revision";
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(csv));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.invalid_value");
        Assert.DoesNotContain(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.malformed_quotes");
    }

    [Fact]
    public async Task LoadAsync_AcceptsMultilineQuotedFieldWhenItsNormalizedValueIsValid()
    {
        string csv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n{Header}\n2024-01-03,\"100\n\",102,99,101,101,1000,2024-01-03T22:00:00Z,revision";
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(csv));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.True(result.Succeeded);
        Assert.Equal(100m, result.Snapshot!.Bars[0].Open);
    }

    [Fact]
    public async Task LoadAsync_ReportsNonNumericValuesAndMalformedQuotes()
    {
        string numericCsv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n{Header}\n2024-01-03,not-a-number,102,99,101,101,1000,2024-01-03T22:00:00Z,revision";
        await using MemoryStream numericStream = new(Encoding.UTF8.GetBytes(numericCsv));
        CsvFixtureLoadResult numericResult = await Loader.LoadAsync(numericStream, CreateOptions());

        string malformedCsv = $"{CsvMarketDataFixtureLoader.SchemaVersion}\n{Header}\n2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,\"malformed";
        await using MemoryStream malformedStream = new(Encoding.UTF8.GetBytes(malformedCsv));
        CsvFixtureLoadResult malformedResult = await Loader.LoadAsync(malformedStream, CreateOptions());

        Assert.Contains(numericResult.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.invalid_value");
        Assert.Contains(malformedResult.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.malformed_quotes");
    }

    [Theory]
    [InlineData("")]
    [InlineData("# Aetherion Market Data Fixture v1\nSessionDate,Open\n2024-01-03,100")]
    [InlineData("# Aetherion Market Data Fixture v2\n" + Header)]
    [InlineData("# Aetherion Market Data Fixture v1\n" + Header + "\n2024-13-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,revision")]
    [InlineData("# Aetherion Market Data Fixture v1\n" + Header + "\n2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00,revision")]
    [InlineData("# Aetherion Market Data Fixture v1\n" + Header + "\n2024-01-03,100,102,99,101,101,1000,2024-01-03T22:00:00Z,\"unterminated")]
    public async Task LoadAsync_RejectsMalformedFixture(string content)
    {
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(content));

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        Assert.NotEmpty(result.Validation.Diagnostics.Where(diagnostic => diagnostic.Severity == MarketDataDiagnosticSeverity.Error));
    }

    [Fact]
    public async Task LoadAsync_ParsesNumbersIndependentlyOfCurrentCulture()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            await using FileStream stream = File.OpenRead(FixturePath("valid-consecutive.csv"));

            CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

            Assert.True(result.Succeeded);
            Assert.Equal(101m, result.Snapshot!.Bars[0].Close);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public async Task LoadAsync_HonorsCancellation()
    {
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(""));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Loader.LoadAsync(stream, CreateOptions(), cancellation.Token));
    }

    [Fact]
    public async Task LoadAsync_DoesNotSilentlyAcceptInvalidUtf8()
    {
        await using MemoryStream stream = new([0xC3, 0x28]);

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.invalid_utf8");
    }

    [Fact]
    public async Task LoadAsync_RejectsFixtureLargerThanSupportedLimit()
    {
        byte[] oversizedContent = new byte[(16 * 1024 * 1024) + 1];
        await using NonSeekableMemoryStream stream = new(oversizedContent);

        CsvFixtureLoadResult result = await Loader.LoadAsync(stream, CreateOptions());

        Assert.False(result.Succeeded);
        Assert.Null(result.Snapshot);
        Assert.Contains(result.Validation.Diagnostics, diagnostic => diagnostic.Code == "csv.input_too_large");
    }

    private static CsvFixtureLoadOptions CreateOptions(MarketDataValidationOptions? validationOptions = null)
    {
        MarketDataProvenance provenance = new(
            "synthetic-fixture",
            new DateTimeOffset(2024, 12, 31, 22, 0, 0, TimeSpan.Zero),
            PriceAdjustmentPolicy.Raw,
            datasetId: "fixture-dataset");
        return new CsvFixtureLoadOptions(
            Instrument,
            provenance,
            new UsEquityTradingCalendar("NYSE"),
            "snapshot-fixture",
            new DateTimeOffset(2024, 12, 31, 22, 0, 0, TimeSpan.Zero),
            "fixture-v1",
            validationOptions);
    }

    private static string FixturePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName);

    private sealed class NonSeekableMemoryStream(byte[] content) : MemoryStream(content)
    {
        public override bool CanSeek => false;
    }
}
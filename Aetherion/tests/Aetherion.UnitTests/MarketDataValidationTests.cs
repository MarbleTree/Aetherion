using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Validation;

namespace Aetherion.UnitTests;

public sealed class MarketDataValidationTests
{
    private static readonly Instrument Instrument = new("US:NYSE:TEST", "TEST", "NYSE", "USD");
    private static readonly UsEquityTradingCalendar Calendar = new("NYSE");
    private readonly MarketDataValidator validator = new();

    [Fact]
    public void Validate_ReportsDuplicateOutOfOrderAndMissingSessions()
    {
        MarketDataValidationResult result = Validate(
        [
            CreateBar(new DateOnly(2024, 1, 3), 100m),
            CreateBar(new DateOnly(2024, 1, 5), 102m),
            CreateBar(new DateOnly(2024, 1, 3), 101m)
        ]);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.duplicate_session");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.out_of_order_session");
        Assert.Equal(
            MarketDataDiagnosticSeverity.Warning,
            Assert.Single(result.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session")).Severity);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public void Validate_MissingSessionsAreWarningsByDefaultAndErrorsInStrictMode()
    {
        MarketBar[] bars =
        [
            CreateBar(new DateOnly(2024, 1, 3), 100m),
            CreateBar(new DateOnly(2024, 1, 5), 102m)
        ];

        MarketDataValidationResult defaultResult = Validate(bars);
        MarketDataValidationResult strictResult = Validate(bars, new MarketDataValidationOptions { RequireCompleteSessions = true });

        Assert.Equal(
            MarketDataDiagnosticSeverity.Warning,
            Assert.Single(defaultResult.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session")).Severity);
        Assert.False(defaultResult.HasErrors);
        Assert.Equal(
            MarketDataDiagnosticSeverity.Error,
            Assert.Single(strictResult.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session")).Severity);
        Assert.True(strictResult.HasErrors);
    }

    [Fact]
    public void Validate_ReportsInvalidInstrumentAndNonTradingDates()
    {
        Instrument otherInstrument = new("US:NASDAQ:OTHER", "OTHER", "NASDAQ", "USD");
        MarketBar wrongInstrument = CreateBar(new DateOnly(2024, 1, 3), 100m, instrument: otherInstrument);
        MarketBar weekend = CreateBar(new DateOnly(2024, 1, 6), 101m);

        MarketDataValidationResult result = Validate([wrongInstrument, weekend]);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.instrument_mismatch");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "calendar.non_trading_session");
    }

    [Fact]
    public void Validate_ReportsUnknownAvailabilityAndAdjustmentPolicy()
    {
        MarketBar bar = CreateBar(
            new DateOnly(2024, 1, 3),
            100m,
            adjustmentPolicy: PriceAdjustmentPolicy.Unknown,
            omitAdjustedClose: true,
            omitProvenance: true);

        MarketDataProvenance snapshotProvenance = new(
            "synthetic",
            new DateTimeOffset(2024, 1, 5, 22, 0, 0, TimeSpan.Zero),
            PriceAdjustmentPolicy.Unknown,
            datasetId: "test-dataset");
        MarketDataValidationResult result = validator.Validate(Instrument, [bar], snapshotProvenance, Calendar);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.adjusted_close_missing");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.adjustment_policy_unknown");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.availability_unknown");
        Assert.False(result.HasErrors);
    }

    [Fact]
    public void Validate_ReportsInconsistentSourceAndDatasetProvenance()
    {
        MarketDataProvenance mismatch = CreateProvenance("different-source", "different-dataset");
        MarketBar bar = CreateBar(new DateOnly(2024, 1, 3), 100m, provenance: mismatch);

        MarketDataValidationResult result = Validate([bar]);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.provenance_mismatch");
    }

    [Fact]
    public void Validate_ReportsAdjustmentPolicyMismatchWithoutBarProvenance()
    {
        MarketBar bar = CreateBar(
            new DateOnly(2024, 1, 3),
            100m,
            adjustmentPolicy: PriceAdjustmentPolicy.Unknown,
            omitAdjustedClose: true,
            omitProvenance: true);

        MarketDataValidationResult result = Validate([bar]);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.adjustment_policy_mismatch");
    }

    [Fact]
    public void Validate_ReportsConfiguredPriceVolumeAndCoverageWarnings()
    {
        MarketDataValidationOptions options = new()
        {
            ExpectedStartDate = new DateOnly(2024, 1, 3),
            ExpectedEndDate = new DateOnly(2024, 1, 5),
            SuspiciousPriceChangeFraction = 0.5m,
            SuspiciousVolumeChangeFraction = 2m
        };
        MarketDataValidationResult result = Validate(
        [
            CreateBar(new DateOnly(2024, 1, 3), 100m, 10m),
            CreateBar(new DateOnly(2024, 1, 5), 200m, 100m)
        ],
        options);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.suspicious_price_change");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.suspicious_volume_change");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.missing_trading_session");
        Assert.Equal(
            MarketDataDiagnosticSeverity.Warning,
            Assert.Single(result.Diagnostics.Where(diagnostic => diagnostic.Code == "data.missing_trading_session")).Severity);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == "data.stale_or_incomplete");
    }

    [Fact]
    public void Validate_OrdersDiagnosticsDeterministically()
    {
        MarketBar[] bars =
        [
            CreateBar(new DateOnly(2024, 1, 5), 102m),
            CreateBar(new DateOnly(2024, 1, 3), 100m),
            CreateBar(new DateOnly(2024, 1, 5), 103m)
        ];

        string[] first = Validate(bars).Diagnostics.Select(diagnostic => $"{diagnostic.SessionDate}:{diagnostic.Code}:{diagnostic.RowNumber}").ToArray();
        string[] second = Validate(bars).Diagnostics.Select(diagnostic => $"{diagnostic.SessionDate}:{diagnostic.Code}:{diagnostic.RowNumber}").ToArray();

        Assert.Equal(first, second);
    }

    [Fact]
    public void Validate_RequiresDatasetIdentity()
    {
        MarketDataProvenance missingDataset = new(
            "synthetic",
            new DateTimeOffset(2024, 1, 5, 22, 0, 0, TimeSpan.Zero),
            PriceAdjustmentPolicy.Raw);

        MarketDataValidationResult result = validator.Validate(
            Instrument,
            [CreateBar(new DateOnly(2024, 1, 3), 100m)],
            missingDataset,
            Calendar);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "data.dataset_identity_missing");
    }

    [Fact]
    public void Validate_CanMakeAdjustedCloseBlockingAndReportsUnsupportedDates()
    {
        MarketBar missingAdjustedClose = CreateBar(
            new DateOnly(2024, 1, 3),
            100m,
            omitAdjustedClose: true);
        MarketDataValidationResult missingAdjustedResult = Validate(
            [missingAdjustedClose],
            new MarketDataValidationOptions { RequireAdjustedClose = true });
        MarketBar unsupportedDate = CreateBar(new DateOnly(1970, 12, 31), 100m);
        MarketDataValidationResult unsupportedDateResult = Validate([unsupportedDate]);

        Assert.Equal(
            MarketDataDiagnosticSeverity.Error,
            Assert.Single(missingAdjustedResult.Diagnostics.Where(diagnostic => diagnostic.Code == "data.adjusted_close_missing")).Severity);
        Assert.Contains(unsupportedDateResult.Diagnostics, diagnostic => diagnostic.Code == "calendar.unsupported_date");
    }

    private static MarketDataValidationResult Validate(
        IEnumerable<MarketBar?> bars,
        MarketDataValidationOptions? options = null) =>
        new MarketDataValidator().Validate(Instrument, bars, CreateProvenance(), Calendar, options);

    private static MarketBar CreateBar(
        DateOnly date,
        decimal close,
        decimal volume = 10m,
        Instrument? instrument = null,
        PriceAdjustmentPolicy adjustmentPolicy = PriceAdjustmentPolicy.Raw,
        decimal? adjustedClose = null,
        MarketDataProvenance? provenance = null,
        bool omitAdjustedClose = false,
        bool omitProvenance = false)
    {
        decimal? actualAdjustedClose = omitAdjustedClose ? null : adjustedClose ?? close;
        return new MarketBar(
            instrument ?? Instrument,
            date,
            close,
            close + 2m,
            close - 2m,
            close,
            actualAdjustedClose,
            volume,
            adjustmentPolicy,
            omitProvenance ? null : provenance ?? CreateProvenance(adjustmentPolicy: adjustmentPolicy));
    }

    private static MarketDataProvenance CreateProvenance(
        string source = "synthetic",
        string dataset = "test-dataset",
        PriceAdjustmentPolicy adjustmentPolicy = PriceAdjustmentPolicy.Raw) =>
        new(
            source,
            new DateTimeOffset(2024, 1, 5, 22, 0, 0, TimeSpan.Zero),
            adjustmentPolicy,
            new DateTimeOffset(2024, 1, 5, 22, 0, 0, TimeSpan.Zero),
            dataset,
            providerAdjustmentDescription: adjustmentPolicy == PriceAdjustmentPolicy.ProviderDefined ? "fixture-defined" : null);
}
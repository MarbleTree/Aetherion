using System.Globalization;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Historical;
using Aetherion.MarketData.Validation;

namespace Aetherion.UnitTests;

public sealed class HistoricalDatasetImportTests
{
    private const string Header = "Date,Open,High,Low,Close,Volume";
    private static readonly Instrument Instrument = new("US:NYSE:HIST", "HIST", "NYSE", "USD");
    private static readonly CsvHistoricalMarketDataImporter Importer = new();

    [Fact]
    public void Import_RawOnlyDatasetIsRetrospectiveButNotAdjustedForecastCompatible()
    {
        string csv = Csv(
            "2024-01-08,100,102,99,101,1000",
            "2024-01-09,101,103,100,102,1100");

        HistoricalDatasetImportResult result = Import(csv, CreateSpecification());

        Assert.True(result.Succeeded);
        Assert.Equal(HistoricalResearchReadinessStatus.RetrospectiveResearchReady, result.ReadinessAssessment.Status);
        Assert.True(result.ReadinessAssessment.RetrospectiveResearchCompatible);
        Assert.False(result.ReadinessAssessment.ForecastingCompatible);
        Assert.Equal(2, result.QualityReport.AcceptedRows);
        Assert.All(result.Observations, item => Assert.Null(item.NormalizedAdjustedClose));
        Assert.Equal(2, result.QualityReport.MissingAdjustedCloseValues);
    }

    [Fact]
    public void Import_UnknownAdjustmentDoesNotExposeProviderAdjustedValueForResearch()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose\n2024-01-08,100,102,99,101,1000,90";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.Unknown,
            importAdjustedCloseColumn: true);

        HistoricalDatasetImportResult result = Import(csv, specification);

        HistoricalDatasetObservation observation = Assert.Single(result.Observations);
        Assert.Equal(90m, observation.ProviderAdjustedClose);
        Assert.Null(observation.NormalizedAdjustedClose);
        Assert.Equal(HistoricalResearchReadinessStatus.InsufficientProvenance, result.ReadinessAssessment.Status);
        Assert.False(result.ReadinessAssessment.AdjustmentSemanticsKnown);
    }

    [Fact]
    public void Import_RawPolicyDoesNotAssignUnknownAdjustedCloseSemantics()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose\n2024-01-08,100,102,99,101,1000,101";
        HistoricalDatasetImportResult result = Import(
            csv,
            CreateSpecification(priceAdjustmentPolicy: PriceAdjustmentPolicy.Raw, importAdjustedCloseColumn: true));

        HistoricalDatasetObservation observation = Assert.Single(result.Observations);
        Assert.Equal(101m, observation.ProviderAdjustedClose);
        Assert.Null(observation.NormalizedAdjustedClose);
        Assert.Equal(1, result.QualityReport.MissingAdjustedCloseValues);
    }

    [Fact]
    public void Import_CompleteDeclaredAvailabilityAndRevisionMetadataIsNotIndependentEvidence()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc,ProviderRevisionId\n"
            + "2024-01-08,100,102,99,101,1000,101,2024-01-08T22:15:00Z,rev-1\n"
            + "2024-01-09,101,103,100,102,1100,102,2024-01-09T22:15:00Z,rev-2\n"
            + "2024-01-10,102,104,101,103,1200,103,2024-01-10T22:15:00Z,rev-3";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: true,
            importProviderRevisionColumn: true,
            sourceRetrievedAtUtc: new DateTimeOffset(2024, 1, 11, 12, 0, 0, TimeSpan.Zero));

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.True(result.Succeeded);
        Assert.Equal(HistoricalResearchReadinessStatus.PointInTimeEvidenceUnverified, result.ReadinessAssessment.Status);
        Assert.True(result.ReadinessAssessment.AvailabilityMetadataComplete);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
        Assert.True(result.ReadinessAssessment.ForecastingCompatible);
        Assert.True(result.ReadinessAssessment.RevisionMetadataComplete);
        Assert.Contains(result.ReadinessAssessment.Reasons, reason => reason.Contains("not independently verified", StringComparison.Ordinal));
        Assert.Equal(3, result.QualityReport.ProviderRevisionRows);
        Assert.Equal(new DateTimeOffset(2024, 1, 8, 22, 15, 0, TimeSpan.Zero), result.Observations[0].DataAvailableAtUtc);
        Assert.NotEqual(specification.SourceRetrievedAtUtc, result.Observations[0].DataAvailableAtUtc);
        Assert.Equal(["rev-1", "rev-2", "rev-3"], result.Observations.Select(item => item.ProviderRevisionId));
    }

    [Fact]
    public void Import_RetrievalTimeDoesNotBecomeUnknownHistoricalAvailability()
    {
        HistoricalDatasetImportResult result = Import(
            Csv("2024-01-08,100,102,99,101,1000"),
            CreateSpecification(sourceRetrievedAtUtc: new DateTimeOffset(2024, 1, 11, 12, 0, 0, TimeSpan.Zero)));

        Assert.Null(Assert.Single(result.Observations).DataAvailableAtUtc);
        Assert.Equal(1, result.QualityReport.UnknownAvailabilityRows);
        Assert.False(result.ReadinessAssessment.AvailabilityMetadataComplete);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
        Assert.NotEqual(HistoricalResearchReadinessStatus.PointInTimeResearchReady, result.ReadinessAssessment.Status);
    }

    [Fact]
    public void Import_ExplicitAvailabilityIsIndependentFromSourceRetrievalTime()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc\n"
            + "2024-01-08,100,102,99,101,1000,101,2024-01-08T22:15:00Z";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: true,
            omitSourceRetrievedAtUtc: true);

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.True(result.ReadinessAssessment.AvailabilityMetadataComplete);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
        Assert.False(result.ReadinessAssessment.ForecastingCompatible);
        Assert.Equal(HistoricalResearchReadinessStatus.InsufficientProvenance, result.ReadinessAssessment.Status);
    }

    [Fact]
    public void Import_DatasetRevisionIdentifierCanCoverExplicitlyVersionedImport()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc\n"
            + "2024-01-08,100,102,99,101,1000,101,2024-01-08T22:15:00Z";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: true,
            providerRevisionIdentifier: "provider-v7");

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.True(result.ReadinessAssessment.RevisionMetadataComplete);
        Assert.Equal(0, result.ReadinessAssessment.ProviderRevisionRows);
        Assert.Equal(HistoricalResearchReadinessStatus.PointInTimeEvidenceUnverified, result.ReadinessAssessment.Status);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
    }

    [Fact]
    public void Import_PartialRevisionMetadataIsNotCompleteAndExplainsTheLimitation()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc,ProviderRevisionId\n"
            + "2024-01-08,100,102,99,101,1000,101,2024-01-08T22:15:00Z,rev-1\n"
            + "2024-01-09,101,103,100,102,1100,102,2024-01-09T22:15:00Z,";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: true,
            importProviderRevisionColumn: true);

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.True(result.Succeeded);
        Assert.True(result.ReadinessAssessment.AvailabilityMetadataComplete);
        Assert.False(result.ReadinessAssessment.RevisionMetadataComplete);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
        Assert.NotEqual(HistoricalResearchReadinessStatus.PointInTimeResearchReady, result.ReadinessAssessment.Status);
        Assert.Contains(result.ReadinessAssessment.Reasons, reason => reason.Contains("Provider revision metadata is incomplete", StringComparison.Ordinal));
    }

    [Fact]
    public void Import_UsableAdjustedPricesWithUnknownAvailabilityRemainRetrospectiveOnly()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose\n"
            + "2024-01-08,100,102,99,101,1000,101";
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            importAdjustedCloseColumn: true);

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.Equal(HistoricalResearchReadinessStatus.RetrospectiveResearchReady, result.ReadinessAssessment.Status);
        Assert.True(result.ReadinessAssessment.RetrospectiveResearchCompatible);
        Assert.False(result.ReadinessAssessment.ForecastingCompatible);
        Assert.False(result.ReadinessAssessment.AvailabilityMetadataComplete);
        Assert.False(result.ReadinessAssessment.HistoricalEvidenceIndependentlyVerified);
        Assert.Contains(result.ReadinessAssessment.Reasons, reason => reason.Contains("stricter point-in-time readiness was not established", StringComparison.Ordinal));
        Assert.Equal(101m, Assert.Single(result.Observations).NormalizedAdjustedClose);
    }

    [Fact]
    public void Import_MissingRequiredFieldIsReportedAsRejectedRow()
    {
        HistoricalDatasetImportResult result = Import(
            Csv("2024-01-08,,102,99,101,1000"),
            CreateSpecification());

        Assert.Equal(1, result.QualityReport.TotalInputRows);
        Assert.Equal(0, result.QualityReport.AcceptedRows);
        Assert.Equal(1, result.QualityReport.RejectedRows);
        Assert.Contains(result.QualityReport.Diagnostics, item => item.Code == "csv.required_value_missing" && item.RowNumber == 2);
    }

    [Fact]
    public void Import_DefaultExplicitAvailabilityTimestampIsRejected()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc\n"
            + "2024-01-08,100,102,99,101,1000,101,0001-01-01T00:00:00Z";
        HistoricalDatasetImportResult result = Import(
            csv,
            CreateSpecification(
                priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
                availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
                importAdjustedCloseColumn: true,
                importAvailabilityColumn: true));

        Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, result.ReadinessAssessment.Status);
        Assert.Contains(result.QualityReport.Diagnostics, item => item.Code == "csv.invalid_timestamp" && item.RowNumber == 2);
    }

    [Fact]
    public void Import_UnsortedRowsAreDeterministicallyNormalizedAndReported()
    {
        HistoricalDatasetImportResult result = Import(
            Csv(
                "2024-01-10,102,104,101,103,1200",
                "2024-01-08,100,102,99,101,1000",
                "2024-01-09,101,103,100,102,1100"),
            CreateSpecification());

        Assert.Equal(
            [new DateOnly(2024, 1, 8), new DateOnly(2024, 1, 9), new DateOnly(2024, 1, 10)],
            result.Observations.Select(item => item.SessionDate));
        Assert.Contains(result.QualityReport.Diagnostics, item => item.Code == "csv.source_order_normalized" && item.RowNumber == 3);
        Assert.Equal(HistoricalResearchReadinessStatus.ImportedWithWarnings, result.ReadinessAssessment.Status);
    }

    [Fact]
    public void Import_DuplicateSessionRejectsByDefaultAndCanExplicitlyExcludeExtraRows()
    {
        string csv = Csv(
            "2024-01-08,100,102,99,101,1000",
            "2024-01-08,101,103,100,102,1100");

        HistoricalDatasetImportResult rejected = Import(csv, CreateSpecification());
        HistoricalDatasetImportResult excluded = Import(
            csv,
            CreateSpecification(duplicateSessionPolicy: HistoricalDuplicateSessionPolicy.ExcludeDuplicateRows));

        Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, rejected.ReadinessAssessment.Status);
        Assert.Equal(1, rejected.QualityReport.DuplicateSessionRows);
        Assert.Single(excluded.Observations);
        Assert.Equal(1, excluded.QualityReport.RejectedRows);
        Assert.Equal(HistoricalResearchReadinessStatus.ImportedWithWarnings, excluded.ReadinessAssessment.Status);
    }

    [Fact]
    public void Import_MissingSessionsAreReportedAndPolicyCanBlockImport()
    {
        string csv = Csv(
            "2024-01-08,100,102,99,101,1000",
            "2024-01-10,102,104,101,103,1200");

        HistoricalDatasetImportResult warning = Import(csv, CreateSpecification());
        HistoricalDatasetImportResult rejected = Import(
            csv,
            CreateSpecification(missingSessionPolicy: HistoricalMissingSessionPolicy.RejectImport));

        Assert.Equal(1, warning.QualityReport.MissingTradingSessions);
        Assert.Contains(warning.QualityReport.Diagnostics, item => item.Code == "data.missing_trading_session" && item.SessionDate == new DateOnly(2024, 1, 9));
        Assert.Equal(HistoricalResearchReadinessStatus.ImportedWithWarnings, warning.ReadinessAssessment.Status);
        Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, rejected.ReadinessAssessment.Status);
    }

    [Theory]
    [InlineData("2024-01-08,-100,102,99,101,1000", "csv.invalid_price")]
    [InlineData("2024-01-08,100,99,101,100,1000", "csv.invalid_ohlc")]
    [InlineData("2024-01-08,100,102,99,101,-1", "csv.invalid_volume")]
    [InlineData("2024-01-06,100,102,99,101,1000", "calendar.non_trading_session")]
    [InlineData("not-a-date,100,102,99,101,1000", "csv.invalid_date")]
    [InlineData("2024-01-08,one,102,99,101,1000", "csv.invalid_value")]
    public void Import_RejectsInvalidRowsWithSourceLocation(string row, string expectedCode)
    {
        HistoricalDatasetImportResult result = Import(Csv(row), CreateSpecification());

        Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, result.ReadinessAssessment.Status);
        Assert.Equal(1, result.QualityReport.RejectedRows);
        Assert.Contains(result.QualityReport.Diagnostics, item => item.Code == expectedCode && item.RowNumber == 2);
    }

    [Fact]
    public void Import_InvalidRowsCanOnlyBeExcludedWhenThePolicyMakesItExplicit()
    {
        HistoricalDatasetImportResult result = Import(
            Csv("2024-01-08,-100,102,99,101,1000", "2024-01-09,101,103,100,102,1100"),
            CreateSpecification(invalidRowPolicy: HistoricalInvalidRowPolicy.ExcludeInvalidRows));

        Assert.Equal(HistoricalResearchReadinessStatus.ImportedWithWarnings, result.ReadinessAssessment.Status);
        Assert.Equal(2, result.QualityReport.TotalInputRows);
        Assert.Equal(1, result.QualityReport.AcceptedRows);
        Assert.Equal(1, result.QualityReport.RejectedRows);
        Assert.Equal(MarketDataDiagnosticSeverity.Warning, Assert.Single(result.QualityReport.Diagnostics.Where(item => item.Code == "csv.invalid_price")).Severity);
    }

    [Fact]
    public void Import_ExplicitCloseEquivalenceIsRequiredToNormalizeRawCloseAsAdjustedClose()
    {
        string csv = Csv("2024-01-08,100,102,99,101,1000");
        HistoricalDatasetImportResult undeclared = Import(csv, CreateSpecification());
        HistoricalDatasetImportResult declared = Import(csv, CreateSpecification(closeEqualsAdjustedCloseDeclared: true));

        Assert.Null(Assert.Single(undeclared.Observations).NormalizedAdjustedClose);
        Assert.Equal(101m, Assert.Single(declared.Observations).NormalizedAdjustedClose);
        Assert.NotEqual(undeclared.ResearchFingerprint, declared.ResearchFingerprint);
    }

    [Fact]
    public void Import_SameResearchInputsIgnoreOperationalFilenameAndRetrievalTimestamp()
    {
        byte[] source = Encoding.UTF8.GetBytes(Csv("2024-01-08,100,102,99,101,1000"));
        HistoricalDatasetImportSpecification firstSpec = CreateSpecification(
            sourceFilename: "first.csv",
            sourceRetrievedAtUtc: new DateTimeOffset(2024, 1, 11, 12, 0, 0, TimeSpan.Zero),
            exceptionalCalendarClosures: [new DateOnly(2024, 2, 1), new DateOnly(2024, 1, 15)]);
        HistoricalDatasetImportSpecification secondSpec = CreateSpecification(
            sourceFilename: "second.csv",
            sourceRetrievedAtUtc: new DateTimeOffset(2025, 1, 11, 12, 0, 0, TimeSpan.Zero),
            exceptionalCalendarClosures: [new DateOnly(2024, 1, 15), new DateOnly(2024, 2, 1)]);

        HistoricalDatasetImportResult first = Importer.Import(firstSpec, HistoricalImportCalendarResolver.Resolve(firstSpec), source);
        HistoricalDatasetImportResult second = Importer.Import(secondSpec, HistoricalImportCalendarResolver.Resolve(secondSpec), source);

        Assert.Equal(first.SourceSha256, second.SourceSha256);
        Assert.Equal(first.ResearchFingerprint, second.ResearchFingerprint);
    }

    [Fact]
    public void Import_SourceBytesAndNormalizationPoliciesChangeResearchFingerprint()
    {
        HistoricalDatasetImportSpecification baseline = CreateSpecification();
        HistoricalDatasetImportSpecification changedPolicy = CreateSpecification(
            missingSessionPolicy: HistoricalMissingSessionPolicy.RejectImport);
        HistoricalDatasetImportResult first = Import(Csv("2024-01-08,100,102,99,101,1000"), baseline);
        HistoricalDatasetImportResult changedSource = Import(Csv("2024-01-08,100,103,99,101,1000"), baseline);
        HistoricalDatasetImportResult changedNormalization = Import(Csv("2024-01-08,100,102,99,101,1000"), changedPolicy);

        Assert.NotEqual(first.SourceSha256, changedSource.SourceSha256);
        Assert.NotEqual(first.ResearchFingerprint, changedSource.ResearchFingerprint);
        Assert.NotEqual(first.ResearchFingerprint, changedNormalization.ResearchFingerprint);
    }

    [Fact]
    public void Import_RequiresOptionalColumnsToBeExplicitlyConfigured()
    {
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose\n2024-01-08,100,102,99,101,1000,101";

        HistoricalDatasetImportResult result = Import(csv, CreateSpecification());

        Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, result.ReadinessAssessment.Status);
        Assert.Contains(result.QualityReport.Diagnostics, item => item.Code == "csv.optional_column_not_configured");
    }

    [Fact]
    public void Import_RequiresExplicitAvailabilityColumnAndPreservesProviderRevisions()
    {
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            priceAdjustmentPolicy: PriceAdjustmentPolicy.SplitAdjusted,
            availabilityPolicy: HistoricalAvailabilityPolicy.ExplicitPerObservation,
            importAdjustedCloseColumn: true,
            importAvailabilityColumn: true,
            importProviderRevisionColumn: true,
            sourceRetrievedAtUtc: new DateTimeOffset(2024, 1, 11, 12, 0, 0, TimeSpan.Zero));
        string csv = "Date,Open,High,Low,Close,Volume,AdjustedClose,DataAvailableAtUtc,ProviderRevisionId\n"
            + "2024-01-08,100,102,99,101,1000,101,2024-01-08T22:15:00Z,revision-a";

        HistoricalDatasetImportResult result = Import(csv, specification);

        Assert.Equal("revision-a", Assert.Single(result.Observations).ProviderRevisionId);
        Assert.Equal(new DateTimeOffset(2024, 1, 8, 22, 15, 0, TimeSpan.Zero), result.Observations[0].DataAvailableAtUtc);
    }

    [Fact]
    public void Import_IncompleteSourceProvenanceIsNotResearchReady()
    {
        HistoricalDatasetImportSpecification specification = CreateSpecification(
            sourceIdentifier: null,
            omitSourceRetrievedAtUtc: true,
            declaredMarket: null,
            declaredTimeZoneId: null);

        HistoricalDatasetImportResult result = Import(Csv("2024-01-08,100,102,99,101,1000"), specification);

        Assert.Equal(HistoricalResearchReadinessStatus.InsufficientProvenance, result.ReadinessAssessment.Status);
        Assert.True(result.ReadinessAssessment.StructuralValidity);
        Assert.False(result.ReadinessAssessment.RetrospectiveResearchCompatible);
        Assert.Contains(result.ReadinessAssessment.Reasons, reason => reason.Contains("provenance is incomplete", StringComparison.Ordinal));
    }

    [Fact]
    public void Import_ParsesDecimalsInvariantlyAndRejectsInvalidUtf8()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            HistoricalDatasetImportResult valid = Import(Csv("2024-01-08,100.5,102,99,101,1000"), CreateSpecification());
            HistoricalDatasetImportResult invalidUtf8 = Importer.Import(
                CreateSpecification(),
                HistoricalImportCalendarResolver.Resolve(CreateSpecification()),
                new byte[] { 0xC3, 0x28 });

            Assert.Equal(100.5m, Assert.Single(valid.Observations).Open);
            Assert.Equal(HistoricalResearchReadinessStatus.ImportRejected, invalidUtf8.ReadinessAssessment.Status);
            Assert.Contains(invalidUtf8.QualityReport.Diagnostics, item => item.Code == "csv.invalid_utf8");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static HistoricalDatasetImportResult Import(string csv, HistoricalDatasetImportSpecification specification)
    {
        return Importer.Import(
            specification,
            HistoricalImportCalendarResolver.Resolve(specification),
            Encoding.UTF8.GetBytes(csv));
    }

    private static HistoricalDatasetImportSpecification CreateSpecification(
        PriceAdjustmentPolicy priceAdjustmentPolicy = PriceAdjustmentPolicy.Raw,
        HistoricalAvailabilityPolicy availabilityPolicy = HistoricalAvailabilityPolicy.UnknownHistoricalAvailability,
        HistoricalMissingSessionPolicy missingSessionPolicy = HistoricalMissingSessionPolicy.Warn,
        HistoricalDuplicateSessionPolicy duplicateSessionPolicy = HistoricalDuplicateSessionPolicy.RejectImport,
        HistoricalInvalidRowPolicy invalidRowPolicy = HistoricalInvalidRowPolicy.RejectImport,
        bool importAdjustedCloseColumn = false,
        bool importAvailabilityColumn = false,
        bool importProviderRevisionColumn = false,
        bool closeEqualsAdjustedCloseDeclared = false,
        string sourceFilename = "source.csv",
        string? sourceIdentifier = "manual-csv",
        DateTimeOffset? sourceRetrievedAtUtc = null,
        bool omitSourceRetrievedAtUtc = false,
        string? declaredMarket = "NYSE",
        string? declaredTimeZoneId = "America/New_York",
        string? providerRevisionIdentifier = null,
        IEnumerable<DateOnly>? exceptionalCalendarClosures = null)
    {
        return new HistoricalDatasetImportSpecification(
            "dataset-test",
            Instrument,
            sourceIdentifier,
            "csv",
            "1",
            sourceFilename,
            declaredMarket,
            declaredTimeZoneId,
            priceAdjustmentPolicy,
            HistoricalVolumeAdjustmentPolicy.Raw,
            providerRevisionIdentifier,
            providerAdjustmentMethodology: null,
            providerVolumeAdjustmentMethodology: null,
            omitSourceRetrievedAtUtc
                ? null
                : sourceRetrievedAtUtc ?? new DateTimeOffset(2024, 1, 11, 12, 0, 0, TimeSpan.Zero),
            availabilityPolicy,
            HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
            HistoricalImportCalendarResolver.UsEquityCalendarVersion,
            missingSessionPolicy,
            duplicateSessionPolicy,
            invalidRowPolicy,
            importAdjustedCloseColumn,
            importAvailabilityColumn,
            importProviderRevisionColumn,
            closeEqualsAdjustedCloseDeclared,
            exceptionalCalendarClosures);
    }

    private static string Csv(params string[] rows) => Header + "\n" + string.Join('\n', rows);
}

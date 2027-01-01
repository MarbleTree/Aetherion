using System.Text;
using Aetherion.Application.HistoricalData;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.MarketData.Calendars;
using Aetherion.MarketData.Historical;

namespace Aetherion.IntegrationTests;

public sealed class HistoricalDatasetImportTypedWorkflowTests
{
    [Fact]
    public async Task TypedConfigurationUsesSharedImporterAndPersistsVerifiedDiscoverablePackage()
    {
        var root = Path.Combine(Path.GetTempPath(), "Aetherion.IntegrationTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var sourcePath = Path.Combine(root, "synthetic.csv");
            var storageRoot = Path.Combine(root, "storage");
            await File.WriteAllTextAsync(
                sourcePath,
                "Date,Open,High,Low,Close,AdjustedClose,Volume\n" +
                "2023-01-03,100,101,99,100,98,1000\n" +
                "2023-01-05,102,103,101,102,100,1000\n",
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var specification = new HistoricalDatasetImportSpecification(
                "typed-workflow-test",
                new Instrument("US:NYSE:DEMO", "DEMO", "NYSE", "USD", AssetType.Equity),
                "synthetic-test-source",
                "csv",
                "1",
                Path.GetFileName(sourcePath),
                "NYSE",
                "America/New_York",
                PriceAdjustmentPolicy.SplitAdjusted,
                HistoricalVolumeAdjustmentPolicy.Raw,
                providerRevisionIdentifier: null,
                providerAdjustmentMethodology: null,
                providerVolumeAdjustmentMethodology: null,
                sourceRetrievedAtUtc: null,
                HistoricalAvailabilityPolicy.UnknownHistoricalAvailability,
                HistoricalImportCalendarResolver.UsEquityCalendarIdentifier,
                HistoricalImportCalendarResolver.UsEquityCalendarVersion,
                HistoricalMissingSessionPolicy.RejectImport,
                HistoricalDuplicateSessionPolicy.RejectImport,
                HistoricalInvalidRowPolicy.RejectImport,
                importAdjustedCloseColumn: true,
                importAvailabilityColumn: false,
                importProviderRevisionColumn: false,
                closeEqualsAdjustedCloseDeclared: false,
                exceptionalCalendarClosures: [new DateOnly(2023, 1, 4)]);
            var configuration = new HistoricalDatasetImportConfiguration(
                sourcePath,
                storageRoot,
                specification,
                HistoricalImportCalendarResolver.Resolve(specification));

            var workflow = new HistoricalDatasetImportWorkflow();
            var outcome = await workflow.ImportAsync(configuration, CancellationToken.None);

            Assert.True(outcome.StoredImport.Result.Succeeded, string.Join(Environment.NewLine, outcome.StoredImport.Result.QualityReport.Diagnostics));
            Assert.Equal(2, outcome.StoredImport.Result.Observations.Length);
            Assert.False(string.IsNullOrWhiteSpace(outcome.StoredImport.ImportId));

            var store = new HistoricalDatasetArtifactStore(storageRoot);
            var listed = await store.ListAsync(CancellationToken.None);
            var catalogEntry = Assert.Single(listed);
            Assert.Equal(outcome.StoredImport.ImportId, catalogEntry.ImportId);
            var retrieved = await store.GetAsync(outcome.StoredImport.ImportId, CancellationToken.None);
            Assert.Equal(outcome.StoredImport.ImportId, retrieved.ImportId);
            Assert.Equal(outcome.StoredImport.Result.ResearchFingerprint, retrieved.Result.ResearchFingerprint);
            Assert.Equal(outcome.StoredImport.Result.SourceSha256, retrieved.Result.SourceSha256);
            Assert.Equal(new DateOnly(2023, 1, 4), Assert.Single(retrieved.Result.Specification.ExceptionalCalendarClosures));

            var conflictingConfiguration = configuration with
            {
                Calendar = new UsEquityTradingCalendar("NYSE", [new DateOnly(2023, 1, 6)]),
            };
            await Assert.ThrowsAsync<ArgumentException>(
                () => workflow.ImportAsync(conflictingConfiguration, CancellationToken.None));
            Assert.Single(await store.ListAsync(CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}

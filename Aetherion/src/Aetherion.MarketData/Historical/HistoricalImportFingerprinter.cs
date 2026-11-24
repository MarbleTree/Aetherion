using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Aetherion.MarketData.Historical;

public static class HistoricalImportFingerprinter
{
    public static HistoricalImportFingerprint Compute(
        HistoricalDatasetImportSpecification specification,
        string sourceSha256)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceSha256);
        if (sourceSha256.Length != 64 || sourceSha256.Any(character => !IsLowerHex(character)))
        {
            throw new ArgumentException("Source checksum must be lowercase SHA-256 hexadecimal.", nameof(sourceSha256));
        }

        StringBuilder canonical = new();
        canonical.Append("{\"fingerprintSchema\":");
        AppendString(canonical, HistoricalImportFingerprint.SchemaIdentifier);
        canonical.Append(",\"normalizationAlgorithmId\":");
        AppendString(canonical, CsvHistoricalMarketDataImporter.NormalizationAlgorithmIdentifier);
        canonical.Append(",\"importSchemaVersion\":");
        canonical.Append(specification.ImportSchemaVersion.ToString(CultureInfo.InvariantCulture));
        canonical.Append(",\"sourceSha256\":");
        AppendString(canonical, sourceSha256);
        canonical.Append(",\"datasetIdentifier\":");
        AppendString(canonical, specification.DatasetIdentifier);
        canonical.Append(",\"instrument\":{");
        canonical.Append("\"instrumentId\":");
        AppendString(canonical, specification.Instrument.InstrumentId);
        canonical.Append(",\"symbol\":");
        AppendString(canonical, specification.Instrument.Symbol);
        canonical.Append(",\"exchange\":");
        AppendString(canonical, specification.Instrument.Exchange);
        canonical.Append(",\"currency\":");
        AppendString(canonical, specification.Instrument.Currency);
        canonical.Append(",\"assetType\":");
        AppendString(canonical, specification.Instrument.AssetType.ToString());
        canonical.Append("},\"sourceIdentifier\":");
        AppendNullableString(canonical, specification.SourceIdentifier);
        canonical.Append(",\"sourceFormat\":");
        AppendString(canonical, specification.SourceFormat);
        canonical.Append(",\"sourceFormatVersion\":");
        AppendString(canonical, specification.SourceFormatVersion);
        canonical.Append(",\"declaredMarket\":");
        AppendNullableString(canonical, specification.DeclaredMarket);
        canonical.Append(",\"declaredTimeZoneId\":");
        AppendNullableString(canonical, specification.DeclaredTimeZoneId);
        canonical.Append(",\"priceAdjustmentPolicy\":");
        AppendString(canonical, specification.PriceAdjustmentPolicy.ToString());
        canonical.Append(",\"volumeAdjustmentPolicy\":");
        AppendString(canonical, specification.VolumeAdjustmentPolicy.ToString());
        canonical.Append(",\"providerRevisionIdentifier\":");
        AppendNullableString(canonical, specification.ProviderRevisionIdentifier);
        canonical.Append(",\"providerAdjustmentMethodology\":");
        AppendNullableString(canonical, specification.ProviderAdjustmentMethodology);
        canonical.Append(",\"providerVolumeAdjustmentMethodology\":");
        AppendNullableString(canonical, specification.ProviderVolumeAdjustmentMethodology);
        canonical.Append(",\"availabilityPolicy\":");
        AppendString(canonical, specification.AvailabilityPolicy.ToString());
        canonical.Append(",\"calendarIdentifier\":");
        AppendString(canonical, specification.CalendarIdentifier);
        canonical.Append(",\"calendarVersion\":");
        AppendString(canonical, specification.CalendarVersion);
        canonical.Append(",\"missingSessionPolicy\":");
        AppendString(canonical, specification.MissingSessionPolicy.ToString());
        canonical.Append(",\"duplicateSessionPolicy\":");
        AppendString(canonical, specification.DuplicateSessionPolicy.ToString());
        canonical.Append(",\"invalidRowPolicy\":");
        AppendString(canonical, specification.InvalidRowPolicy.ToString());
        canonical.Append(",\"importAdjustedCloseColumn\":");
        canonical.Append(specification.ImportAdjustedCloseColumn ? "true" : "false");
        canonical.Append(",\"importAvailabilityColumn\":");
        canonical.Append(specification.ImportAvailabilityColumn ? "true" : "false");
        canonical.Append(",\"importProviderRevisionColumn\":");
        canonical.Append(specification.ImportProviderRevisionColumn ? "true" : "false");
        canonical.Append(",\"closeEqualsAdjustedCloseDeclared\":");
        canonical.Append(specification.CloseEqualsAdjustedCloseDeclared ? "true" : "false");
        canonical.Append(",\"exceptionalCalendarClosures\":[");
        for (int index = 0; index < specification.ExceptionalCalendarClosures.Length; index++)
        {
            if (index > 0)
            {
                canonical.Append(',');
            }

            AppendString(canonical, specification.ExceptionalCalendarClosures[index].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        canonical.Append(']');
        canonical.Append('}');

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()));
        string hex = Convert.ToHexString(hash).ToLowerInvariant();
        return new HistoricalImportFingerprint($"{HistoricalImportFingerprint.SchemaIdentifier}:{hex}");
    }

    private static void AppendString(StringBuilder builder, string value) => builder.Append(JsonSerializer.Serialize(value));

    private static void AppendNullableString(StringBuilder builder, string? value)
    {
        if (value is null)
        {
            builder.Append("null");
        }
        else
        {
            AppendString(builder, value);
        }
    }

    private static bool IsLowerHex(char character) => character is >= '0' and <= '9' or >= 'a' and <= 'f';
}

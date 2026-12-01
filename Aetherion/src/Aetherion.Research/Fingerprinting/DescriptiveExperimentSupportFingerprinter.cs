using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Contracts;

namespace Aetherion.Research.Fingerprinting;

public static class DescriptiveExperimentSupportFingerprinter
{
    public const string FittingSupportSchemaIdentifier = "aetherion.a2.fitting-support.v1";
    public const string WarmupSupportSchemaIdentifier = "aetherion.a2.warmup-support.v1";

    public static string CalculateFittingSupportIdentity(ObservationDomainSeries series, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(series);
        ObservationDomainSeriesMetadata metadata = series.Metadata;
        StringBuilder builder = new();
        builder.Append("{\"canonicalization\":\"a2-json-v1\",\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, FittingSupportSchemaIdentifier);
        builder.Append(",\"schemaVersion\":1,\"importId\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, metadata.HistoricalImportId);
        AppendString(builder, "importFingerprint", metadata.HistoricalImportFingerprint);
        AppendString(builder, "sourceChecksum", metadata.SourceSha256);
        AppendString(builder, "instrumentId", metadata.Instrument.InstrumentId);
        AppendString(builder, "symbol", metadata.Instrument.Symbol);
        AppendString(builder, "exchange", metadata.Instrument.Exchange);
        AppendString(builder, "currency", metadata.Currency);
        AppendString(builder, "assetType", metadata.Instrument.AssetType.ToString());
        AppendString(builder, "priceBasis", metadata.PriceBasis);
        AppendString(builder, "sourceIdentifier", metadata.SourceIdentifier);
        AppendNullableString(builder, "datasetIdentifier", metadata.DatasetIdentifier);
        AppendNullableString(builder, "providerRevisionIdentifier", metadata.ProviderRevisionIdentifier);
        AppendNullableString(builder, "sourceRetrievedAtUtc", metadata.SourceRetrievedAtUtc.HasValue
            ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.SourceRetrievedAtUtc.Value)
            : null);
        AppendString(builder, "availabilityPolicy", metadata.AvailabilityPolicyIdentifier);
        AppendString(builder, "priceAdjustmentPolicy", metadata.PriceAdjustmentPolicy.ToString());
        AppendNullableString(builder, "providerAdjustmentMethodology", metadata.ProviderAdjustmentMethodology);
        AppendBoolean(builder, "historicalEvidenceIndependentlyVerified", metadata.HistoricalEvidenceIndependentlyVerified);
        AppendString(builder, "admissionMode", metadata.AdmissionMode.ToString());
        AppendString(builder, "gapPolicy", metadata.GapPolicy.ToString());
        AppendString(builder, "calendarIdentifier", metadata.CalendarIdentifier);
        AppendString(builder, "calendarVersion", metadata.CalendarVersion);
        builder.Append(",\"exceptionalClosures\":[");
        for (int closureIndex = 0; closureIndex < metadata.ExceptionalCalendarClosures.Length; closureIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (closureIndex > 0) builder.Append(',');
            CanonicalJsonEncoding.AppendStringLiteral(builder, metadata.ExceptionalCalendarClosures[closureIndex].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        builder.Append(']');
        AppendString(builder, "origin", metadata.OriginSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AppendNullableString(builder, "cutoffUtc", metadata.InformationCutoffUtc.HasValue
            ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.InformationCutoffUtc.Value)
            : null);
        builder.Append(",\"fitting\":[");
        for (int index = 0; index < series.FittingValues.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) builder.Append(',');
            ObservationCoordinateMapping mapping = series.FittingMappings[index];
            builder.Append('{');
            AppendNumber(builder, "coordinate", mapping.NumericalCoordinate, comma: false);
            AppendNumber(builder, "sourceRow", mapping.SourceRowNumber);
            AppendString(builder, "date", mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            AppendRawNumber(builder, "value", CanonicalJsonEncoding.NormalizeDecimal(series.FittingValues[index]));
            AppendNullableString(builder, "availableAtUtc", mapping.DataAvailableAtUtc.HasValue
                ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value)
                : null);
            AppendNullableString(builder, "providerRevision", mapping.ProviderRevisionIdentifier);
            AppendString(builder, "availabilityEvidence", mapping.AvailabilityEvidence.ToString());
            builder.Append('}');
        }

        builder.Append("],\"prospectiveTargets\":[");
        for (int index = 0; index < series.ProspectiveTargets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) builder.Append(',');
            ObservationDomainTarget target = series.ProspectiveTargets[index];
            builder.Append('{');
            AppendNumber(builder, "horizon", target.Horizon, comma: false);
            AppendNumber(builder, "coordinate", target.NumericalCoordinate);
            AppendString(builder, "date", target.TargetSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            builder.Append('}');
        }

        builder.Append("]}");
        return FittingSupportSchemaIdentifier + ":" + Hash(builder);
    }

    public static string CalculateWarmupSupportIdentity(ObservationDomainSeries series, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(series);
        StringBuilder builder = new();
        builder.Append("{\"canonicalization\":\"a2-json-v1\",\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, WarmupSupportSchemaIdentifier);
        builder.Append(",\"schemaVersion\":1,\"fittingSupportIdentity\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, CalculateFittingSupportIdentity(series, cancellationToken));
        builder.Append(",\"warmup\":[");
        for (int index = 0; index < series.WarmupValues.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) builder.Append(',');
            ObservationCoordinateMapping mapping = series.WarmupMappings[index];
            builder.Append('{');
            AppendNumber(builder, "coordinate", mapping.NumericalCoordinate, comma: false);
            AppendNumber(builder, "sourceRow", mapping.SourceRowNumber);
            AppendString(builder, "date", mapping.OriginalSessionDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            AppendRawNumber(builder, "value", CanonicalJsonEncoding.NormalizeDecimal(series.WarmupValues[index]));
            AppendNullableString(builder, "availableAtUtc", mapping.DataAvailableAtUtc.HasValue
                ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value)
                : null);
            AppendNullableString(builder, "providerRevision", mapping.ProviderRevisionIdentifier);
            AppendString(builder, "availabilityEvidence", mapping.AvailabilityEvidence.ToString());
            builder.Append('}');
        }

        builder.Append("]}");
        return WarmupSupportSchemaIdentifier + ":" + Hash(builder);
    }

    private static string Hash(StringBuilder builder) => Convert.ToHexStringLower(SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(builder.ToString())));

    private static void AppendString(StringBuilder builder, string name, string value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':');
        CanonicalJsonEncoding.AppendStringLiteral(builder, value);
    }

    private static void AppendNullableString(StringBuilder builder, string name, string? value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':');
        if (value is null) builder.Append("null"); else CanonicalJsonEncoding.AppendStringLiteral(builder, value);
    }

    private static void AppendBoolean(StringBuilder builder, string name, bool value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(value ? ":true" : ":false");
    }

    private static void AppendNumber(StringBuilder builder, string name, int value, bool comma = true)
    {
        if (comma) builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void AppendRawNumber(StringBuilder builder, string name, string value)
    {
        builder.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(builder, name);
        builder.Append(':').Append(value);
    }
}
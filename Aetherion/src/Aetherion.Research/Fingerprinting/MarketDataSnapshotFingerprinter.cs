using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;

namespace Aetherion.Research.Fingerprinting;

public static class MarketDataSnapshotFingerprinter
{
    private const string SessionDateFormat = "yyyy-MM-dd";

    public static SnapshotContentFingerprint Compute(MarketDataSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        StringBuilder canonical = new();
        canonical.Append("{\"fingerprintSchema\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, SnapshotContentFingerprint.SchemaIdentifier);
        canonical.Append(",\"instrumentId\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, snapshot.Instrument.InstrumentId);
        canonical.Append(",\"datasetVersion\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, snapshot.DatasetVersion);
        canonical.Append(",\"bars\":[");

        for (int index = 0; index < snapshot.Bars.Length; index++)
        {
            if (index > 0)
            {
                canonical.Append(',');
            }

            AppendBar(canonical, snapshot.Bars[index], snapshot.Provenance);
        }

        canonical.Append("]}");
        byte[] hash = SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(canonical.ToString()));
        string hex = Convert.ToHexString(hash).ToLowerInvariant();
        return new SnapshotContentFingerprint($"{SnapshotContentFingerprint.SchemaIdentifier}:{hex}");
    }

    private static void AppendBar(StringBuilder builder, MarketBar bar, MarketDataProvenance snapshotProvenance)
    {
        MarketDataProvenance provenance = bar.Provenance ?? snapshotProvenance;
        builder.Append("{\"sessionDate\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, bar.SessionDate.ToString(SessionDateFormat, CultureInfo.InvariantCulture));
        builder.Append(",\"open\":");
        builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.Open));
        builder.Append(",\"high\":");
        builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.High));
        builder.Append(",\"low\":");
        builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.Low));
        builder.Append(",\"close\":");
        builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.Close));
        builder.Append(",\"adjustedClose\":");
        if (bar.AdjustedClose.HasValue)
        {
            builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.AdjustedClose.Value));
        }
        else
        {
            builder.Append("null");
        }

        builder.Append(",\"volume\":");
        builder.Append(CanonicalJsonEncoding.NormalizeDecimal(bar.Volume));
        builder.Append(",\"adjustmentPolicy\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, GetAdjustmentPolicyIdentifier(bar.AdjustmentPolicy));
        builder.Append(",\"sourceId\":");
        CanonicalJsonEncoding.AppendStringLiteral(builder, provenance.SourceId);
        builder.Append(",\"datasetId\":");
        AppendNullableString(builder, provenance.DatasetId);
        builder.Append(",\"providerRevisionId\":");
        AppendNullableString(builder, provenance.ProviderRevisionId);
        builder.Append(",\"dataAvailableAtUtc\":");
        if (provenance.DataAvailableAtUtc.HasValue)
        {
            CanonicalJsonEncoding.AppendStringLiteral(builder, CanonicalJsonEncoding.FormatUtcTimestamp(provenance.DataAvailableAtUtc.Value));
        }
        else
        {
            builder.Append("null");
        }

        builder.Append(",\"providerAdjustmentDescription\":");
        AppendNullableString(builder, provenance.ProviderAdjustmentDescription);
        builder.Append('}');
    }

    private static void AppendNullableString(StringBuilder builder, string? value)
    {
        if (value is null)
        {
            builder.Append("null");
        }
        else
        {
            CanonicalJsonEncoding.AppendStringLiteral(builder, value);
        }
    }

    private static string GetAdjustmentPolicyIdentifier(PriceAdjustmentPolicy policy) => policy switch
    {
        PriceAdjustmentPolicy.Unknown => "unknown",
        PriceAdjustmentPolicy.Raw => "raw",
        PriceAdjustmentPolicy.SplitAdjusted => "splitAdjusted",
        PriceAdjustmentPolicy.DividendAdjusted => "dividendAdjusted",
        PriceAdjustmentPolicy.TotalReturnAdjusted => "totalReturnAdjusted",
        PriceAdjustmentPolicy.ProviderDefined => "providerDefined",
        _ => throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unsupported adjustment policy.")
    };
}
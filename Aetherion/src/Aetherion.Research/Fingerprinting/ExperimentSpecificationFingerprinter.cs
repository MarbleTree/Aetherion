using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Fingerprinting;

public static class ExperimentSpecificationFingerprinter
{
    public static ExperimentSpecificationFingerprint Compute(ExperimentSpecification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);
        StringBuilder canonical = new();
        canonical.Append("{\"fingerprintSchema\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, ExperimentSpecificationFingerprint.SchemaIdentifier);
        canonical.Append(",\"specificationSchemaVersion\":");
        canonical.Append(specification.SchemaVersion.ToString(CultureInfo.InvariantCulture));
        canonical.Append(",\"configurationSchemaVersion\":");
        canonical.Append(specification.ConfigurationSchemaVersion.ToString(CultureInfo.InvariantCulture));
        canonical.Append(",\"instrumentId\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, specification.InstrumentId);
        canonical.Append(",\"snapshotContentFingerprint\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, specification.SnapshotContentFingerprint.Value);
        canonical.Append(",\"forecastHorizons\":[");
        for (int index = 0; index < specification.ForecastHorizons.Length; index++)
        {
            if (index > 0)
            {
                canonical.Append(',');
            }

            canonical.Append(specification.ForecastHorizons[index].TradingDays.ToString(CultureInfo.InvariantCulture));
        }

        canonical.Append("],\"modelIdentifier\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, specification.ModelIdentifier);
        canonical.Append(",\"modelVersion\":");
        CanonicalJsonEncoding.AppendStringLiteral(canonical, specification.ModelVersion);
        canonical.Append(",\"modelConfiguration\":");
        canonical.Append(specification.ModelConfiguration.CanonicalJson);
        canonical.Append(",\"evaluationConfiguration\":");
        canonical.Append(specification.EvaluationConfiguration.CanonicalJson);
        canonical.Append(",\"randomSeed\":");
        canonical.Append(specification.RandomSeed?.ToString(CultureInfo.InvariantCulture) ?? "null");
        canonical.Append('}');

        byte[] hash = SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(canonical.ToString()));
        string hex = Convert.ToHexString(hash).ToLowerInvariant();
        return new ExperimentSpecificationFingerprint($"{ExperimentSpecificationFingerprint.SchemaIdentifier}:{hex}");
    }
}
using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Aetherion.Analysis.Contracts;
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Research.Fingerprinting;

public static class WindowSensitivityIdentity
{
    private const int MaximumCanonicalJsonDiagnosticBytes = 131_072;

    public const string CombinedConfigurationSchemaIdentifier = "aetherion.a2.window-sensitivity-configuration.v1";
    public const string FittingSupportSchemaIdentifier = "aetherion.a2.window-fitting-support.v1";
    public const string WarmupSupportSchemaIdentifier = "aetherion.a2.window-warmup-support.v1";
    public const string ExpectedSupportSchemaIdentifier = "aetherion.a2.window-common-support.v1";
    public const string SourceEndpointSchemaIdentifier = "aetherion.a2.window-source-endpoint.v1";
    public const string SourceStencilSchemaIdentifier = "aetherion.a2.window-source-stencil.v1";
    public const string PopulationSchemaIdentifier = "aetherion.a2.window-sensitivity-population.v1";
    public const string PreflightSchemaIdentifier = "aetherion.a2.window-sensitivity-preflight.v1";

    public static string CalculateCombinedConfigurationIdentity(WindowSensitivityConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, CombinedConfigurationSchemaIdentifier);
        json.Append(",\"matrix\":\"aetherion.a2.window-sensitivity-matrix.v1\",\"window\":{");
        AppendString(json, "id", configuration.WindowIdentifier, false);
        AppendString(json, "policy", configuration.Window.Policy.ToString());
        if (configuration.Window.FittingCount.HasValue) AppendNumber(json, "fittingCount", configuration.Window.FittingCount.Value);
        else AppendNull(json, "fittingCount");
        json.Append("},\"transformation\":{");
        AppendString(json, "id", configuration.ExperimentIdentifier, false);
        AppendString(json, "configurationIdentity", configuration.Transformation.ConfigurationIdentity);
        json.Append("}}");
        return Hash(CombinedConfigurationSchemaIdentifier, json);
    }

    public static string CalculateSpecificationIdentity(WindowSensitivitySpecification specification) =>
        Hash(WindowSensitivitySpecification.SchemaIdentifier, BuildSpecificationCanonicalJson(specification));

    internal static string TraceSpecificationCanonicalJson(WindowSensitivitySpecification specification) =>
        GetBoundedCanonicalJson(BuildSpecificationCanonicalJson(specification), MaximumCanonicalJsonDiagnosticBytes);

    private static StringBuilder BuildSpecificationCanonicalJson(WindowSensitivitySpecification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);
        StringBuilder json = new();
        json.Append("{\"canonicalization\":\"a2-json-v1\",\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, WindowSensitivitySpecification.SchemaIdentifier);
        json.Append(",\"schemaVersion\":1,\"source\":{");
        DescriptiveExperimentSourceReference source = specification.Source;
        AppendString(json, "importId", source.HistoricalImportId, false);
        AppendString(json, "contentFingerprint", source.ContentFingerprint);
        AppendString(json, "sourceChecksum", source.SourceChecksumSha256);
        AppendString(json, "instrumentId", source.Instrument.InstrumentId);
        AppendString(json, "symbol", source.Instrument.Symbol);
        AppendString(json, "exchange", source.Instrument.Exchange);
        AppendString(json, "currency", source.Instrument.Currency);
        AppendString(json, "assetType", source.Instrument.AssetType.ToString());
        AppendString(json, "sourceIdentifier", source.SourceIdentifier);
        AppendString(json, "datasetIdentifier", source.DatasetIdentifier);
        AppendString(json, "priceBasis", source.PriceBasisIdentifier);
        AppendString(json, "adjustmentPolicy", source.PriceAdjustmentPolicy.ToString());
        AppendNullableString(json, "adjustmentMethodology", source.AdjustmentMethodology);
        AppendString(json, "availabilityPolicy", source.AvailabilityPolicyIdentifier);
        AppendBoolean(json, "historicalEvidenceIndependentlyVerified", source.HistoricalEvidenceIndependentlyVerified);
        AppendNullableString(json, "sourceRevision", source.SourceRevisionIdentifier);
        AppendNullableString(json, "sourceRetrievedAtUtc", source.SourceRetrievedAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(source.SourceRetrievedAtUtc.Value) : null);
        json.Append("},\"admission\":{");
        AppendString(json, "mode", specification.AdmissionMode.ToString(), false);
        AppendString(json, "cutoffPolicy", specification.OriginCutoffPolicyIdentifier);
        AppendString(json, "gapPolicy", specification.MissingSessionPolicy.ToString());
        AppendBoolean(json, "acceptQualityWarnings", specification.AcceptQualityWarnings);
        AppendString(json, "calendarIdentifier", specification.CalendarIdentifier);
        AppendString(json, "calendarVersion", specification.CalendarVersion);
        json.Append(",\"exceptionalClosures\":[");
        AppendDates(json, specification.ExceptionalCalendarClosures);
        json.Append("]},\"schedulePolicy\":{");
        WindowSensitivityOriginScheduleRequest schedule = specification.OriginSchedule;
        AppendString(json, "startInclusive", FormatDate(schedule.StartDateInclusive), false);
        AppendString(json, "endInclusive", FormatDate(schedule.EndDateInclusive));
        AppendNumber(json, "scheduledSessionStride", schedule.ScheduledSessionStride);
        AppendString(json, "sourceHistoryEndInclusive", FormatDate(schedule.SourceHistoryEndInclusive));
        AppendBoolean(json, "includeTerminalScheduledOrigin", schedule.IncludeTerminalScheduledOrigin);
        json.Append("},\"resolvedCandidates\":[");
        for (int index = 0; index < specification.CandidateSchedule.Length; index++)
        {
            if (index > 0) json.Append(',');
            WindowSensitivityScheduledOrigin origin = specification.CandidateSchedule[index];
            json.Append('{');
            AppendNumber(json, "ordinal", origin.ScheduleOrdinal, false);
            AppendString(json, "sessionDate", FormatDate(origin.SessionDate));
            json.Append('}');
        }
        json.Append("],\"configurationMatrix\":[");
        for (int index = 0; index < WindowSensitivityConfiguration.FixedMatrix.Length; index++)
        {
            if (index > 0) json.Append(',');
            WindowSensitivityConfiguration configuration = WindowSensitivityConfiguration.FixedMatrix[index];
            json.Append('{');
            AppendString(json, "window", configuration.WindowIdentifier, false);
            AppendString(json, "id", configuration.ExperimentIdentifier);
            AppendString(json, "combinedIdentity", configuration.CombinedConfigurationIdentity);
            AppendString(json, "transformationIdentity", configuration.TransformationIdentity);
            AppendNumber(json, "rollingWarmup", configuration.RequiredRollingWarmup);
            AppendNumber(json, "expandingOmittedPrefix", configuration.ExpectedExpandingOmittedPrefix);
            json.Append('}');
        }
        json.Append("],\"admissionRules\":{\"expandingExperimentalMinimum\":256,\"rollingCountsAreExact\":true,\"expandingHistoryIsNotCropped\":true},\"inventories\":{");
        json.Append("\"metrics\":[");
        AppendStrings(json, [
            "aetherion.descriptive.signal.observation-count.v1",
            "aetherion.descriptive.signal.minimum.v1",
            "aetherion.descriptive.signal.maximum.v1",
            "aetherion.descriptive.signal.mean.v1",
            "aetherion.descriptive.signal.standard-deviation.population.v1",
            "aetherion.descriptive.signal.net-change.v1",
            "aetherion.descriptive.signal.first-difference.v1",
            "aetherion.descriptive.signal.second-difference.v1",
            "aetherion.descriptive.signal.mean-absolute-first-difference.v1",
            "aetherion.descriptive.signal.mean-absolute-second-difference.v1",
            "aetherion.descriptive.signal.rms-first-difference.v1",
            "aetherion.descriptive.signal.rms-second-difference.v1",
            "aetherion.descriptive.residual.mean.v1",
            "aetherion.descriptive.residual.mean-absolute.v1",
            "aetherion.descriptive.residual.rms.v1",
            "aetherion.descriptive.residual.maximum-absolute.v1",
            "aetherion.descriptive.comparison.roughness-ratio.v1",
            "aetherion.descriptive.comparison.roughness-reduction.v1",
            "aetherion.descriptive.comparison.net-change-difference.v1",
            "aetherion.descriptive.comparison.first-difference-direction-agreement.v1",
            "aetherion.descriptive.window-sensitivity.full-window.signed-difference.v1",
            "aetherion.descriptive.window-sensitivity.common-coordinate.signed-difference.v1",
        ]);
        json.Append("],\"comparisonFamilies\":[\"C01\",\"C02\",\"C03\"],\"populationKeys\":[");
        AppendStrings(json, WindowSensitivityPopulationKeys.FixedKeys);
        json.Append("],\"supportDomains\":[\"levels\",\"endpoint-aligned-residuals\",\"first-differences\",\"second-differences\"],\"supportMatching\":\"verified-source-endpoint-and-ordered-stencil-identity-v1\"},\"numericContext\":{");
        DescriptiveExperimentNumericSettings numeric = specification.NumericSettings;
        AppendNullableNumber(json, "seed", numeric.RandomSeed, false);
        AppendRawNumber(json, "absoluteTolerance", numeric.AbsoluteTolerance.ToString("R", CultureInfo.InvariantCulture));
        AppendRawNumber(json, "relativeTolerance", numeric.RelativeTolerance.ToString("R", CultureInfo.InvariantCulture));
        AppendString(json, "missingValuePolicy", numeric.MissingValuePolicyIdentifier);
        AppendString(json, "infiniteValuePolicy", numeric.InfiniteValuePolicyIdentifier);
        json.Append("},\"executionPolicy\":{\"identifier\":\"aetherion.a2.window-sensitivity-deterministic-execution.v1\",\"candidateOrder\":\"scheduled-date-then-scheduled-ordinal\",\"cellOrder\":\"window-major-then-transformation-major\",\"parallelism\":1,\"operationBudget\":{");
        AppendNumber(json, "maximumWorkUnits", numeric.MaximumWorkUnits, false);
        AppendNumber(json, "maximumMemoryBytes", numeric.MaximumMemoryBytes);
        AppendNumber(json, "maximumExecutionMilliseconds", numeric.MaximumExecutionMilliseconds);
        json.Append("},\"diagnosticReferenceLimit\":");
        json.Append(specification.ResourcePolicy.MaximumDiagnosticReferenceOccurrences.ToString(CultureInfo.InvariantCulture));
        json.Append(",\"warningReferenceLimit\":");
        json.Append(specification.ResourcePolicy.MaximumWarningReferenceOccurrences.ToString(CultureInfo.InvariantCulture));
        json.Append("},\"dependency\":{");
        AppendString(json, "sourceCommit", specification.NumericalDependency.SourceCommit, false);
        AppendString(json, "corePackage", specification.NumericalDependency.CorePackageIdentity);
        AppendString(json, "signalProcessingPackage", specification.NumericalDependency.SignalProcessingPackageIdentity);
        json.Append("},\"resources\":{");
        AppendResourcePolicy(json, specification.ResourcePolicy);
        json.Append("}}");
        return json;
    }

    public static string CalculateFittingSupportIdentity(
        WindowSensitivityWindowDefinition window,
        ObservationDomainSeries series,
        CancellationToken cancellationToken = default) =>
        Hash(FittingSupportSchemaIdentifier, BuildFittingSupportCanonicalJson(window, series, cancellationToken));

    internal static string TraceFittingSupportCanonicalJson(
        WindowSensitivityWindowDefinition window,
        ObservationDomainSeries series,
        CancellationToken cancellationToken = default) =>
        GetBoundedCanonicalJson(BuildFittingSupportCanonicalJson(window, series, cancellationToken), 65_536);

    private static StringBuilder BuildFittingSupportCanonicalJson(
        WindowSensitivityWindowDefinition window,
        ObservationDomainSeries series,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(series);
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, FittingSupportSchemaIdentifier);
        json.Append(",\"window\":{");
        AppendString(json, "id", window.Identifier, false);
        AppendString(json, "policy", window.Policy.ToString());
        AppendNullableNumber(json, "requestedCount", window.FittingCount, true);
        json.Append("},\"metadata\":{");
        ObservationDomainSeriesMetadata metadata = series.Metadata;
        AppendString(json, "importId", metadata.HistoricalImportId, false);
        AppendString(json, "importFingerprint", metadata.HistoricalImportFingerprint);
        AppendString(json, "sourceChecksum", metadata.SourceSha256);
        AppendString(json, "sourceIdentifier", metadata.SourceIdentifier);
        AppendNullableString(json, "datasetIdentifier", metadata.DatasetIdentifier);
        AppendNullableString(json, "providerRevisionIdentifier", metadata.ProviderRevisionIdentifier);
        AppendNullableString(json, "sourceRetrievedAtUtc", metadata.SourceRetrievedAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.SourceRetrievedAtUtc.Value) : null);
        AppendString(json, "instrumentId", metadata.Instrument.InstrumentId);
        AppendString(json, "symbol", metadata.Instrument.Symbol);
        AppendString(json, "exchange", metadata.Instrument.Exchange);
        AppendString(json, "currency", metadata.Currency);
        AppendString(json, "assetType", metadata.Instrument.AssetType.ToString());
        AppendString(json, "priceBasis", metadata.PriceBasis);
        AppendString(json, "adjustmentPolicy", metadata.PriceAdjustmentPolicy.ToString());
        AppendNullableString(json, "adjustmentMethodology", metadata.ProviderAdjustmentMethodology);
        AppendString(json, "availabilityPolicy", metadata.AvailabilityPolicyIdentifier);
        AppendNullableString(json, "declaredMarket", metadata.DeclaredMarket);
        AppendNullableString(json, "declaredTimeZoneId", metadata.DeclaredTimeZoneId);
        AppendBoolean(json, "historicalEvidenceIndependentlyVerified", metadata.HistoricalEvidenceIndependentlyVerified);
        AppendString(json, "calendarIdentifier", metadata.CalendarIdentifier);
        AppendString(json, "calendarVersion", metadata.CalendarVersion);
        json.Append(",\"exceptionalClosures\":[");
        AppendDates(json, metadata.ExceptionalCalendarClosures);
        json.Append(']');
        AppendString(json, "admissionMode", metadata.AdmissionMode.ToString());
        AppendString(json, "gapPolicy", metadata.GapPolicy.ToString());
        AppendString(json, "origin", FormatDate(metadata.OriginSession));
        AppendNullableString(json, "cutoffUtc", metadata.InformationCutoffUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.InformationCutoffUtc.Value) : null);
        AppendNumber(json, "fittingCount", metadata.EffectiveFittingObservationCount);
        AppendString(json, "fittingStart", FormatDate(metadata.FittingStartSession));
        json.Append("},\"fitting\":[");
        for (int index = 0; index < series.FittingValues.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) json.Append(',');
            AppendMapping(json, series.FittingMappings[index], series.FittingValues[index]);
        }
        json.Append("],\"targets\":[");
        for (int index = 0; index < series.ProspectiveTargets.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) json.Append(',');
            ObservationDomainTarget target = series.ProspectiveTargets[index];
            json.Append('{');
            AppendNumber(json, "horizon", target.Horizon, false);
            AppendNumber(json, "coordinate", target.NumericalCoordinate);
            AppendString(json, "date", FormatDate(target.TargetSession));
            json.Append('}');
        }
        json.Append("]}");
        return json;
    }

    public static string CalculateWarmupSupportIdentity(
        string fittingSupportIdentity,
        ImmutableArray<decimal> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        CancellationToken cancellationToken = default) =>
        Hash(WarmupSupportSchemaIdentifier, BuildWarmupSupportCanonicalJson(fittingSupportIdentity, values, mappings, cancellationToken));

    internal static string TraceWarmupSupportCanonicalJson(
        string fittingSupportIdentity,
        ImmutableArray<decimal> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        CancellationToken cancellationToken = default) =>
        GetBoundedCanonicalJson(BuildWarmupSupportCanonicalJson(fittingSupportIdentity, values, mappings, cancellationToken), MaximumCanonicalJsonDiagnosticBytes);

    private static StringBuilder BuildWarmupSupportCanonicalJson(
        string fittingSupportIdentity,
        ImmutableArray<decimal> values,
        ImmutableArray<ObservationCoordinateMapping> mappings,
        CancellationToken cancellationToken)
    {
        if (values.IsDefault || mappings.IsDefault || values.Length != mappings.Length)
        {
            throw new ArgumentException("Warm-up values and mappings must be initialized and have equal lengths.");
        }
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, WarmupSupportSchemaIdentifier);
        json.Append(",\"fittingSupportIdentity\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, fittingSupportIdentity);
        json.Append(",\"warmup\":[");
        for (int index = 0; index < values.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (index > 0) json.Append(',');
            AppendMapping(json, mappings[index], values[index]);
        }
        json.Append("]}");
        return json;
    }

    public static string CalculateExpectedSupportIdentity(string canonicalSupportJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalSupportJson);
        return Hash(ExpectedSupportSchemaIdentifier, new StringBuilder(canonicalSupportJson));
    }

    public static string CalculateExpectedSupportIdentity(
        string supportKey,
        WindowExpectedSupportRole role,
        WindowSupportDomain domain,
        ImmutableArray<int> configurationIndexes,
        WindowExpectedSupportState state,
        string? unavailableReasonCode,
        ImmutableArray<WindowExpectedSupportPoint> orderedKeys)
        => Hash(ExpectedSupportSchemaIdentifier, BuildExpectedSupportCanonicalJson(supportKey, role, domain, configurationIndexes, state, unavailableReasonCode, orderedKeys));

    internal static string TraceExpectedSupportCanonicalJson(
        string supportKey,
        WindowExpectedSupportRole role,
        WindowSupportDomain domain,
        ImmutableArray<int> configurationIndexes,
        WindowExpectedSupportState state,
        string? unavailableReasonCode,
        ImmutableArray<WindowExpectedSupportPoint> orderedKeys) =>
        GetBoundedCanonicalJson(BuildExpectedSupportCanonicalJson(supportKey, role, domain, configurationIndexes, state, unavailableReasonCode, orderedKeys), MaximumCanonicalJsonDiagnosticBytes);

    private static StringBuilder BuildExpectedSupportCanonicalJson(
        string supportKey,
        WindowExpectedSupportRole role,
        WindowSupportDomain domain,
        ImmutableArray<int> configurationIndexes,
        WindowExpectedSupportState state,
        string? unavailableReasonCode,
        ImmutableArray<WindowExpectedSupportPoint> orderedKeys)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supportKey);
        if (configurationIndexes.IsDefault || orderedKeys.IsDefault) throw new ArgumentException("Support collections must be initialized.");
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, ExpectedSupportSchemaIdentifier);
        json.Append(",\"key\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, supportKey);
        json.Append(",\"role\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, role.ToString());
        json.Append(",\"domain\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, domain.ToString());
        json.Append(",\"configurations\":[");
        for (int index = 0; index < configurationIndexes.Length; index++)
        {
            if (index > 0) json.Append(',');
            json.Append(configurationIndexes[index].ToString(CultureInfo.InvariantCulture));
        }
        json.Append("],\"state\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, state.ToString());
        json.Append(",\"unavailableReason\":");
        if (unavailableReasonCode is null) json.Append("null"); else CanonicalJsonEncoding.AppendStringLiteral(json, unavailableReasonCode);
        json.Append(",\"keys\":[");
        for (int keyIndex = 0; keyIndex < orderedKeys.Length; keyIndex++)
        {
            if (keyIndex > 0) json.Append(',');
            WindowExpectedSupportPoint key = orderedKeys[keyIndex];
            json.Append("{\"key\":");
            CanonicalJsonEncoding.AppendStringLiteral(json, key.AuthoritativeKey);
            json.Append(",\"operands\":[");
            for (int operandIndex = 0; operandIndex < key.OrderedOperands.Length; operandIndex++)
            {
                if (operandIndex > 0) json.Append(',');
                WindowExpectedSupportOperand operand = key.OrderedOperands[operandIndex];
                json.Append('{');
                AppendNumber(json, "configurationIndex", operand.ConfigurationIndex, false);
                AppendNumber(json, "expectedResultSeriesLocalIndex", operand.ExpectedResultSeriesLocalIndex);
                AppendNumber(json, "transformedValueOperandLocalIndex", operand.TransformedValueOperandLocalIndex);
                AppendNumber(json, "fittingRelativeCoordinate", operand.FittingRelativeCoordinate);
                AppendRawNumber(json, "expectedNumericalEvaluationCoordinate", CanonicalJsonEncoding.NormalizeDecimal(operand.ExpectedNumericalEvaluationCoordinate));
                AppendNumber(json, "expectedAvailabilityCoordinate", operand.ExpectedAvailabilityCoordinate);
                AppendMappingEvidence(json, operand.SourceMapping);
                json.Append('}');
            }
            json.Append("]}");
        }
        json.Append("]}");
        return json;
    }

    public static string CalculateSourceEndpointIdentity(ObservationDomainSeriesMetadata metadata, ObservationCoordinateMapping mapping)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(mapping);
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, SourceEndpointSchemaIdentifier);
        AppendString(json, "importId", metadata.HistoricalImportId);
        AppendString(json, "importFingerprint", metadata.HistoricalImportFingerprint);
        AppendString(json, "sourceChecksum", metadata.SourceSha256);
        AppendString(json, "sourceIdentifier", metadata.SourceIdentifier);
        AppendNullableString(json, "datasetIdentifier", metadata.DatasetIdentifier);
        AppendString(json, "instrumentId", metadata.Instrument.InstrumentId);
        AppendString(json, "symbol", metadata.Instrument.Symbol);
        AppendString(json, "exchange", metadata.Instrument.Exchange);
        AppendString(json, "currency", metadata.Instrument.Currency);
        AppendString(json, "assetType", metadata.Instrument.AssetType.ToString());
        AppendString(json, "priceBasis", metadata.PriceBasis);
        AppendString(json, "adjustmentPolicy", metadata.PriceAdjustmentPolicy.ToString());
        AppendNullableString(json, "adjustmentMethodology", metadata.ProviderAdjustmentMethodology);
        AppendString(json, "calendarIdentifier", metadata.CalendarIdentifier);
        AppendString(json, "calendarVersion", metadata.CalendarVersion);
        AppendString(json, "admissionMode", metadata.AdmissionMode.ToString());
        AppendString(json, "gapPolicy", metadata.GapPolicy.ToString());
        AppendNullableString(json, "cutoffUtc", metadata.InformationCutoffUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(metadata.InformationCutoffUtc.Value) : null);
        AppendNumber(json, "sourceRow", mapping.SourceRowNumber);
        AppendString(json, "sessionDate", FormatDate(mapping.OriginalSessionDate));
        AppendNullableString(json, "availableAtUtc", mapping.DataAvailableAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value) : null);
        AppendNullableString(json, "providerRevision", mapping.ProviderRevisionIdentifier);
        AppendString(json, "availabilityEvidence", mapping.AvailabilityEvidence.ToString());
        json.Append('}');
        return Hash(SourceEndpointSchemaIdentifier, json);
    }

    public static string CalculateSourceStencilIdentity(WindowSupportDomain domain, ImmutableArray<string> orderedEndpointIdentities)
    {
        if (!Enum.IsDefined(domain) || orderedEndpointIdentities.IsDefaultOrEmpty || orderedEndpointIdentities.Length > 3)
        {
            throw new ArgumentException("Source stencil must contain one to three ordered endpoint identities.", nameof(orderedEndpointIdentities));
        }
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, SourceStencilSchemaIdentifier);
        AppendString(json, "domain", domain.ToString());
        json.Append(",\"endpoints\":[");
        AppendStrings(json, orderedEndpointIdentities);
        json.Append("]}");
        return Hash(SourceStencilSchemaIdentifier, json);
    }

    public static string CalculatePopulationIdentity(string canonicalPopulationJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalPopulationJson);
        return Hash(PopulationSchemaIdentifier, new StringBuilder(canonicalPopulationJson));
    }

    public static string CalculatePopulationIdentity(
        string specificationIdentity,
        int candidateOrdinal,
        DateOnly candidateSession,
        string populationKey,
        bool eligible) =>
        Hash(PopulationSchemaIdentifier, BuildPopulationCanonicalJson(specificationIdentity, candidateOrdinal, candidateSession, populationKey, eligible));

    internal static string TracePopulationCanonicalJson(
        string specificationIdentity,
        int candidateOrdinal,
        DateOnly candidateSession,
        string populationKey,
        bool eligible) =>
        GetBoundedCanonicalJson(BuildPopulationCanonicalJson(specificationIdentity, candidateOrdinal, candidateSession, populationKey, eligible), MaximumCanonicalJsonDiagnosticBytes);

    private static StringBuilder BuildPopulationCanonicalJson(
        string specificationIdentity,
        int candidateOrdinal,
        DateOnly candidateSession,
        string populationKey,
        bool eligible)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(specificationIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(populationKey);
        if (candidateOrdinal < 0 || candidateSession == default) throw new ArgumentOutOfRangeException(nameof(candidateOrdinal));
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, PopulationSchemaIdentifier);
        AppendString(json, "specificationIdentity", specificationIdentity);
        AppendNumber(json, "candidateOrdinal", candidateOrdinal);
        AppendString(json, "candidateSession", FormatDate(candidateSession));
        AppendString(json, "populationKey", populationKey);
        AppendBoolean(json, "expectedEligible", eligible);
        json.Append("}");
        return json;
    }

    public static string CalculatePreflightIdentity(string canonicalPreflightJson)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalPreflightJson);
        return Hash(PreflightSchemaIdentifier, new StringBuilder(canonicalPreflightJson));
    }

    public static string CalculatePreflightIdentity(
        WindowSensitivitySpecification specification,
        ImmutableArray<WindowSensitivityCandidatePreflight> candidates,
        WindowSensitivityPreflightRetentionCounts expectedCounts,
        WindowSensitivityPreflightRetentionCounts counts) =>
        Hash(PreflightSchemaIdentifier, BuildPreflightCanonicalJson(specification, candidates, expectedCounts, counts));

    internal static string TracePreflightCanonicalJson(
        WindowSensitivitySpecification specification,
        ImmutableArray<WindowSensitivityCandidatePreflight> candidates,
        WindowSensitivityPreflightRetentionCounts expectedCounts,
        WindowSensitivityPreflightRetentionCounts counts) =>
        GetBoundedCanonicalJson(BuildPreflightCanonicalJson(specification, candidates, expectedCounts, counts), MaximumCanonicalJsonDiagnosticBytes);

    private static StringBuilder BuildPreflightCanonicalJson(
        WindowSensitivitySpecification specification,
        ImmutableArray<WindowSensitivityCandidatePreflight> candidates,
        WindowSensitivityPreflightRetentionCounts expectedCounts,
        WindowSensitivityPreflightRetentionCounts counts)
    {
        ArgumentNullException.ThrowIfNull(specification);
        if (candidates.IsDefault) throw new ArgumentException("Candidate collection must be initialized.", nameof(candidates));
        ArgumentNullException.ThrowIfNull(expectedCounts);
        ArgumentNullException.ThrowIfNull(counts);
        StringBuilder json = new();
        json.Append("{\"schema\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, PreflightSchemaIdentifier);
        json.Append(",\"specificationIdentity\":");
        CanonicalJsonEncoding.AppendStringLiteral(json, specification.SpecificationIdentity);
        json.Append(",\"candidates\":[");
        for (int candidateIndex = 0; candidateIndex < candidates.Length; candidateIndex++)
        {
            if (candidateIndex > 0) json.Append(',');
            WindowSensitivityCandidatePreflight candidate = candidates[candidateIndex];
            json.Append('{');
            AppendNumber(json, "ordinal", candidate.Origin.ScheduleOrdinal, false);
            AppendString(json, "date", FormatDate(candidate.Origin.SessionDate));
            AppendNullableString(json, "cutoffUtc", candidate.InformationCutoffUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(candidate.InformationCutoffUtc.Value) : null);
            json.Append(",\"cells\":[");
            for (int cellIndex = 0; cellIndex < candidate.Configurations.Length; cellIndex++)
            {
                if (cellIndex > 0) json.Append(',');
                WindowSensitivityConfigurationPreflight cell = candidate.Configurations[cellIndex];
                json.Append('{');
                AppendString(json, "configuration", cell.CombinedConfigurationIdentity, false);
                AppendString(json, "status", cell.EligibilityStatus.ToString());
                AppendString(json, "preparationStatus", cell.PreparationStatusCode);
                AppendNullableString(json, "exclusion", cell.ExclusionReasonCode);
                AppendNullableNumber(json, "admittedCount", cell.AdmittedFittingObservationCount, true);
                AppendNullableString(json, "fittingSupportIdentity", cell.FittingSupport?.FittingSupportIdentity);
                AppendNullableString(json, "warmupSupportIdentity", cell.WarmupSupport?.WarmupSupportIdentity);
                AppendNumber(json, "expectedOutputLength", cell.ExpectedOutputLength);
                AppendNumber(json, "omittedPrefix", cell.ExpectedOmittedPrefix);
                AppendBoolean(json, "diagnosticsTruncated", cell.DiagnosticCodesTruncated);
                AppendBoolean(json, "warningsTruncated", cell.WarningCodesTruncated);
                json.Append(",\"diagnostics\":[");
                AppendStrings(json, cell.DiagnosticCodes);
                json.Append("],\"warnings\":[");
                AppendStrings(json, cell.WarningCodes);
                json.Append("]}");
            }
            json.Append("],\"populations\":[");
            for (int index = 0; index < candidate.Populations.Length; index++)
            {
                if (index > 0) json.Append(',');
                WindowPopulationEligibility population = candidate.Populations[index];
                json.Append('{');
                AppendString(json, "key", population.PopulationKey, false);
                AppendBoolean(json, "eligible", population.Eligible);
                json.Append('}');
            }
            json.Append("],\"expectedSupports\":[");
            for (int index = 0; index < candidate.ExpectedSupports.Length; index++)
            {
                if (index > 0) json.Append(',');
                WindowExpectedComparisonSupport support = candidate.ExpectedSupports[index];
                json.Append('{');
                AppendString(json, "key", support.SupportKey, false);
                AppendString(json, "identity", support.ExpectedSupportIdentity);
                json.Append('}');
            }
            json.Append("]}");
        }
        json.Append("],\"expectedRetention\":{");
        AppendRetentionCounts(json, expectedCounts);
        json.Append("},\"actualRetention\":{");
        AppendRetentionCounts(json, counts);
        json.Append("}}");
        return json;
    }

    private static void AppendResourcePolicy(StringBuilder json, WindowSensitivityResourcePolicy policy)
    {
        AppendNumber(json, "maximumCandidateOrigins", policy.MaximumCandidateOrigins, false);
        AppendNumber(json, "maximumExpandingFittingObservations", policy.MaximumExpandingFittingObservations);
        AppendNumber(json, "maximumConfigurationRecords", policy.MaximumConfigurationRecords);
        AppendNumber(json, "maximumFittingSnapshots", policy.MaximumFittingSnapshots);
        AppendNumber(json, "maximumFittingMappingValueEntries", policy.MaximumFittingMappingValueEntries);
        AppendNumber(json, "maximumWarmupMappingValueEntries", policy.MaximumWarmupMappingValueEntries);
        AppendNumber(json, "maximumOriginPopulationRecords", policy.MaximumOriginPopulationRecords);
        AppendNumber(json, "maximumExpectedSupportStates", policy.MaximumExpectedSupportStates);
        AppendNumber(json, "maximumExpectedSupportOperandOccurrences", policy.MaximumExpectedSupportOperandOccurrences);
        AppendNumber(json, "maximumDiagnosticReferenceOccurrences", policy.MaximumDiagnosticReferenceOccurrences);
        AppendNumber(json, "maximumWarningReferenceOccurrences", policy.MaximumWarningReferenceOccurrences);
        AppendNumber(json, "maximumScheduledSessions", policy.MaximumScheduledSessions);
        AppendNumber(json, "maximumCalendarDateTraversal", policy.MaximumCalendarDateTraversal);
        AppendNumber(json, "maximumPreparedObservations", policy.MaximumPreparedObservations);
        AppendNumber(json, "maximumTemporaryPreparationMappingValueEntries", policy.MaximumTemporaryPreparationMappingValueEntries);
    }

    private static void AppendDates(StringBuilder json, ImmutableArray<DateOnly> dates)
    {
        for (int index = 0; index < dates.Length; index++)
        {
            if (index > 0) json.Append(',');
            CanonicalJsonEncoding.AppendStringLiteral(json, FormatDate(dates[index]));
        }
    }

    private static void AppendRetentionCounts(StringBuilder json, WindowSensitivityPreflightRetentionCounts counts)
    {
        AppendNumber(json, "candidateRecords", counts.CandidateRecords, false);
        AppendNumber(json, "configurationRecords", counts.ConfigurationRecords);
        AppendNumber(json, "fittingSnapshots", counts.FittingSnapshots);
        AppendNumber(json, "fittingMappingValueEntries", counts.FittingMappingValueEntries);
        AppendNumber(json, "warmupMappingValueEntries", counts.WarmupMappingValueEntries);
        AppendNumber(json, "originPopulationRecords", counts.OriginPopulationRecords);
        AppendNumber(json, "expectedSupportStates", counts.ExpectedSupportStates);
        AppendNumber(json, "fittingSnapshotReferences", counts.FittingSnapshotReferences);
        AppendNumber(json, "fittingDecimalValueEntries", counts.FittingDecimalValueEntries);
        AppendNumber(json, "fittingSourceMappingReferences", counts.FittingSourceMappingReferences);
        AppendNumber(json, "warmupDecimalValueEntries", counts.WarmupDecimalValueEntries);
        AppendNumber(json, "warmupSourceMappingReferences", counts.WarmupSourceMappingReferences);
        AppendNumber(json, "prospectiveTargetMappingReferences", counts.ProspectiveTargetMappingReferences);
        AppendNumber(json, "expectedSupportPointObjects", counts.ExpectedSupportPointObjects);
        AppendNumber(json, "expectedSupportKeyReferences", counts.ExpectedSupportKeyReferences);
        AppendNumber(json, "expectedSupportOperandOccurrences", counts.ExpectedSupportOperandOccurrences);
        AppendNumber(json, "expectedSupportSourceMappingReferences", counts.ExpectedSupportSourceMappingReferences);
        AppendNumber(json, "expectedSupportConfigurationIndexReferences", counts.ExpectedSupportConfigurationIndexReferences);
        AppendNumber(json, "diagnosticReferenceOccurrences", counts.DiagnosticReferenceOccurrences);
        AppendNumber(json, "warningReferenceOccurrences", counts.WarningReferenceOccurrences);
        AppendNumber(json, "temporaryPreparationMappingValueEntries", counts.TemporaryPreparationMappingValueEntries);
        AppendNumber(json, "temporaryPreparationDecimalValueEntries", counts.TemporaryPreparationDecimalValueEntries);
        AppendNumber(json, "temporaryPreparationSourceMappingReferences", counts.TemporaryPreparationSourceMappingReferences);
        AppendNumber(json, "temporarySupportIndexOperandOccurrences", counts.TemporarySupportIndexOperandOccurrences);
    }

    private static void AppendMapping(StringBuilder json, ObservationCoordinateMapping mapping, decimal value)
    {
        json.Append('{');
        AppendNumber(json, "coordinate", mapping.NumericalCoordinate, false);
        AppendNumber(json, "sourceRow", mapping.SourceRowNumber);
        AppendString(json, "date", FormatDate(mapping.OriginalSessionDate));
        AppendRawNumber(json, "value", CanonicalJsonEncoding.NormalizeDecimal(value));
        AppendNullableString(json, "availableAtUtc", mapping.DataAvailableAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value) : null);
        AppendNullableString(json, "providerRevision", mapping.ProviderRevisionIdentifier);
        AppendString(json, "availabilityEvidence", mapping.AvailabilityEvidence.ToString());
        json.Append('}');
    }

    private static void AppendMappingEvidence(StringBuilder json, ObservationCoordinateMapping mapping)
    {
        AppendNumber(json, "sourceRow", mapping.SourceRowNumber);
        AppendString(json, "sessionDate", FormatDate(mapping.OriginalSessionDate));
        AppendNullableString(json, "availableAtUtc", mapping.DataAvailableAtUtc.HasValue ? CanonicalJsonEncoding.FormatUtcTimestamp(mapping.DataAvailableAtUtc.Value) : null);
        AppendNullableString(json, "providerRevision", mapping.ProviderRevisionIdentifier);
        AppendString(json, "availabilityEvidence", mapping.AvailabilityEvidence.ToString());
    }

    private static void AppendStrings(StringBuilder json, ImmutableArray<string> values)
    {
        for (int index = 0; index < values.Length; index++)
        {
            if (index > 0) json.Append(',');
            CanonicalJsonEncoding.AppendStringLiteral(json, values[index]);
        }
    }

    private static string GetBoundedCanonicalJson(StringBuilder json, int maximumBytes)
    {
        string payload = json.ToString();
        if (CanonicalJsonEncoding.StrictUtf8.GetByteCount(payload) > maximumBytes)
        {
            throw new InvalidOperationException($"Canonical JSON diagnostic payload exceeded its {maximumBytes}-byte bound.");
        }

        return payload;
    }

    private static string Hash(string schema, StringBuilder json) => schema + ":" + Convert.ToHexStringLower(SHA256.HashData(CanonicalJsonEncoding.StrictUtf8.GetBytes(json.ToString())));
    private static string FormatDate(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void AppendString(StringBuilder json, string name, string value, bool comma = true)
    {
        if (comma) json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':');
        CanonicalJsonEncoding.AppendStringLiteral(json, value);
    }

    private static void AppendNullableString(StringBuilder json, string name, string? value)
    {
        json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':');
        if (value is null) json.Append("null"); else CanonicalJsonEncoding.AppendStringLiteral(json, value);
    }

    private static void AppendBoolean(StringBuilder json, string name, bool value)
    {
        json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(value ? ":true" : ":false");
    }

    private static void AppendNumber(StringBuilder json, string name, int value, bool comma = true)
    {
        if (comma) json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void AppendNumber(StringBuilder json, string name, long value, bool comma = true)
    {
        if (comma) json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':').Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void AppendNullableNumber(StringBuilder json, string name, int? value, bool comma)
    {
        if (comma) json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':').Append(value?.ToString(CultureInfo.InvariantCulture) ?? "null");
    }

    private static void AppendRawNumber(StringBuilder json, string name, string raw)
    {
        json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(':').Append(raw);
    }

    private static void AppendNull(StringBuilder json, string name)
    {
        json.Append(',');
        CanonicalJsonEncoding.AppendStringLiteral(json, name);
        json.Append(":null");
    }
}

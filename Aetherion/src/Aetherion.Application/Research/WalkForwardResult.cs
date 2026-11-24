using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Research;

public enum WalkForwardOriginStatus
{
    Completed = 0,
    OriginUnavailable = 1,
    TrainingWindowRejected = 2,
    InsufficientHistory = 3,
}

public enum WalkForwardModelExecutionStatus
{
    Completed = 0,
    NotInvoked = 1,
    ModelFailure = 2,
}

public sealed record WalkForwardModelResult
{
    internal WalkForwardModelResult(
        ForecastModelIdentity modelIdentity,
        WalkForwardModelExecutionStatus executionStatus,
        IEnumerable<ForecastHorizonResult> forecasts,
        IEnumerable<ForecastDiagnostic>? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(modelIdentity);
        ArgumentNullException.ThrowIfNull(forecasts);
        if (!Enum.IsDefined(executionStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(executionStatus), executionStatus, "Unsupported model execution status.");
        }

        ForecastHorizonResult[] inputForecasts = forecasts.ToArray();
        if (inputForecasts.Length == 0 || inputForecasts.Any(forecast => forecast is null))
        {
            throw new ArgumentException("At least one non-null horizon result is required.", nameof(forecasts));
        }

        ImmutableArray<ForecastHorizonResult> copiedForecasts = inputForecasts
            .OrderBy(forecast => forecast.Horizon.TradingDays)
            .ToImmutableArray();

        HashSet<int> seenHorizons = [];
        HashSet<DateOnly> seenTargets = [];
        DateOnly? previousTarget = null;
        foreach (ForecastHorizonResult forecast in copiedForecasts)
        {
            if (!seenHorizons.Add(forecast.Horizon.TradingDays)
                || !seenTargets.Add(forecast.TargetSession)
                || (previousTarget.HasValue && forecast.TargetSession <= previousTarget.Value))
            {
                throw new ArgumentException("Model horizon results must have unique, increasing targets.", nameof(forecasts));
            }

            previousTarget = forecast.TargetSession;
        }

        if (executionStatus == WalkForwardModelExecutionStatus.ModelFailure
            && copiedForecasts.Any(forecast => forecast.Status != ForecastStatus.ModelFailure))
        {
            throw new ArgumentException("Model failures must be recorded for every requested horizon.", nameof(forecasts));
        }

        ModelIdentity = modelIdentity;
        ExecutionStatus = executionStatus;
        Forecasts = copiedForecasts;
        Diagnostics = diagnostics?.ToImmutableArray() ?? ImmutableArray<ForecastDiagnostic>.Empty;
        if (Diagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        }
    }

    public ForecastModelIdentity ModelIdentity { get; }

    public WalkForwardModelExecutionStatus ExecutionStatus { get; }

    public ImmutableArray<ForecastHorizonResult> Forecasts { get; }

    public ImmutableArray<ForecastDiagnostic> Diagnostics { get; }
}

public sealed record WalkForwardModelConfiguration
{
    public WalkForwardModelConfiguration(ForecastModelIdentity modelIdentity, CanonicalJsonConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(modelIdentity);
        ArgumentNullException.ThrowIfNull(configuration);
        ModelIdentity = modelIdentity;
        Configuration = configuration;
    }

    public ForecastModelIdentity ModelIdentity { get; }

    public CanonicalJsonConfiguration Configuration { get; }
}

public sealed record WalkForwardOriginResult
{
    internal WalkForwardOriginResult(
        DateOnly originSession,
        WalkForwardOriginStatus status,
        DateTimeOffset? informationCutoffUtc,
        decimal? originAdjustedClose,
        IEnumerable<ForecastTarget> targets,
        IEnumerable<ForecastDiagnostic>? diagnostics,
        IEnumerable<WalkForwardModelResult> modelResults)
    {
        if (originSession == default)
        {
            throw new ArgumentOutOfRangeException(nameof(originSession), originSession, "Origin session must be valid.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported origin status.");
        }

        if (informationCutoffUtc.HasValue
            && (informationCutoffUtc.Value == default || informationCutoffUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Information cutoff must have UTC offset zero.", nameof(informationCutoffUtc));
        }

        if (status == WalkForwardOriginStatus.OriginUnavailable && informationCutoffUtc.HasValue)
        {
            throw new ArgumentException("An unavailable origin cannot have an information cutoff.", nameof(informationCutoffUtc));
        }

        if (status == WalkForwardOriginStatus.OriginUnavailable && originAdjustedClose.HasValue)
        {
            throw new ArgumentException("An unavailable origin cannot have an adjusted-close value.", nameof(originAdjustedClose));
        }

        if (status != WalkForwardOriginStatus.OriginUnavailable && !informationCutoffUtc.HasValue)
        {
            throw new ArgumentException("A usable origin requires its actual information cutoff.", nameof(informationCutoffUtc));
        }

        if (status != WalkForwardOriginStatus.OriginUnavailable
            && (!originAdjustedClose.HasValue || originAdjustedClose.Value <= 0))
        {
            throw new ArgumentOutOfRangeException(nameof(originAdjustedClose), originAdjustedClose, "A usable origin requires its positive adjusted close.");
        }

        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(modelResults);
        ImmutableArray<ForecastTarget> copiedTargets = targets
            .OrderBy(target => target.Horizon.TradingDays)
            .ToImmutableArray();
        if (copiedTargets.IsEmpty)
        {
            throw new ArgumentException("At least one target is required for every planned origin.", nameof(targets));
        }

        HashSet<int> seenHorizons = [];
        HashSet<DateOnly> seenTargets = [];
        DateOnly? previousTarget = null;
        foreach (ForecastTarget target in copiedTargets)
        {
            if (target.Horizon.TradingDays <= 0
                || target.TargetSession <= originSession
                || !seenHorizons.Add(target.Horizon.TradingDays)
                || !seenTargets.Add(target.TargetSession)
                || (previousTarget.HasValue && target.TargetSession <= previousTarget.Value))
            {
                throw new ArgumentException("Origin targets must be unique and increase with their horizons.", nameof(targets));
            }

            previousTarget = target.TargetSession;
        }

        ImmutableArray<WalkForwardModelResult> copiedModels = modelResults.ToImmutableArray();
        if (copiedModels.IsEmpty || copiedModels.Any(model => model is null))
        {
            throw new ArgumentException("Every origin must preserve all model outcomes.", nameof(modelResults));
        }

        OriginSession = originSession;
        Status = status;
        InformationCutoffUtc = informationCutoffUtc;
        OriginAdjustedClose = originAdjustedClose;
        Targets = copiedTargets;
        Diagnostics = diagnostics?.ToImmutableArray() ?? ImmutableArray<ForecastDiagnostic>.Empty;
        if (Diagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        }

        ModelResults = copiedModels;
    }

    public DateOnly OriginSession { get; }

    public WalkForwardOriginStatus Status { get; }

    public DateTimeOffset? InformationCutoffUtc { get; }

    public decimal? OriginAdjustedClose { get; }

    public ImmutableArray<ForecastTarget> Targets { get; }

    public ImmutableArray<ForecastDiagnostic> Diagnostics { get; }

    public ImmutableArray<WalkForwardModelResult> ModelResults { get; }
}

public sealed record WalkForwardResult
{
    internal WalkForwardResult(WalkForwardRequest request, IEnumerable<WalkForwardOriginResult> origins)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(origins);
        ImmutableArray<WalkForwardOriginResult> copiedOrigins = origins.ToImmutableArray();
        if (copiedOrigins.IsEmpty || copiedOrigins.Any(origin => origin is null))
        {
            throw new ArgumentException("A completed walk-forward result must preserve every planned origin.", nameof(origins));
        }

        ImmutableArray<ForecastModelIdentity> modelIdentities = request.Models
            .Select(model => model.Identity)
            .ToImmutableArray();
        DateOnly? previousOrigin = null;
        foreach (WalkForwardOriginResult origin in copiedOrigins)
        {
            if (previousOrigin.HasValue && origin.OriginSession <= previousOrigin.Value)
            {
                throw new ArgumentException("Origin results must be strictly chronological.", nameof(origins));
            }

            if (origin.ModelResults.Length != modelIdentities.Length)
            {
                throw new ArgumentException("Every origin must contain one result for every requested model.", nameof(origins));
            }

            if (origin.Targets.Length != request.Specification.ForecastHorizons.Length)
            {
                throw new ArgumentException("Every origin must contain every requested horizon.", nameof(origins));
            }

            for (int targetIndex = 0; targetIndex < origin.Targets.Length; targetIndex++)
            {
                if (origin.Targets[targetIndex].Horizon != request.Specification.ForecastHorizons[targetIndex])
                {
                    throw new ArgumentException("Origin target horizons must match the walk-forward specification.", nameof(origins));
                }
            }

            for (int modelIndex = 0; modelIndex < modelIdentities.Length; modelIndex++)
            {
                WalkForwardModelResult modelResult = origin.ModelResults[modelIndex];
                if (!modelResult.ModelIdentity.Equals(modelIdentities[modelIndex])
                    || modelResult.Forecasts.Length != origin.Targets.Length)
                {
                    throw new ArgumentException("Origin model results must preserve model identities and every target.", nameof(origins));
                }

                for (int targetIndex = 0; targetIndex < origin.Targets.Length; targetIndex++)
                {
                    ForecastHorizonResult forecast = modelResult.Forecasts[targetIndex];
                    ForecastTarget target = origin.Targets[targetIndex];
                    if (forecast.Horizon != target.Horizon || forecast.TargetSession != target.TargetSession)
                    {
                        throw new ArgumentException("Model outcomes must match each planned horizon and target session.", nameof(origins));
                    }
                }
            }

            previousOrigin = origin.OriginSession;
        }

        SnapshotId = request.Snapshot.SnapshotId;
        SnapshotContentFingerprint = MarketDataSnapshotFingerprinter.Compute(request.Snapshot);
        SnapshotDatasetVersion = request.Snapshot.DatasetVersion;
        SnapshotSourceId = request.Snapshot.Provenance.SourceId;
        SnapshotDatasetId = request.Snapshot.Provenance.DatasetId;
        ProviderAdjustmentDescription = request.Snapshot.Provenance.ProviderAdjustmentDescription;
        Instrument = request.Snapshot.Instrument;
        AdjustmentPolicy = request.Snapshot.AdjustmentPolicy;
        Specification = request.Specification;
        CalendarIdentifier = request.CalendarIdentifier;
        CalendarVersion = request.CalendarVersion;
        ModelIdentities = modelIdentities;
        ModelConfigurations = request.Models
            .Select(model => new WalkForwardModelConfiguration(model.Identity, model.Configuration))
            .ToImmutableArray();
        Origins = copiedOrigins;
    }

    public string SnapshotId { get; }

    public SnapshotContentFingerprint SnapshotContentFingerprint { get; }

    public string SnapshotDatasetVersion { get; }

    public string SnapshotSourceId { get; }

    public string? SnapshotDatasetId { get; }

    public string? ProviderAdjustmentDescription { get; }

    public Instrument Instrument { get; }

    public PriceAdjustmentPolicy AdjustmentPolicy { get; }

    public WalkForwardSpecification Specification { get; }

    public string CalendarIdentifier { get; }

    public string CalendarVersion { get; }

    public ImmutableArray<ForecastModelIdentity> ModelIdentities { get; }

    public ImmutableArray<WalkForwardModelConfiguration> ModelConfigurations { get; }

    public ImmutableArray<WalkForwardOriginResult> Origins { get; }

    public bool IsPersisted => false;
}

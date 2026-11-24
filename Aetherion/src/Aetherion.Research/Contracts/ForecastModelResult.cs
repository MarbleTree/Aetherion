using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.Research;

namespace Aetherion.Research.Contracts;

public enum ForecastStatus
{
    Success = 0,
    InsufficientHistory = 1,
    NoSignal = 2,
    InvalidInput = 3,
    NumericalFailure = 4,
    ModelFailure = 5,
}

public sealed record ForecastDiagnostic
{
    public ForecastDiagnostic(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (code.Length > 128 || code.Any(char.IsControl))
        {
            throw new ArgumentException("Diagnostic code must contain at most 128 non-control characters.", nameof(code));
        }

        if (message.Any(char.IsControl))
        {
            throw new ArgumentException("Diagnostic message must not contain control characters.", nameof(message));
        }

        Code = code.Trim();
        Message = message.Trim();
    }

    public string Code { get; }

    public string Message { get; }
}

public sealed record ForecastHorizonResult
{
    public ForecastHorizonResult(
        ForecastHorizon horizon,
        DateOnly targetSession,
        ForecastStatus status,
        decimal? predictedAdjustedClose = null,
        IEnumerable<ForecastDiagnostic>? diagnostics = null)
    {
        if (horizon.TradingDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(horizon), horizon, "Forecast horizon must be a valid positive trading-session count.");
        }

        if (targetSession == default)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSession), targetSession, "Target session must be valid.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported forecast status.");
        }

        if (status == ForecastStatus.Success)
        {
            if (!predictedAdjustedClose.HasValue || predictedAdjustedClose.Value <= 0)
            {
                throw new ArgumentException("Successful forecasts require a positive adjusted-close prediction.", nameof(predictedAdjustedClose));
            }
        }
        else if (predictedAdjustedClose.HasValue)
        {
            throw new ArgumentException("Non-successful forecasts must not contain a prediction value.", nameof(predictedAdjustedClose));
        }

        Horizon = horizon;
        TargetSession = targetSession;
        Status = status;
        PredictedAdjustedClose = predictedAdjustedClose;
        Diagnostics = diagnostics?.ToImmutableArray() ?? ImmutableArray<ForecastDiagnostic>.Empty;
        if (Diagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Diagnostics cannot contain null entries.", nameof(diagnostics));
        }
    }

    public ForecastHorizon Horizon { get; }

    public DateOnly TargetSession { get; }

    public ForecastStatus Status { get; }

    public decimal? PredictedAdjustedClose { get; }

    public ImmutableArray<ForecastDiagnostic> Diagnostics { get; }
}

public sealed record ForecastModelResult
{
    public const int CurrentSchemaVersion = 1;

    public ForecastModelResult(
        ForecastModelIdentity modelIdentity,
        Instrument instrument,
        DateOnly originSession,
        DateTimeOffset? originInformationCutoffUtc,
        IEnumerable<ForecastHorizonResult> forecasts,
        int schemaVersion = CurrentSchemaVersion)
    {
        ArgumentNullException.ThrowIfNull(modelIdentity);
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(forecasts);
        if (schemaVersion != CurrentSchemaVersion)
        {
            throw new NotSupportedException($"Forecast result schema version {schemaVersion} is not supported.");
        }

        if (originSession == default)
        {
            throw new ArgumentOutOfRangeException(nameof(originSession), originSession, "Forecast origin session must be valid.");
        }

        if (originInformationCutoffUtc.HasValue
            && (originInformationCutoffUtc.Value == default || originInformationCutoffUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Timestamp must be non-default and have UTC offset zero when present.", nameof(originInformationCutoffUtc));
        }

        ForecastHorizonResult[] inputForecasts = forecasts.ToArray();
        if (inputForecasts.Length == 0)
        {
            throw new ArgumentException("At least one horizon result is required.", nameof(forecasts));
        }

        foreach (ForecastHorizonResult? forecast in inputForecasts)
        {
            ArgumentNullException.ThrowIfNull(forecast);
        }

        ImmutableArray<ForecastHorizonResult> copiedForecasts = inputForecasts
            .OrderBy(forecast => forecast.Horizon.TradingDays)
            .ToImmutableArray();
        HashSet<int> seenHorizons = [];
        HashSet<DateOnly> seenTargets = [];
        DateOnly? previousTargetSession = null;
        foreach (ForecastHorizonResult forecast in copiedForecasts)
        {
            if (forecast.TargetSession <= originSession)
            {
                throw new ArgumentException("Every forecast target must follow its origin session.", nameof(forecasts));
            }

            if (!seenHorizons.Add(forecast.Horizon.TradingDays) || !seenTargets.Add(forecast.TargetSession))
            {
                throw new ArgumentException("Forecast horizons and target sessions must be unique.", nameof(forecasts));
            }

            if (previousTargetSession.HasValue && forecast.TargetSession <= previousTargetSession.Value)
            {
                throw new ArgumentException("Target sessions must increase with their trading-session horizons.", nameof(forecasts));
            }

            previousTargetSession = forecast.TargetSession;
        }

        SchemaVersion = schemaVersion;
        ModelIdentity = modelIdentity;
        InstrumentId = instrument.InstrumentId;
        OriginSession = originSession;
        OriginInformationCutoffUtc = originInformationCutoffUtc;
        Forecasts = copiedForecasts;
    }

    public int SchemaVersion { get; }

    public ForecastModelIdentity ModelIdentity { get; }

    public string InstrumentId { get; }

    public DateOnly OriginSession { get; }

    public DateTimeOffset? OriginInformationCutoffUtc { get; }

    public ImmutableArray<ForecastHorizonResult> Forecasts { get; }

    public void ValidateFor(ForecastModelRequest request, ForecastModelIdentity expectedModelIdentity)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(expectedModelIdentity);
        if (!ModelIdentity.Equals(expectedModelIdentity)
            || !string.Equals(InstrumentId, request.Instrument.InstrumentId, StringComparison.Ordinal)
            || OriginSession != request.OriginSession
            || OriginInformationCutoffUtc != request.OriginInformationCutoffUtc)
        {
            throw new ArgumentException("Forecast result identity and origin must match the model and request.", nameof(request));
        }

        if (Forecasts.Length != request.Targets.Length)
        {
            throw new ArgumentException("Forecast result must contain exactly one outcome for every requested target.", nameof(request));
        }

        for (int index = 0; index < Forecasts.Length; index++)
        {
            ForecastHorizonResult forecast = Forecasts[index];
            ForecastTarget target = request.Targets[index];
            if (forecast.Horizon != target.Horizon || forecast.TargetSession != target.TargetSession)
            {
                throw new ArgumentException("Forecast results must match every requested horizon and target session.", nameof(request));
            }
        }
    }
}

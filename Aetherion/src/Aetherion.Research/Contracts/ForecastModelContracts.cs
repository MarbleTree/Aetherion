using System.Collections.Immutable;
using Aetherion.Domain.Entities;
using Aetherion.Domain.MarketData;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;

namespace Aetherion.Research.Contracts;

public sealed record ForecastModelIdentity
{
    public ForecastModelIdentity(
        string modelIdentifier,
        string modelVersion,
        CanonicalJsonConfiguration? implementationMetadata = null)
    {
        ModelIdentifier = NormalizeIdentifier(modelIdentifier, nameof(modelIdentifier));
        ModelVersion = NormalizeIdentifier(modelVersion, nameof(modelVersion));
        ImplementationMetadata = implementationMetadata;
    }

    public string ModelIdentifier { get; }

    public string ModelVersion { get; }

    public CanonicalJsonConfiguration? ImplementationMetadata { get; }

    private static string NormalizeIdentifier(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        string normalized = value.Trim();
        if (normalized.Length > 256
            || normalized.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not '.' and not '-' and not '_' and not ':' and not '+'))
        {
            throw new ArgumentException("Identifier must be a nonempty ASCII token using letters, digits, '.', '-', '_', ':', or '+'.", parameterName);
        }

        return normalized;
    }
}

public sealed record ForecastTrainingObservation
{
    public ForecastTrainingObservation(MarketBar bar, DateTimeOffset? dataAvailableAtUtc)
    {
        ArgumentNullException.ThrowIfNull(bar);
        if (dataAvailableAtUtc.HasValue)
        {
            ValidateUtc(dataAvailableAtUtc.Value, nameof(dataAvailableAtUtc));
        }

        if (bar.AdjustedClose is null || bar.AdjustmentPolicy == PriceAdjustmentPolicy.Unknown)
        {
            throw new ArgumentException("Forecast training observations require an adjusted close and a known adjustment policy.", nameof(bar));
        }

        if (bar.Provenance is not null && bar.Provenance.DataAvailableAtUtc != dataAvailableAtUtc)
        {
            throw new ArgumentException("Availability must match the bar-level provenance when it is present.", nameof(dataAvailableAtUtc));
        }

        Bar = bar;
        DataAvailableAtUtc = dataAvailableAtUtc;
    }

    public MarketBar Bar { get; }

    public DateTimeOffset? DataAvailableAtUtc { get; }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default and have UTC offset zero.", parameterName);
        }
    }
}

public enum ForecastModelDataMode
{
    StrictPointInTime = 0,
    Retrospective = 1,
}

public readonly record struct ForecastTarget(ForecastHorizon Horizon, DateOnly TargetSession);

public sealed record ForecastModelRequest
{
    public ForecastModelRequest(
        Instrument instrument,
        DateOnly originSession,
        DateTimeOffset? originInformationCutoffUtc,
        IEnumerable<ForecastTrainingObservation> trainingObservations,
        IEnumerable<ForecastTarget> targets,
        CanonicalJsonConfiguration modelConfiguration,
        long? randomSeed = null,
        TrainingSessionSequence? trainingSessionSequence = null,
        ForecastModelDataMode dataMode = ForecastModelDataMode.StrictPointInTime)
    {
        ArgumentNullException.ThrowIfNull(instrument);
        ArgumentNullException.ThrowIfNull(trainingObservations);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(modelConfiguration);
        if (originSession == default)
        {
            throw new ArgumentOutOfRangeException(nameof(originSession), originSession, "Forecast origin session must be valid.");
        }

        if (!Enum.IsDefined(dataMode))
        {
            throw new ArgumentOutOfRangeException(nameof(dataMode));
        }

        if (dataMode == ForecastModelDataMode.StrictPointInTime)
        {
            if (!originInformationCutoffUtc.HasValue)
            {
                throw new ArgumentException("Strict point-in-time forecasts require an actual information cutoff.", nameof(originInformationCutoffUtc));
            }

            ValidateUtc(originInformationCutoffUtc.Value, nameof(originInformationCutoffUtc));
        }
        else if (originInformationCutoffUtc.HasValue)
        {
            throw new ArgumentException("Retrospective forecasts must not supply a historical information cutoff.", nameof(originInformationCutoffUtc));
        }

        ImmutableArray<ForecastTrainingObservation> copiedObservations = trainingObservations.ToImmutableArray();
        if (copiedObservations.IsEmpty)
        {
            throw new ArgumentException("At least one eligible training observation is required.", nameof(trainingObservations));
        }

        DateOnly? previousSession = null;
        PriceAdjustmentPolicy? adjustmentPolicy = null;
        ForecastTrainingObservation? originObservation = null;
        foreach (ForecastTrainingObservation? observation in copiedObservations)
        {
            ArgumentNullException.ThrowIfNull(observation);
            MarketBar bar = observation.Bar;
            if (!instrument.Equals(bar.Instrument))
            {
                throw new ArgumentException("Every training observation must belong to the requested instrument.", nameof(trainingObservations));
            }

            if (previousSession.HasValue && bar.SessionDate <= previousSession.Value)
            {
                throw new ArgumentException("Training observations must have strictly increasing, unique session dates.", nameof(trainingObservations));
            }

            if (bar.SessionDate > originSession
                || dataMode == ForecastModelDataMode.StrictPointInTime
                    && (!observation.DataAvailableAtUtc.HasValue
                        || observation.DataAvailableAtUtc.Value > originInformationCutoffUtc!.Value))
            {
                throw new ArgumentException("Training observations must be available by the cutoff and no later than the forecast origin.", nameof(trainingObservations));
            }

            if (adjustmentPolicy.HasValue && bar.AdjustmentPolicy != adjustmentPolicy.Value)
            {
                throw new ArgumentException("Training observations must use one consistent adjustment policy.", nameof(trainingObservations));
            }

            adjustmentPolicy = bar.AdjustmentPolicy;
            previousSession = bar.SessionDate;
            if (bar.SessionDate == originSession)
            {
                originObservation = observation;
            }
        }

        if (originObservation is null)
        {
            throw new ArgumentException("The latest eligible training observation must be from the forecast origin session.", nameof(trainingObservations));
        }

        if (dataMode == ForecastModelDataMode.StrictPointInTime
            && originObservation.DataAvailableAtUtc != originInformationCutoffUtc)
        {
            throw new ArgumentException("The information cutoff must equal the origin adjusted-close availability timestamp.", nameof(originInformationCutoffUtc));
        }

        if (trainingSessionSequence is not null)
        {
            HashSet<DateOnly> expectedTrainingSessions = trainingSessionSequence.ExpectedTrainingSessions.ToHashSet();
            if (trainingSessionSequence.ExpectedTrainingSessions[0] > copiedObservations[0].Bar.SessionDate
                || trainingSessionSequence.ExpectedTrainingSessions[^1] != originSession
                || copiedObservations.Any(observation => !expectedTrainingSessions.Contains(observation.Bar.SessionDate)))
            {
                throw new ArgumentException("The expected trading-session sequence must start no later than the supplied observations, cover them, and end at the origin.", nameof(trainingSessionSequence));
            }
        }

        ImmutableArray<ForecastTarget> copiedTargets = targets.OrderBy(target => target.Horizon.TradingDays).ToImmutableArray();
        if (copiedTargets.IsEmpty)
        {
            throw new ArgumentException("At least one forecast target is required.", nameof(targets));
        }

        HashSet<int> seenHorizons = [];
        HashSet<DateOnly> seenTargetSessions = [];
        DateOnly? previousTargetSession = null;
        foreach (ForecastTarget target in copiedTargets)
        {
            if (target.Horizon.TradingDays <= 0)
            {
                throw new ArgumentException("Forecast horizons must be valid positive trading-session counts.", nameof(targets));
            }

            if (target.TargetSession == default || target.TargetSession <= originSession)
            {
                throw new ArgumentException("Every target session must be a valid session after the origin.", nameof(targets));
            }

            if (!seenHorizons.Add(target.Horizon.TradingDays) || !seenTargetSessions.Add(target.TargetSession))
            {
                throw new ArgumentException("Forecast horizons and target sessions must be unique.", nameof(targets));
            }

            if (previousTargetSession.HasValue && target.TargetSession <= previousTargetSession.Value)
            {
                throw new ArgumentException("Target sessions must increase with their trading-session horizons.", nameof(targets));
            }

            previousTargetSession = target.TargetSession;
        }

        Instrument = instrument;
        OriginSession = originSession;
        OriginInformationCutoffUtc = originInformationCutoffUtc;
        TrainingObservations = copiedObservations;
        Targets = copiedTargets;
        ModelConfiguration = modelConfiguration;
        RandomSeed = randomSeed;
        TrainingSessionSequence = trainingSessionSequence;
        DataMode = dataMode;
    }

    public Instrument Instrument { get; }

    public DateOnly OriginSession { get; }

    public DateTimeOffset? OriginInformationCutoffUtc { get; }

    public ImmutableArray<ForecastTrainingObservation> TrainingObservations { get; }

    public ImmutableArray<ForecastTarget> Targets { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public long? RandomSeed { get; }

    public TrainingSessionSequence? TrainingSessionSequence { get; }

    public ForecastModelDataMode DataMode { get; }

    private static void ValidateUtc(DateTimeOffset value, string parameterName)
    {
        if (value == default || value.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must be non-default and have UTC offset zero.", parameterName);
        }
    }
}

public interface IForecastModel
{
    ForecastModelIdentity Identity { get; }

    Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken);
}

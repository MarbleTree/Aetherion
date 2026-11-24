using System.Collections.Immutable;
using System.Globalization;
using Aetherion.Domain.Research;
using Aetherion.Research.Configuration;

namespace Aetherion.Research.Contracts;

public enum ForecastOutcomeStatus
{
    Available = 0,
    Missing = 1,
    NotYetAvailable = 2,
    AvailabilityUnknown = 3,
    InvalidAdjustedClose = 4,
    IncompatibleAdjustmentPolicy = 5,
    RetrospectiveValue = 6,
}

public enum ForecastEvaluationDisposition
{
    IncludedInEvaluationWindow = 0,
    ExcludedFromEvaluationWindow = 1,
}

public enum ForecastEvaluationStatus
{
    Completed = 0,
    RejectedByMissingOutcomePolicy = 1,
    RejectedByZeroNaiveMaePolicy = 2,
}

public enum ForecastMetricCalculationStatus
{
    Calculated = 0,
    UndefinedEmptyCohort = 1,
    UndefinedZeroNaiveMae = 2,
    UnavailableNaiveBaseline = 3,
    NotSelected = 4,
    NotCalculatedPolicyRejected = 5,
    NumericalFailure = 6,
}

public enum ForecastPriceDirection
{
    Down = -1,
    Flat = 0,
    Up = 1,
}

public sealed record ForecastEvaluationDiagnostic
{
    public ForecastEvaluationDiagnostic(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (code.Length > 128 || code.Any(char.IsControl) || message.Any(char.IsControl))
        {
            throw new ArgumentException("Evaluation diagnostic values must not contain control characters and codes must be at most 128 characters.");
        }

        Code = code.Trim();
        Message = message.Trim();
    }

    public string Code { get; }

    public string Message { get; }
}

public sealed record ForecastEvaluationWindowIdentity
{
    public ForecastEvaluationWindowIdentity(ForecastEvaluationSpecification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);
        string metrics = string.Join(
            ",",
            specification.Metrics.Select(metric => ((int)metric).ToString(CultureInfo.InvariantCulture)));
        string configuration = "{"
            + $"\"directionalAccuracyTiePolicy\":{((int)specification.DirectionalAccuracyTiePolicy).ToString(CultureInfo.InvariantCulture)},"
            + $"\"metrics\":[{metrics}],"
            + $"\"missingOutcomePolicy\":{((int)specification.MissingOutcomePolicy).ToString(CultureInfo.InvariantCulture)},"
            + $"\"relativeMetricDenominatorPolicy\":{((int)specification.RelativeMetricDenominatorPolicy).ToString(CultureInfo.InvariantCulture)},"
            + $"\"schemaVersion\":{specification.SchemaVersion.ToString(CultureInfo.InvariantCulture)},"
            + $"\"targetWindowEndSession\":\"{specification.TargetWindowEndSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\","
            + $"\"targetWindowStartSession\":\"{specification.TargetWindowStartSession.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\""
            + "}";
        CanonicalConfiguration = new CanonicalJsonConfiguration(configuration);
    }

    public CanonicalJsonConfiguration CanonicalConfiguration { get; }
}

public sealed record ForecastEvaluationIdentity
{
    public ForecastEvaluationIdentity(
        string instrumentId,
        ForecastModelIdentity modelIdentity,
        CanonicalJsonConfiguration modelConfiguration,
        DateOnly originSession,
        DateTimeOffset? originInformationCutoffUtc,
        DateOnly targetSession,
        int horizonTradingDays)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentNullException.ThrowIfNull(modelIdentity);
        ArgumentNullException.ThrowIfNull(modelConfiguration);
        if (instrumentId.Length > 256 || instrumentId.Any(char.IsControl))
        {
            throw new ArgumentException("Instrument identity must contain at most 256 non-control characters.", nameof(instrumentId));
        }

        if (originSession == default || targetSession <= originSession)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSession), targetSession, "A valid target session after the origin is required.");
        }

        if (originInformationCutoffUtc.HasValue
            && (originInformationCutoffUtc.Value == default || originInformationCutoffUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Origin information cutoff must be non-default UTC when present.", nameof(originInformationCutoffUtc));
        }

        if (horizonTradingDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(horizonTradingDays), horizonTradingDays, "Forecast horizon must be positive.");
        }

        InstrumentId = instrumentId.Trim();
        ModelIdentity = modelIdentity;
        ModelConfiguration = modelConfiguration;
        OriginSession = originSession;
        OriginInformationCutoffUtc = originInformationCutoffUtc;
        TargetSession = targetSession;
        HorizonTradingDays = horizonTradingDays;
    }

    public string InstrumentId { get; }

    public ForecastModelIdentity ModelIdentity { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public DateOnly OriginSession { get; }

    public DateTimeOffset? OriginInformationCutoffUtc { get; }

    public DateOnly TargetSession { get; }

    public int HorizonTradingDays { get; }
}

public sealed record ForecastEvaluationInput
{
    public ForecastEvaluationInput(
        ForecastEvaluationIdentity identity,
        ForecastStatus forecastStatus,
        decimal? predictedAdjustedClose,
        decimal? originAdjustedClose,
        ForecastOutcomeStatus outcomeStatus,
        decimal? observedAdjustedClose,
        DateTimeOffset? outcomeAvailableAtUtc,
        ForecastEvaluationDisposition disposition,
        IEnumerable<ForecastEvaluationDiagnostic>? diagnostics = null)
        : this(
            identity,
            forecastStatus,
            predictedAdjustedClose,
            originAdjustedClose,
            outcomeStatus,
            observedAdjustedClose,
            outcomeAvailableAtUtc,
            disposition,
            diagnostics,
            isRetrospective: false)
    {
    }

    private ForecastEvaluationInput(
        ForecastEvaluationIdentity identity,
        ForecastStatus forecastStatus,
        decimal? predictedAdjustedClose,
        decimal? originAdjustedClose,
        ForecastOutcomeStatus outcomeStatus,
        decimal? observedAdjustedClose,
        DateTimeOffset? outcomeAvailableAtUtc,
        ForecastEvaluationDisposition disposition,
        IEnumerable<ForecastEvaluationDiagnostic>? diagnostics,
        bool isRetrospective)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!Enum.IsDefined(forecastStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(forecastStatus), forecastStatus, "Unsupported forecast status.");
        }

        if (!Enum.IsDefined(outcomeStatus))
        {
            throw new ArgumentOutOfRangeException(nameof(outcomeStatus), outcomeStatus, "Unsupported outcome status.");
        }

        if (!isRetrospective && outcomeStatus == ForecastOutcomeStatus.RetrospectiveValue)
        {
            throw new ArgumentException("RetrospectiveValue outcomes are valid only through the retrospective evaluation entry point.", nameof(outcomeStatus));
        }

        if (!Enum.IsDefined(disposition))
        {
            throw new ArgumentOutOfRangeException(nameof(disposition), disposition, "Unsupported evaluation disposition.");
        }

        if (forecastStatus == ForecastStatus.Success)
        {
            if (!predictedAdjustedClose.HasValue || predictedAdjustedClose.Value <= 0)
            {
                throw new ArgumentException("A successful forecast requires a positive adjusted-close prediction.", nameof(predictedAdjustedClose));
            }
        }
        else if (predictedAdjustedClose.HasValue)
        {
            throw new ArgumentException("A non-successful forecast cannot contain a prediction.", nameof(predictedAdjustedClose));
        }

        if (originAdjustedClose.HasValue && originAdjustedClose.Value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(originAdjustedClose), originAdjustedClose, "Origin adjusted close must be positive when present.");
        }

        if (!isRetrospective && identity.OriginInformationCutoffUtc.HasValue != originAdjustedClose.HasValue)
        {
            throw new ArgumentException("Origin adjusted close and its information cutoff must be present together.", nameof(originAdjustedClose));
        }

        if (!isRetrospective && forecastStatus == ForecastStatus.Success && !identity.OriginInformationCutoffUtc.HasValue)
        {
            throw new ArgumentException("A successful forecast requires its point-in-time origin cutoff and adjusted close.", nameof(identity));
        }

        if (outcomeStatus == ForecastOutcomeStatus.Available)
        {
            if (!observedAdjustedClose.HasValue || observedAdjustedClose.Value <= 0 || !outcomeAvailableAtUtc.HasValue)
            {
                throw new ArgumentException("An available outcome requires a positive observed adjusted close and known availability.");
            }
        }
        else if (isRetrospective && outcomeStatus == ForecastOutcomeStatus.RetrospectiveValue)
        {
            if (!observedAdjustedClose.HasValue || observedAdjustedClose.Value <= 0 || outcomeAvailableAtUtc.HasValue)
            {
                throw new ArgumentException("A retrospective value requires a positive observed adjusted close and must not claim availability metadata.");
            }
        }
        else if (observedAdjustedClose.HasValue)
        {
            throw new ArgumentException("A non-available outcome cannot contain a scoreable observed price.", nameof(observedAdjustedClose));
        }

        if (outcomeStatus is ForecastOutcomeStatus.NotYetAvailable or ForecastOutcomeStatus.InvalidAdjustedClose
            && !outcomeAvailableAtUtc.HasValue)
        {
            throw new ArgumentException("This outcome status requires a known availability timestamp.", nameof(outcomeAvailableAtUtc));
        }

        if (outcomeStatus is ForecastOutcomeStatus.Missing or ForecastOutcomeStatus.AvailabilityUnknown
            && outcomeAvailableAtUtc.HasValue)
        {
            throw new ArgumentException("This outcome status cannot contain an availability timestamp.", nameof(outcomeAvailableAtUtc));
        }

        if (outcomeAvailableAtUtc.HasValue
            && (outcomeAvailableAtUtc.Value == default || outcomeAvailableAtUtc.Value.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Outcome availability must have UTC offset zero.", nameof(outcomeAvailableAtUtc));
        }

        ImmutableArray<ForecastEvaluationDiagnostic> copiedDiagnostics = diagnostics?.ToImmutableArray()
            ?? ImmutableArray<ForecastEvaluationDiagnostic>.Empty;
        if (copiedDiagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Evaluation diagnostics cannot contain null entries.", nameof(diagnostics));
        }

        Identity = identity;
        ForecastStatus = forecastStatus;
        PredictedAdjustedClose = predictedAdjustedClose;
        OriginAdjustedClose = originAdjustedClose;
        OutcomeStatus = outcomeStatus;
        ObservedAdjustedClose = observedAdjustedClose;
        OutcomeAvailableAtUtc = outcomeAvailableAtUtc;
        Disposition = disposition;
        Diagnostics = copiedDiagnostics;
        IsRetrospective = isRetrospective;
    }

    public static ForecastEvaluationInput CreateRetrospective(
        ForecastEvaluationIdentity identity,
        ForecastStatus forecastStatus,
        decimal? predictedAdjustedClose,
        decimal? originAdjustedClose,
        ForecastOutcomeStatus outcomeStatus,
        decimal? observedAdjustedClose,
        ForecastEvaluationDisposition disposition,
        IEnumerable<ForecastEvaluationDiagnostic>? diagnostics = null)
    {
        if (outcomeStatus is not ForecastOutcomeStatus.RetrospectiveValue
            and not ForecastOutcomeStatus.Missing
            and not ForecastOutcomeStatus.AvailabilityUnknown)
        {
            throw new ArgumentException("Retrospective inputs use only RetrospectiveValue, Missing, or AvailabilityUnknown outcomes.", nameof(outcomeStatus));
        }

        return new ForecastEvaluationInput(
            identity,
            forecastStatus,
            predictedAdjustedClose,
            originAdjustedClose,
            outcomeStatus,
            observedAdjustedClose,
            outcomeAvailableAtUtc: null,
            disposition,
            diagnostics,
            isRetrospective: true);
    }

    public ForecastEvaluationIdentity Identity { get; }

    public ForecastStatus ForecastStatus { get; }

    public decimal? PredictedAdjustedClose { get; }

    public decimal? OriginAdjustedClose { get; }

    public ForecastOutcomeStatus OutcomeStatus { get; }

    public decimal? ObservedAdjustedClose { get; }

    public DateTimeOffset? OutcomeAvailableAtUtc { get; }

    public ForecastEvaluationDisposition Disposition { get; }

    public ImmutableArray<ForecastEvaluationDiagnostic> Diagnostics { get; }

    internal bool IsRetrospective { get; }

    internal bool HasScoreableOutcome => OutcomeStatus == ForecastOutcomeStatus.Available
        || IsRetrospective && OutcomeStatus == ForecastOutcomeStatus.RetrospectiveValue;
}

public sealed record ForecastEvaluationRecord
{
    internal ForecastEvaluationRecord(
        ForecastEvaluationInput input,
        decimal? absoluteError,
        double? squaredError,
        ForecastPriceDirection? predictedDirection,
        ForecastPriceDirection? observedDirection,
        bool? directionallyCorrect)
    {
        ArgumentNullException.ThrowIfNull(input);
        bool shouldHaveErrors = input.ForecastStatus == ForecastStatus.Success
            && input.HasScoreableOutcome
            && input.Disposition == ForecastEvaluationDisposition.IncludedInEvaluationWindow;
        if (shouldHaveErrors != absoluteError.HasValue || shouldHaveErrors != squaredError.HasValue)
        {
            throw new ArgumentException("Price error fields must be present exactly for scoreable in-window rows.", nameof(absoluteError));
        }

        if (absoluteError.HasValue && (absoluteError.Value < 0 || !double.IsFinite(squaredError!.Value) || squaredError.Value < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteError), absoluteError, "Price errors must be finite and nonnegative.");
        }

        bool shouldHaveDirections = shouldHaveErrors && input.OriginAdjustedClose.HasValue;
        if (shouldHaveDirections != predictedDirection.HasValue
            || shouldHaveDirections != observedDirection.HasValue
            || (directionallyCorrect.HasValue && !shouldHaveDirections))
        {
            throw new ArgumentException("Directional fields must be present together for scoreable rows with an origin price.", nameof(directionallyCorrect));
        }

        Input = input;
        AbsoluteError = absoluteError;
        SquaredError = squaredError;
        PredictedDirection = predictedDirection;
        ObservedDirection = observedDirection;
        DirectionallyCorrect = directionallyCorrect;
    }

    public ForecastEvaluationInput Input { get; }

    public ForecastEvaluationIdentity Identity => Input.Identity;

    public ForecastStatus ForecastStatus => Input.ForecastStatus;

    public decimal? PredictedAdjustedClose => Input.PredictedAdjustedClose;

    public decimal? OriginAdjustedClose => Input.OriginAdjustedClose;

    public ForecastOutcomeStatus OutcomeStatus => Input.OutcomeStatus;

    public decimal? ObservedAdjustedClose => Input.ObservedAdjustedClose;

    public DateTimeOffset? OutcomeAvailableAtUtc => Input.OutcomeAvailableAtUtc;

    public ForecastEvaluationDisposition Disposition => Input.Disposition;

    public ImmutableArray<ForecastEvaluationDiagnostic> Diagnostics => Input.Diagnostics;

    public decimal? AbsoluteError { get; }

    public double? SquaredError { get; }

    public ForecastPriceDirection? PredictedDirection { get; }

    public ForecastPriceDirection? ObservedDirection { get; }

    public bool? DirectionallyCorrect { get; }

    public bool IsScoreable => AbsoluteError.HasValue;
}

public sealed record ForecastMetricResult
{
    public ForecastMetricResult(
        ForecastMetric metric,
        ForecastMetricCalculationStatus status,
        double? value,
        decimal? exactPriceValue,
        int? numerator,
        int denominator)
    {
        if (!Enum.IsDefined(metric) || !Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(metric), "Metric and calculation status must be supported.");
        }

        if (denominator < 0 || (numerator.HasValue && (numerator.Value < 0 || numerator.Value > denominator)))
        {
            throw new ArgumentOutOfRangeException(nameof(denominator), denominator, "Metric counts must be nonnegative and numerator cannot exceed denominator.");
        }

        if (status == ForecastMetricCalculationStatus.Calculated)
        {
            if (!value.HasValue || !double.IsFinite(value.Value))
            {
                throw new ArgumentException("A calculated metric requires a finite value.", nameof(value));
            }
        }
        else if (value.HasValue || exactPriceValue.HasValue)
        {
            throw new ArgumentException("An unavailable metric cannot contain a numeric value.", nameof(value));
        }

        if (exactPriceValue.HasValue && (metric != ForecastMetric.MeanAbsoluteError || exactPriceValue.Value < 0))
        {
            throw new ArgumentException("Only MAE can carry an exact nonnegative price value.", nameof(exactPriceValue));
        }

        Metric = metric;
        Status = status;
        Value = value;
        ExactPriceValue = exactPriceValue;
        Numerator = numerator;
        Denominator = denominator;
    }

    public ForecastMetric Metric { get; }

    public ForecastMetricCalculationStatus Status { get; }

    public double? Value { get; }

    public decimal? ExactPriceValue { get; }

    public int? Numerator { get; }

    public int Denominator { get; }
}

public sealed record ForecastBaselineComparison
{
    public ForecastBaselineComparison(
        ForecastMetricResult relativeMae,
        int modelScoreableRows,
        int naiveScoreableRows,
        int matchedRows,
        int modelForecastFailuresExcluded,
        int naiveForecastFailuresExcluded,
        int modelOtherUnmatchedRows,
        int naiveOtherUnmatchedRows,
        decimal? modelMatchedMae,
        decimal? naiveMatchedMae)
    {
        ArgumentNullException.ThrowIfNull(relativeMae);
        if (relativeMae.Metric != ForecastMetric.RelativeMaeVsNaive
            || modelScoreableRows < 0
            || naiveScoreableRows < 0
            || matchedRows < 0
            || matchedRows > modelScoreableRows
            || matchedRows > naiveScoreableRows
            || modelForecastFailuresExcluded < 0
            || naiveForecastFailuresExcluded < 0
            || modelOtherUnmatchedRows < 0
            || naiveOtherUnmatchedRows < 0
            || (modelMatchedMae.HasValue && modelMatchedMae.Value < 0)
            || (naiveMatchedMae.HasValue && naiveMatchedMae.Value < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(matchedRows), "Matched-baseline coverage and error values must be nonnegative and internally consistent.");
        }

        RelativeMae = relativeMae;
        ModelScoreableRows = modelScoreableRows;
        NaiveScoreableRows = naiveScoreableRows;
        MatchedRows = matchedRows;
        ModelForecastFailuresExcluded = modelForecastFailuresExcluded;
        NaiveForecastFailuresExcluded = naiveForecastFailuresExcluded;
        ModelOtherUnmatchedRows = modelOtherUnmatchedRows;
        NaiveOtherUnmatchedRows = naiveOtherUnmatchedRows;
        ModelMatchedMae = modelMatchedMae;
        NaiveMatchedMae = naiveMatchedMae;
    }

    public ForecastMetricResult RelativeMae { get; }

    public int ModelScoreableRows { get; }

    public int NaiveScoreableRows { get; }

    public int MatchedRows { get; }

    public int ModelForecastFailuresExcluded { get; }

    public int NaiveForecastFailuresExcluded { get; }

    public int ModelOtherUnmatchedRows { get; }

    public int NaiveOtherUnmatchedRows { get; }

    public decimal? ModelMatchedMae { get; }

    public decimal? NaiveMatchedMae { get; }
}

public sealed record ForecastEvaluationAggregate
{
    public ForecastEvaluationAggregate(
        ForecastEvaluationWindowIdentity evaluationWindowIdentity,
        string instrumentId,
        ForecastModelIdentity modelIdentity,
        CanonicalJsonConfiguration modelConfiguration,
        int horizonTradingDays,
        IEnumerable<ForecastMetricResult> metrics,
        ForecastBaselineComparison baselineComparison,
        int totalPlannedForecastRows,
        int successfulForecastRows,
        int failedForecastRows,
        int outcomesAvailable,
        int outcomesMissing,
        int outcomesNotYetAvailable,
        int outcomesAvailabilityUnknown,
        int outcomesInvalid,
        int scoreableRows,
        int rowsExcludedFromEvaluationWindow,
        int directionallyScoreableRows,
        int matchedNaiveComparisonRows)
    {
        ArgumentNullException.ThrowIfNull(evaluationWindowIdentity);
        ArgumentException.ThrowIfNullOrWhiteSpace(instrumentId);
        ArgumentNullException.ThrowIfNull(modelIdentity);
        ArgumentNullException.ThrowIfNull(modelConfiguration);
        ArgumentNullException.ThrowIfNull(metrics);
        ArgumentNullException.ThrowIfNull(baselineComparison);
        if (horizonTradingDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(horizonTradingDays), horizonTradingDays, "Horizon must be positive.");
        }

        int[] counts =
        [
            totalPlannedForecastRows,
            successfulForecastRows,
            failedForecastRows,
            outcomesAvailable,
            outcomesMissing,
            outcomesNotYetAvailable,
            outcomesAvailabilityUnknown,
            outcomesInvalid,
            scoreableRows,
            rowsExcludedFromEvaluationWindow,
            directionallyScoreableRows,
            matchedNaiveComparisonRows
        ];
        if (counts.Any(count => count < 0)
            || successfulForecastRows + failedForecastRows != totalPlannedForecastRows
            || scoreableRows > successfulForecastRows
            || scoreableRows > outcomesAvailable
            || directionallyScoreableRows > scoreableRows
            || matchedNaiveComparisonRows > scoreableRows
            || rowsExcludedFromEvaluationWindow > totalPlannedForecastRows)
        {
            throw new ArgumentOutOfRangeException(nameof(totalPlannedForecastRows), "Evaluation aggregate counts are inconsistent.");
        }

        ImmutableArray<ForecastMetricResult> copiedMetrics = metrics.OrderBy(metric => metric.Metric).ToImmutableArray();
        if (copiedMetrics.Select(metric => metric.Metric).Distinct().Count() != copiedMetrics.Length)
        {
            throw new ArgumentException("Aggregate metric results must be unique.", nameof(metrics));
        }

        EvaluationWindowIdentity = evaluationWindowIdentity;
        InstrumentId = instrumentId.Trim();
        ModelIdentity = modelIdentity;
        ModelConfiguration = modelConfiguration;
        HorizonTradingDays = horizonTradingDays;
        Metrics = copiedMetrics;
        BaselineComparison = baselineComparison;
        TotalPlannedForecastRows = totalPlannedForecastRows;
        SuccessfulForecastRows = successfulForecastRows;
        FailedForecastRows = failedForecastRows;
        OutcomesAvailable = outcomesAvailable;
        OutcomesMissing = outcomesMissing;
        OutcomesNotYetAvailable = outcomesNotYetAvailable;
        OutcomesAvailabilityUnknown = outcomesAvailabilityUnknown;
        OutcomesInvalid = outcomesInvalid;
        ScoreableRows = scoreableRows;
        RowsExcludedFromEvaluationWindow = rowsExcludedFromEvaluationWindow;
        DirectionallyScoreableRows = directionallyScoreableRows;
        MatchedNaiveComparisonRows = matchedNaiveComparisonRows;
    }

    public ForecastEvaluationWindowIdentity EvaluationWindowIdentity { get; }

    public string InstrumentId { get; }

    public ForecastModelIdentity ModelIdentity { get; }

    public CanonicalJsonConfiguration ModelConfiguration { get; }

    public int HorizonTradingDays { get; }

    public ImmutableArray<ForecastMetricResult> Metrics { get; }

    public ForecastBaselineComparison BaselineComparison { get; }

    public int TotalPlannedForecastRows { get; }

    public int SuccessfulForecastRows { get; }

    public int FailedForecastRows { get; }

    public int OutcomesAvailable { get; }

    public int OutcomesMissing { get; }

    public int OutcomesNotYetAvailable { get; }

    public int OutcomesAvailabilityUnknown { get; }

    public int OutcomesInvalid { get; }

    public int ScoreableRows { get; }

    public int RowsExcludedFromEvaluationWindow { get; }

    public int DirectionallyScoreableRows { get; }

    public int MatchedNaiveComparisonRows { get; }
}

public sealed record ForecastEvaluationCalculationResult
{
    public ForecastEvaluationCalculationResult(
        ForecastEvaluationStatus status,
        ForecastEvaluationWindowIdentity evaluationWindowIdentity,
        IEnumerable<ForecastEvaluationRecord> records,
        IEnumerable<ForecastEvaluationAggregate> aggregates,
        IEnumerable<ForecastEvaluationDiagnostic>? diagnostics = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported evaluation status.");
        }

        ArgumentNullException.ThrowIfNull(evaluationWindowIdentity);
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(aggregates);
        ImmutableArray<ForecastEvaluationRecord> copiedRecords = records.ToImmutableArray();
        ImmutableArray<ForecastEvaluationAggregate> copiedAggregates = aggregates.ToImmutableArray();
        if (copiedRecords.Any(record => record is null) || copiedAggregates.Any(aggregate => aggregate is null))
        {
            throw new ArgumentException("Evaluation results cannot contain null rows or aggregates.");
        }

        ImmutableArray<ForecastEvaluationDiagnostic> copiedDiagnostics = diagnostics?.ToImmutableArray()
            ?? ImmutableArray<ForecastEvaluationDiagnostic>.Empty;
        if (copiedDiagnostics.Any(diagnostic => diagnostic is null))
        {
            throw new ArgumentException("Evaluation diagnostics cannot contain null entries.", nameof(diagnostics));
        }

        Status = status;
        EvaluationWindowIdentity = evaluationWindowIdentity;
        Records = copiedRecords;
        Aggregates = copiedAggregates;
        Diagnostics = copiedDiagnostics;
    }

    public ForecastEvaluationStatus Status { get; }

    public ForecastEvaluationWindowIdentity EvaluationWindowIdentity { get; }

    public ImmutableArray<ForecastEvaluationRecord> Records { get; }

    public ImmutableArray<ForecastEvaluationAggregate> Aggregates { get; }

    public ImmutableArray<ForecastEvaluationDiagnostic> Diagnostics { get; }
}
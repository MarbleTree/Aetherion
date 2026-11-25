using System.Collections.Immutable;
using Aetherion.Analysis.Contracts;
using Aetherion.Analysis.TensorSpace;
using Aetherion.MarketData.Validation;
using TensorSpace.Core.Execution;

namespace Aetherion.Application.Research.Historical;

public sealed record SignalTransformationRequest
{
    public SignalTransformationRequest(ObservationDomainPreparationRequest preparation)
        : this(preparation, SignalTransformationConfiguration.Identity)
    {
    }

    public SignalTransformationRequest(
        ObservationDomainPreparationRequest preparation,
        SignalTransformationConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(configuration);
        Preparation = preparation;
        Configuration = configuration;
    }

    public ObservationDomainPreparationRequest Preparation { get; }

    public SignalTransformationConfiguration Configuration { get; }
}

public sealed class SignalTransformationWorkflowResult
{
    internal SignalTransformationWorkflowResult(
        SignalTransformationStatus status,
        SignalTransformationResult? result,
        ObservationDomainPreparationResult? preparationResult,
        IEnumerable<SignalTransformationDiagnostic> diagnostics)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(diagnostics);
        if ((status == SignalTransformationStatus.Succeeded) != (result is not null))
        {
            throw new ArgumentException("Only a successful transformation workflow result may contain a complete signal.", nameof(result));
        }

        if (result is not null
            && (preparationResult?.Status != ObservationDomainPreparationStatus.Ready
                || !ReferenceEquals(preparationResult.Series, result.OriginalSeries)))
        {
            throw new ArgumentException("A successful transformation must reference the exact accepted observation-preparation result.", nameof(preparationResult));
        }

        Status = status;
        Result = result;
        PreparationResult = preparationResult;
        PreparationStatus = preparationResult?.Status;
        SourceQualityDiagnostics = preparationResult?.SourceQualityDiagnostics ?? [];
        Diagnostics = ImmutableArray.CreateRange(diagnostics);
    }

    public SignalTransformationStatus Status { get; }

    public bool Succeeded => Status == SignalTransformationStatus.Succeeded;

    public SignalTransformationResult? Result { get; }

    public ObservationDomainPreparationStatus? PreparationStatus { get; }

    public ObservationDomainPreparationResult? PreparationResult { get; }

    public ImmutableArray<MarketDataDiagnostic> SourceQualityDiagnostics { get; }

    public ImmutableArray<SignalTransformationDiagnostic> Diagnostics { get; }
}

public sealed class SignalTransformationWorkflow
{
    private readonly ObservationDomainPreparationWorkflow preparationWorkflow;
    private readonly Action<string, CancellationToken>? cancellationCheckpoint;

    public SignalTransformationWorkflow()
        : this(new ObservationDomainPreparationWorkflow())
    {
    }

    internal SignalTransformationWorkflow(
        ObservationDomainPreparationWorkflow preparationWorkflow,
        Action<string, CancellationToken>? cancellationCheckpoint = null)
    {
        ArgumentNullException.ThrowIfNull(preparationWorkflow);
        this.preparationWorkflow = preparationWorkflow;
        this.cancellationCheckpoint = cancellationCheckpoint;
    }

    public async Task<SignalTransformationWorkflowResult> ExecuteAsync(
        SignalTransformationRequest request,
        NumericContext numericContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(numericContext);
        using CancellationTokenSource? linkedCancellation = CreateLinkedCancellationSource(
            cancellationToken,
            numericContext.CancellationToken);
        CancellationToken effectiveCancellationToken = linkedCancellation?.Token
            ?? (cancellationToken.CanBeCanceled ? cancellationToken : numericContext.CancellationToken);
        CheckCancellation(effectiveCancellationToken, "before-preparation");

        ObservationDomainPreparationRequest preparationRequest = request.Preparation;
        int requiredWarmupCount;
        try
        {
            requiredWarmupCount = request.Configuration.RequiredWarmupObservationCount(preparationRequest.WindowPolicy);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            return Failure(
                SignalTransformationStatus.InvalidConfiguration,
                "aetherion.a2.signal_transformation.configuration_invalid",
                exception.Message);
        }

        if (preparationRequest.WarmupObservationCount != requiredWarmupCount)
        {
            return Failure(
                SignalTransformationStatus.InvalidConfiguration,
                "aetherion.a2.signal_transformation.warmup_configuration_mismatch",
                $"The effective transformation requires {requiredWarmupCount} external warm-up observations, but the preparation request declares {preparationRequest.WarmupObservationCount}.");
        }

        if (preparationRequest.WindowPolicy == ObservationWindowPolicy.RollingObservationCount
            && preparationRequest.RollingObservationCount.HasValue
            && (long)preparationRequest.RollingObservationCount.Value + requiredWarmupCount
                > ObservationDomainResourcePolicy.MaximumPreparedObservationCount)
        {
            return Failure(
                SignalTransformationStatus.ResourceBudgetFailure,
                "aetherion.a2.signal_transformation.preparation_resource_limit",
                $"Combined fitting and warm-up input may not exceed {ObservationDomainResourcePolicy.MaximumPreparedObservationCount} observations.");
        }

        ObservationDomainPreparationResult preparation = await preparationWorkflow
            .PrepareAsync(preparationRequest, effectiveCancellationToken)
            .ConfigureAwait(false);
        CheckCancellation(effectiveCancellationToken, "after-preparation");
        if (!preparation.Succeeded)
        {
            SignalTransformationStatus preparationFailureStatus = preparation.Status is
                ObservationDomainPreparationStatus.InsufficientHistory
                or ObservationDomainPreparationStatus.InsufficientWarmup
                    ? SignalTransformationStatus.InsufficientHistory
                    : SignalTransformationStatus.PreparationFailed;
            ImmutableArray<SignalTransformationDiagnostic> preparationDiagnostics = preparation.Diagnostics
                .Select(diagnostic => new SignalTransformationDiagnostic(
                    diagnostic.Code,
                    diagnostic.Message,
                    diagnostic.Severity == ObservationDomainDiagnosticSeverity.Warning
                        ? SignalTransformationDiagnosticSeverity.Warning
                        : SignalTransformationDiagnosticSeverity.Error))
                .ToImmutableArray();
            return new SignalTransformationWorkflowResult(
                preparationFailureStatus,
                null,
                preparation,
                preparationDiagnostics);
        }

        ObservationDomainSeries series = preparation.Series!;
        if ((long)series.FittingValues.Length + series.WarmupValues.Length
            > ObservationDomainResourcePolicy.MaximumPreparedObservationCount)
        {
            return new SignalTransformationWorkflowResult(
                SignalTransformationStatus.ResourceBudgetFailure,
                null,
                preparation,
                [new SignalTransformationDiagnostic(
                    "aetherion.a2.signal_transformation.preparation_resource_limit",
                    $"Combined fitting and warm-up input may not exceed {ObservationDomainResourcePolicy.MaximumPreparedObservationCount} observations.",
                    SignalTransformationDiagnosticSeverity.Error)]);
        }

        CheckCancellation(effectiveCancellationToken, "before-transformation");
        SignalTransformationAdapterResult transformation = TensorSpaceSignalTransformationAdapter.Transform(
            series,
            request.Configuration,
            numericContext,
            effectiveCancellationToken);
        SignalTransformationWorkflowResult workflowResult = new(
            transformation.Status,
            transformation.Result,
            preparation,
            transformation.Diagnostics);
        if (workflowResult.Succeeded)
        {
            CheckCancellation(effectiveCancellationToken, "before-success-publication");
        }

        return workflowResult;
    }

    private static SignalTransformationWorkflowResult Failure(
        SignalTransformationStatus status,
        string code,
        string message) =>
        new(
            status,
            null,
            null,
            [new SignalTransformationDiagnostic(code, message, SignalTransformationDiagnosticSeverity.Error)]);

    private static CancellationTokenSource? CreateLinkedCancellationSource(
        CancellationToken requestToken,
        CancellationToken contextToken)
    {
        if (requestToken.CanBeCanceled
            && contextToken.CanBeCanceled
            && requestToken != contextToken)
        {
            return CancellationTokenSource.CreateLinkedTokenSource(requestToken, contextToken);
        }

        return null;
    }

    private void CheckCancellation(CancellationToken cancellationToken, string checkpoint)
    {
        cancellationCheckpoint?.Invoke(checkpoint, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }
}
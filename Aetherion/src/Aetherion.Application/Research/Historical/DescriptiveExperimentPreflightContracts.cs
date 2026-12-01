using System.Collections.Immutable;
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;

namespace Aetherion.Application.Research.Historical;

public enum DescriptiveExperimentPreflightStatus
{
    Completed = 0,
    InvalidRequest = 1,
    ImportUnavailable = 2,
    ImportCorrupt = 3,
    SourceRejected = 4,
    UnsupportedCalendar = 5,
    SourceIdentityMismatch = 6,
    ResourceLimit = 7,
    FittingSupportIntegrityFailure = 8,
}

public sealed class DescriptiveExperimentPreflightRequest
{
    public DescriptiveExperimentPreflightRequest(
        string historicalDataStoreDirectory,
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentResourcePolicy? effectiveResourcePolicy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historicalDataStoreDirectory);
        HistoricalDataStoreDirectory = historicalDataStoreDirectory;
        ArgumentNullException.ThrowIfNull(specification);
        Specification = specification;
        EffectiveResourcePolicy = effectiveResourcePolicy ?? specification.ResourcePolicy;
    }

    public string HistoricalDataStoreDirectory { get; }
    public DescriptiveExperimentSpecification Specification { get; }
    public DescriptiveExperimentResourcePolicy EffectiveResourcePolicy { get; }
}

public sealed class DescriptiveExperimentPreflightResult
{
    private const int MaximumDiagnosticCodes = 64;

    internal DescriptiveExperimentPreflightResult(
        DescriptiveExperimentPreflightStatus status,
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentCohort? cohort,
        IEnumerable<string> diagnosticCodes,
        DescriptiveExperimentPreflightExecutionContext? executionContext = null)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(diagnosticCodes);
        if ((status == DescriptiveExperimentPreflightStatus.Completed) != (cohort is not null)
            || (status == DescriptiveExperimentPreflightStatus.Completed) != (executionContext is not null)
            || (cohort is not null && (!ReferenceEquals(cohort.Specification, specification)
                || cohort.SpecificationIdentity != specification.SpecificationIdentity)))
        {
            throw new ArgumentException("Only a completed preflight may contain a cohort matching its specification.", nameof(cohort));
        }

        ImmutableArray<string>.Builder diagnostics = ImmutableArray.CreateBuilder<string>();
        int consumedDiagnosticCodes = 0;
        foreach (string code in diagnosticCodes)
        {
            if (consumedDiagnosticCodes++ >= MaximumDiagnosticCodes)
            {
                throw new ArgumentException("Preflight diagnostic codes exceed the bounded limit.", nameof(diagnosticCodes));
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(code);
            if (!diagnostics.Contains(code)) diagnostics.Add(code);
        }

        if (status == DescriptiveExperimentPreflightStatus.Completed && diagnostics.Count != 0)
        {
            throw new ArgumentException("Completed preflight results cannot contain fatal diagnostics.", nameof(diagnosticCodes));
        }

        Status = status;
        Specification = specification;
        Cohort = cohort;
        DiagnosticCodes = diagnostics.ToImmutable();
        ExecutionContext = executionContext;
    }

    public DescriptiveExperimentPreflightStatus Status { get; }
    public bool Succeeded => Status == DescriptiveExperimentPreflightStatus.Completed;
    public DescriptiveExperimentSpecification Specification { get; }
    public DescriptiveExperimentCohort? Cohort { get; }
    public ImmutableArray<string> DiagnosticCodes { get; }
    internal DescriptiveExperimentPreflightExecutionContext? ExecutionContext { get; }

    internal static DescriptiveExperimentPreflightResult Completed(
        DescriptiveExperimentSpecification specification,
        DescriptiveExperimentCohort cohort,
        DescriptiveExperimentPreflightExecutionContext executionContext) =>
        new(DescriptiveExperimentPreflightStatus.Completed, specification, cohort, [], executionContext);

    internal static DescriptiveExperimentPreflightResult Failure(
        DescriptiveExperimentPreflightStatus status,
        DescriptiveExperimentSpecification specification,
        string diagnosticCode) =>
        new(status, specification, null, [diagnosticCode]);
}

internal sealed class DescriptiveExperimentPreflightExecutionContext(
    string historicalDataStoreDirectory,
    Aetherion.Application.HistoricalData.HistoricalDatasetStoredImport imported,
    HistoricalResearchDataset dataset)
{
    public string HistoricalDataStoreDirectory { get; } = historicalDataStoreDirectory;
    public Aetherion.Application.HistoricalData.HistoricalDatasetStoredImport Imported { get; } = imported;
    public HistoricalResearchDataset Dataset { get; } = dataset;
}

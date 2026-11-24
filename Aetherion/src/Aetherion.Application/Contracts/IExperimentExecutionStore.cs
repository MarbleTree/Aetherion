using System.Collections.Immutable;
using Aetherion.Research.Contracts;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Application.Contracts;

public interface IExperimentExecutionStore
{
    Task SaveAsync(ExperimentExecutionRecord record, CancellationToken cancellationToken);

    Task<ExperimentExecutionRecord> GetAsync(ExperimentExecutionId executionId, CancellationToken cancellationToken);

    Task<ImmutableArray<ExperimentExecutionRecord>> ListBySpecificationFingerprintAsync(
        ExperimentSpecificationFingerprint specificationFingerprint,
        CancellationToken cancellationToken);

    Task UpdateAsync(
        ExperimentExecutionRecord record,
        int expectedRevision,
        CancellationToken cancellationToken);
}
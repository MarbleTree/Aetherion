using Aetherion.Research.Contracts;

namespace Aetherion.Application.Contracts;

public sealed class ExperimentExecutionNotFoundException : IOException
{
    public ExperimentExecutionNotFoundException(ExperimentExecutionId executionId)
        : base($"Experiment execution '{executionId}' was not found.")
    {
        ExecutionId = executionId;
    }

    public ExperimentExecutionId ExecutionId { get; }
}

public sealed class DuplicateExperimentExecutionException : IOException
{
    public DuplicateExperimentExecutionException(ExperimentExecutionId executionId, Exception? innerException = null)
        : base($"Experiment execution '{executionId}' already exists.", innerException)
    {
        ExecutionId = executionId;
    }

    public ExperimentExecutionId ExecutionId { get; }
}

public sealed class ExperimentExecutionConcurrencyException : IOException
{
    public ExperimentExecutionConcurrencyException(ExperimentExecutionId executionId, int expectedRevision, int actualRevision)
        : base($"Experiment execution '{executionId}' revision conflict; expected {expectedRevision}, found {actualRevision}.")
    {
        ExecutionId = executionId;
        ExpectedRevision = expectedRevision;
        ActualRevision = actualRevision;
    }

    public ExperimentExecutionId ExecutionId { get; }

    public int ExpectedRevision { get; }

    public int ActualRevision { get; }
}

public sealed class UnsupportedExperimentStoreSchemaException : IOException
{
    public UnsupportedExperimentStoreSchemaException(int schemaVersion)
        : base($"Experiment store schema version {schemaVersion} is not supported.")
    {
        SchemaVersion = schemaVersion;
    }

    public int SchemaVersion { get; }
}

public sealed class CorruptExperimentStoreRecordException : IOException
{
    public CorruptExperimentStoreRecordException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
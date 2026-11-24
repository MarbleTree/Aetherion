namespace Aetherion.Research.Contracts;

public readonly record struct ExperimentExecutionId
{
    public ExperimentExecutionId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new ArgumentException("Execution ID cannot be empty.", nameof(value));
        }

        Value = value;
    }

    public Guid Value { get; }

    public static ExperimentExecutionId New() => new(Guid.NewGuid());

    public static ExperimentExecutionId Parse(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (!Guid.TryParseExact(value, "N", out Guid parsed))
        {
            throw new FormatException("Execution ID must be a 32-character hexadecimal GUID.");
        }

        return new ExperimentExecutionId(parsed);
    }

    public override string ToString() => Value.ToString("N");
}
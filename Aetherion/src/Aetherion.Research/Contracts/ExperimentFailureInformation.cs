namespace Aetherion.Research.Contracts;

public sealed record ExperimentFailureInformation
{
    public ExperimentFailureInformation(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        string normalizedCode = code.Trim();
        string normalizedMessage = message.Trim();
        if (normalizedCode.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not '.' and not '-' and not '_' and not ':'))
        {
            throw new ArgumentException("Failure code must be a stable ASCII identifier.", nameof(code));
        }

        if (normalizedMessage.Any(char.IsControl))
        {
            throw new ArgumentException("Failure message cannot contain control characters.", nameof(message));
        }

        Code = normalizedCode;
        Message = normalizedMessage;
    }

    public string Code { get; }

    public string Message { get; }
}
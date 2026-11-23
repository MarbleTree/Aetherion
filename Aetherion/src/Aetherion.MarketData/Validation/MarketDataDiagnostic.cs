namespace Aetherion.MarketData.Validation;

public sealed record MarketDataDiagnostic
{
    public MarketDataDiagnostic(
        string code,
        MarketDataDiagnosticSeverity severity,
        string message,
        DateOnly? sessionDate = null,
        int? rowNumber = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), severity, "Unsupported diagnostic severity.");
        }

        if (rowNumber is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rowNumber), rowNumber, "Row number must be positive.");
        }

        Code = code.Trim();
        Severity = severity;
        Message = message.Trim();
        SessionDate = sessionDate;
        RowNumber = rowNumber;
    }

    public string Code { get; }

    public MarketDataDiagnosticSeverity Severity { get; }

    public string Message { get; }

    public DateOnly? SessionDate { get; }

    public int? RowNumber { get; }
}
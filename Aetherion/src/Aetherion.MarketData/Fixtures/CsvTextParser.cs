using System.Text;
using Aetherion.MarketData.Validation;

namespace Aetherion.MarketData.Fixtures;

internal static class CsvTextParser
{
    public static CsvParseResult ParseRecords(string text, CancellationToken cancellationToken)
    {
        List<CsvRecord> records = [];
        List<MarketDataDiagnostic> diagnostics = [];
        int index = 0;
        int physicalLine = 1;

        while (index < text.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int recordStartLine = physicalLine;
            List<string> fields = [];
            StringBuilder field = new();
            CsvFieldState state = CsvFieldState.Start;
            bool invalidRecord = false;
            bool ended = false;

            while (index < text.Length && !ended)
            {
                char character = text[index];
                if (state == CsvFieldState.Quoted)
                {
                    if (character == '"')
                    {
                        if (index + 1 < text.Length && text[index + 1] == '"')
                        {
                            field.Append('"');
                            index += 2;
                        }
                        else
                        {
                            state = CsvFieldState.AfterQuote;
                            index++;
                        }
                    }
                    else if (IsNewline(character))
                    {
                        int newlineLength = NewlineLength(text, index);
                        field.Append('\n');
                        index += newlineLength;
                        physicalLine++;
                    }
                    else
                    {
                        field.Append(character);
                        index++;
                    }

                    continue;
                }

                if (IsNewline(character))
                {
                    fields.Add(field.ToString());
                    index += NewlineLength(text, index);
                    physicalLine++;
                    ended = true;
                    continue;
                }

                if (character == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    state = CsvFieldState.Start;
                    index++;
                    continue;
                }

                if (state == CsvFieldState.Start && character == '"')
                {
                    state = CsvFieldState.Quoted;
                    index++;
                    continue;
                }

                if (state == CsvFieldState.AfterQuote)
                {
                    invalidRecord = true;
                    state = CsvFieldState.Unquoted;
                    index++;
                    continue;
                }

                if (character == '"')
                {
                    invalidRecord = true;
                }

                field.Append(character);
                state = CsvFieldState.Unquoted;
                index++;
            }

            if (!ended)
            {
                if (state == CsvFieldState.Quoted)
                {
                    diagnostics.Add(new MarketDataDiagnostic(
                        "csv.malformed_quotes",
                        MarketDataDiagnosticSeverity.Error,
                        "Quoted field was not terminated before end of file.",
                        rowNumber: recordStartLine));
                    break;
                }

                fields.Add(field.ToString());
            }

            if (invalidRecord)
            {
                diagnostics.Add(new MarketDataDiagnostic(
                    "csv.malformed_quotes",
                    MarketDataDiagnosticSeverity.Error,
                    "Quote found outside a properly quoted CSV field.",
                    rowNumber: recordStartLine));
            }
            else
            {
                records.Add(new CsvRecord(fields, recordStartLine));
            }
        }

        return new CsvParseResult(records, diagnostics);
    }

    private static bool IsNewline(char character) => character is '\r' or '\n';

    private static int NewlineLength(string text, int index) =>
        text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;

    private enum CsvFieldState
    {
        Start,
        Unquoted,
        Quoted,
        AfterQuote
    }

    internal sealed record CsvRecord(List<string> Fields, int StartLine);

    internal sealed record CsvParseResult(List<CsvRecord> Records, List<MarketDataDiagnostic> Diagnostics);
}

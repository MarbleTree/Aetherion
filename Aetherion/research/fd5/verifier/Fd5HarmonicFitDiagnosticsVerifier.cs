using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;

namespace Aetherion.FD5.Verifier;

public sealed record Fd5FitDiagnosticEvidence(
    string FitId,
    string ConfigurationId,
    string SelectionId,
    string FrequencySource,
    string FrequencyListJson,
    string SourceRepresentationId,
    int? SampleCount,
    int? ParameterCount,
    bool IncludeLinearTrend,
    string IllConditioningPolicy,
    string SingularValueRetention,
    string? DesignConvention,
    double? RankTolerance,
    int? NumericalRank,
    double? MinimumSingularValue,
    double? MaximumSingularValue,
    double? ConditionNumber,
    string? SingularValuesJson,
    string SourceSeriesSha256,
    string AttemptStatus,
    string? FailureStage,
    string? FailureCode);

public static class Fd5HarmonicFitDiagnosticsVerifier
{
    private const double MachineEpsilon = 2.2204460492503130808472633361816e-16;
    private const double RejectionBoundary = 67_108_864d;

    public static void Validate(
        Fd5FitDiagnosticEvidence row,
        IReadOnlyList<double> untaperedResidual,
        IReadOnlyList<string> expectedOrderedFrequencyTokens,
        string expectedConfigurationId,
        string expectedSelectionId,
        string expectedFrequencySource,
        string expectedSourceRepresentationId)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(untaperedResidual);
        ArgumentNullException.ThrowIfNull(expectedOrderedFrequencyTokens);
        if (row.ConfigurationId != expectedConfigurationId
            || row.SelectionId != expectedSelectionId
            || row.FrequencySource != expectedFrequencySource
            || row.SourceRepresentationId != expectedSourceRepresentationId)
        {
            throw new InvalidDataException("Fit diagnostic provenance does not match the independently supplied configuration, selector, frequency source, and residual representation.");
        }

        string[] recordedTokens = ReadCompactStringArray(row.FrequencyListJson, "frequency_list_json");
        if (!recordedTokens.SequenceEqual(expectedOrderedFrequencyTokens, StringComparer.Ordinal))
        {
            throw new InvalidDataException("Fit diagnostic ordered rational frequencies differ from the frozen input.");
        }

        if (row.IncludeLinearTrend
            || row.IllConditioningPolicy != "Reject"
            || row.SingularValueRetention != "FullArray")
        {
            throw new InvalidDataException("Fit diagnostic options differ from the frozen T2.6 contract.");
        }

        if (row.SampleCount != untaperedResidual.Count)
        {
            throw new InvalidDataException("Fit diagnostic sample count does not equal the exact residual support length.");
        }

        int expectedParameters = checked(1 + (2 * recordedTokens.Length));
        if (row.ParameterCount != expectedParameters)
        {
            throw new InvalidDataException("Fit diagnostic parameter count does not match the intercept-plus-harmonics design.");
        }

        string expectedSourceHash = HashResidualIndependently(untaperedResidual);
        if (!string.Equals(row.SourceSeriesSha256, expectedSourceHash, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("Fit diagnostic source digest does not match the binary64 little-endian residual samples.");
        }

        bool succeeded = row.AttemptStatus == "Succeeded";
        if (succeeded)
        {
            if (row.FailureStage is not null || row.FailureCode is not null)
            {
                throw new InvalidDataException("A successful fit cannot carry a failure stage or code.");
            }
        }
        else if (row.AttemptStatus != "Rejected" || string.IsNullOrWhiteSpace(row.FailureStage) || string.IsNullOrWhiteSpace(row.FailureCode))
        {
            throw new InvalidDataException("A rejected fit must preserve its distinct Attempt failure stage and code.");
        }

        if (row.SingularValuesJson is null)
        {
            if (succeeded || row.DesignConvention is not null || row.RankTolerance is not null
                || row.NumericalRank is not null || row.MinimumSingularValue is not null
                || row.MaximumSingularValue is not null || row.ConditionNumber is not null)
            {
                throw new InvalidDataException("Fit diagnostic fields are absent inconsistently with the Attempt stage.");
            }

            return;
        }

        double[] singularValues = ReadCompactDoubleArray(row.SingularValuesJson, "singular_values_json");
        if (singularValues.Length != expectedParameters || singularValues.Any(value => !double.IsFinite(value) || value < 0))
        {
            throw new InvalidDataException("Fit diagnostic singular-value array is incomplete, non-finite, or negative.");
        }

        VerifyNormalizedDesignSingularValues(untaperedResidual.Count, recordedTokens, singularValues);

        double minimum = singularValues.Min();
        double maximum = singularValues.Max();
        if (row.MinimumSingularValue != minimum || row.MaximumSingularValue != maximum)
        {
            throw new InvalidDataException("Fit diagnostic extrema do not match the exact stored singular-value vector.");
        }

        if (row.DesignConvention is not null && row.DesignConvention != "ColumnNormalized")
        {
            throw new InvalidDataException("Fit diagnostic design convention is not ColumnNormalized.");
        }

        if (row.RankTolerance.HasValue || row.NumericalRank.HasValue)
        {
            double computedTolerance = Math.Max(untaperedResidual.Count, expectedParameters) * MachineEpsilon * maximum;
            if (row.RankTolerance != computedTolerance
                || row.NumericalRank != singularValues.Count(value => value > computedTolerance))
            {
                throw new InvalidDataException("Fit diagnostic rank tolerance or numerical rank does not reconcile with the full returned vector.");
            }
        }

        if (row.ConditionNumber.HasValue)
        {
            if (minimum <= 0 || row.ConditionNumber != maximum / minimum)
            {
                throw new InvalidDataException("Fit diagnostic condition number does not reconcile with the singular-value extrema.");
            }
        }

        if (succeeded
            && (row.DesignConvention != "ColumnNormalized"
                || !row.RankTolerance.HasValue
                || row.NumericalRank != expectedParameters
                || !row.ConditionNumber.HasValue
                || row.ConditionNumber > RejectionBoundary))
        {
            throw new InvalidDataException("Successful fit does not satisfy the frozen full-rank and strict condition-number requirements.");
        }
    }

    private static string[] ReadCompactStringArray(string json, string field)
    {
        using JsonDocument document = ParseCompactArray(json, field);
        JsonElement root = document.RootElement;
        string[] values = new string[root.GetArrayLength()];
        for (int index = 0; index < values.Length; index++)
        {
            if (root[index].ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException($"{field} must contain only exact rational strings.");
            }

            values[index] = root[index].GetString()!;
        }

        if (!string.Equals(JsonSerializer.Serialize(values), json, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"{field} does not use canonical compact JSON serialization.");
        }

        return values;
    }

    private static double[] ReadCompactDoubleArray(string json, string field)
    {
        using JsonDocument document = ParseCompactArray(json, field);
        JsonElement root = document.RootElement;
        double[] values = new double[root.GetArrayLength()];
        for (int index = 0; index < values.Length; index++)
        {
            if (root[index].ValueKind != JsonValueKind.Number || !root[index].TryGetDouble(out values[index]))
            {
                throw new InvalidDataException($"{field} must contain only binary64 numbers.");
            }
        }

        return values;
    }

    private static JsonDocument ParseCompactArray(string json, string field)
    {
        if (string.IsNullOrEmpty(json) || json.Any(char.IsWhiteSpace))
        {
            throw new InvalidDataException($"{field} must be a compact JSON array without insignificant whitespace.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{field} is not valid JSON.", exception);
        }

        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            document.Dispose();
            throw new InvalidDataException($"{field} must be a JSON array.");
        }

        return document;
    }

    private static string HashResidualIndependently(IReadOnlyList<double> samples)
    {
        using IncrementalHash digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] encoded = new byte[sizeof(long)];
        foreach (double sample in samples)
        {
            BinaryPrimitives.WriteInt64LittleEndian(encoded, BitConverter.DoubleToInt64Bits(sample));
            digest.AppendData(encoded);
        }

        return Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant();
    }

    private static void VerifyNormalizedDesignSingularValues(
        int sampleCount,
        IReadOnlyList<string> frequencyTokens,
        IReadOnlyList<double> recordedSingularValues)
    {
        int parameterCount = 1 + (2 * frequencyTokens.Count);
        double[,] design = new double[sampleCount, parameterCount];
        double center = (sampleCount - 1) / 2d;
        for (int sample = 0; sample < sampleCount; sample++)
        {
            double coordinate = sample - center;
            design[sample, 0] = 1;
            for (int frequencyIndex = 0; frequencyIndex < frequencyTokens.Count; frequencyIndex++)
            {
                double frequency = ParseFrequencyToken(frequencyTokens[frequencyIndex]);
                double angle = (2 * Math.PI * frequency) * coordinate;
                design[sample, 1 + (2 * frequencyIndex)] = Math.Cos(angle);
                design[sample, 2 + (2 * frequencyIndex)] = Math.Sin(angle);
            }
        }

        for (int column = 0; column < parameterCount; column++)
        {
            double normSquared = 0;
            for (int sample = 0; sample < sampleCount; sample++)
            {
                normSquared += design[sample, column] * design[sample, column];
            }

            double norm = Math.Sqrt(normSquared);
            if (!double.IsFinite(norm) || norm <= 0)
            {
                throw new InvalidDataException("Independent normalized harmonic design contains a zero or non-finite column.");
            }

            for (int sample = 0; sample < sampleCount; sample++)
            {
                design[sample, column] /= norm;
            }
        }

        double[] expected = OneSidedJacobiSingularValues(design, sampleCount, parameterCount);
        if (expected.Length != recordedSingularValues.Count)
        {
            throw new InvalidDataException("Independent normalized-design singular-value count differs from the recorded FullArray vector.");
        }

        for (int index = 0; index < expected.Length; index++)
        {
            double tolerance = Math.Max(1e-15, expected[index] * 1e-10);
            if (!double.IsFinite(expected[index]) || Math.Abs(recordedSingularValues[index] - expected[index]) > tolerance)
            {
                throw new InvalidDataException($"Fit diagnostic singular value at canonical descending index {index} does not reconcile with the independent normalized design.");
            }
        }
    }

    private static double[] OneSidedJacobiSingularValues(double[,] matrix, int rows, int columns)
    {
        const double convergenceFactor = 8 * MachineEpsilon;
        int maximumSweeps = checked(100 * columns);
        bool converged = columns < 2;
        for (int sweep = 0; sweep < maximumSweeps && !converged; sweep++)
        {
            converged = true;
            for (int left = 0; left < columns - 1; left++)
            {
                for (int right = left + 1; right < columns; right++)
                {
                    double leftNormSquared = 0;
                    double rightNormSquared = 0;
                    double crossProduct = 0;
                    for (int row = 0; row < rows; row++)
                    {
                        double leftValue = matrix[row, left];
                        double rightValue = matrix[row, right];
                        leftNormSquared += leftValue * leftValue;
                        rightNormSquared += rightValue * rightValue;
                        crossProduct += leftValue * rightValue;
                    }

                    double threshold = convergenceFactor * Math.Sqrt(leftNormSquared * rightNormSquared);
                    if (Math.Abs(crossProduct) <= threshold)
                    {
                        continue;
                    }

                    converged = false;
                    double tau = (rightNormSquared - leftNormSquared) / (2 * crossProduct);
                    double tangent = Math.CopySign(1d, tau) / (Math.Abs(tau) + Math.Sqrt(1 + tau * tau));
                    double cosine = 1 / Math.Sqrt(1 + tangent * tangent);
                    double sine = cosine * tangent;
                    for (int row = 0; row < rows; row++)
                    {
                        double leftValue = matrix[row, left];
                        double rightValue = matrix[row, right];
                        matrix[row, left] = (cosine * leftValue) - (sine * rightValue);
                        matrix[row, right] = (sine * leftValue) + (cosine * rightValue);
                    }
                }
            }
        }

        if (!converged)
        {
            throw new InvalidDataException("Independent one-sided Jacobi SVD did not converge for the normalized harmonic design.");
        }

        return Enumerable.Range(0, columns)
            .Select(column => Math.Sqrt(Enumerable.Range(0, rows).Sum(row => matrix[row, column] * matrix[row, column])))
            .OrderByDescending(value => value)
            .ToArray();
    }

    private static double ParseFrequencyToken(string token)
    {
        string[] parts = token.Split('/');
        if (parts.Length != 2)
        {
            throw new InvalidDataException("Fit frequency token is not an exact numerator/denominator pair.");
        }

        return double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture)
            / double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
    }

}
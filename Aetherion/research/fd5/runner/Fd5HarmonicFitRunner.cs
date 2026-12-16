using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;
using TensorSpace.SignalProcessing.Harmonic;

namespace Aetherion.FD5.Runner;

public sealed record Fd5HarmonicFitRequest(
    string FitId,
    string ConfigurationId,
    string SelectionId,
    string FrequencySource,
    IReadOnlyList<string> OrderedFrequencyTokens,
    string SourceRepresentationId,
    SampledSeries UntaperedResidual);

public sealed record Fd5FitDiagnosticsRow(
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

public sealed record Fd5HarmonicFitAttemptResult(Fd5FitDiagnosticsRow Diagnostics, HarmonicFitResult? Fit);

public static class Fd5HarmonicFitRunner
{
    private const double Epsilon = 2.2204460492503130808472633361816e-16;
    private const double MaximumConditionNumber = 67_108_864d;
    private static readonly HashSet<string> FrequencySources = new(StringComparer.Ordinal)
    {
        "fixture_declared", "direct_known_selector", "selected_frequency_list",
    };

    public static Fd5HarmonicFitAttemptResult Attempt(Fd5HarmonicFitRequest request, NumericContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.FitId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ConfigurationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SelectionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SourceRepresentationId);
        ArgumentNullException.ThrowIfNull(request.OrderedFrequencyTokens);
        ArgumentNullException.ThrowIfNull(request.UntaperedResidual);
        if (!FrequencySources.Contains(request.FrequencySource))
        {
            throw new ArgumentException("Frequency source is not authorized by FD5.3.", nameof(request));
        }

        string[] tokens = request.OrderedFrequencyTokens.ToArray();
        ValidateFrequencyProvenance(request, tokens);
        double[] frequencies = tokens.Select(ParseFrequencyToken).ToArray();
        HarmonicFitOptions options = new(
            frequencies,
            includeLinearTrend: false,
            illConditioningPolicy: IllConditioningPolicy.Reject,
            singularValueRetention: HarmonicSingularValueRetention.FullArray,
            retainSourceSeries: true);

        HarmonicFitAttempt attempt = new HarmonicRegressor().Attempt(
            request.UntaperedResidual,
            options,
            context ?? new NumericContext());

        HarmonicFitResult? fit = attempt.Fit.IsSuccess ? attempt.Fit.Value : null;
        if (fit is not null && !ReferenceEquals(fit.SourceSeries, request.UntaperedResidual))
        {
            throw new InvalidOperationException("T2.6 did not retain the exact untapered residual instance supplied to Attempt.");
        }

        object? solver = fit?.SolverDiagnostics;
        object? attemptDiagnostics = attempt.Diagnostics;
        object? diagnostics = solver ?? attemptDiagnostics;
        double[]? singularValues = ReadDoubleArray(diagnostics, "SingularValues");
        double? rankTolerance = fit is null
            ? ReadNullableDouble(diagnostics, "RankTolerance")
            : fit.Diagnostics.RankTolerance;
        int? numericalRank = fit is null
            ? ReadNullableInt(diagnostics, "NumericalRank")
            : fit.Diagnostics.NumericalRank;
        double? conditionNumber = fit is null
            ? ReadAvailableConditionNumber(diagnostics)
            : fit.Diagnostics.ConditionNumber;

        Fd5FitDiagnosticsRow row = new(
            request.FitId,
            request.ConfigurationId,
            request.SelectionId,
            request.FrequencySource,
            JsonSerializer.Serialize(tokens),
            request.SourceRepresentationId,
            request.UntaperedResidual.Count,
            1 + (2 * frequencies.Length),
            IncludeLinearTrend: false,
            IllConditioningPolicy: options.IllConditioningPolicy.ToString(),
            SingularValueRetention: options.SingularValueRetention.ToString(),
            DesignConvention: ReadString(diagnostics, "DesignConvention"),
            RankTolerance: rankTolerance,
            NumericalRank: numericalRank,
            MinimumSingularValue: ReadNullableDouble(diagnostics, "MinimumSingularValue"),
            MaximumSingularValue: ReadNullableDouble(diagnostics, "MaximumSingularValue"),
            ConditionNumber: conditionNumber,
            SingularValuesJson: singularValues is null ? null : JsonSerializer.Serialize(singularValues),
            SourceSeriesSha256: HashSource(request.UntaperedResidual),
            AttemptStatus: attempt.Outcome.ToString(),
            FailureStage: attempt.FailureStage?.ToString(),
            FailureCode: attempt.FailureCode?.ToString());

        if (fit is not null)
        {
            if (row.SingularValueRetention != "FullArray"
                || row.DesignConvention != "ColumnNormalized"
                || row.SampleCount != request.UntaperedResidual.Count
                || row.ParameterCount != 1 + (2 * frequencies.Length)
                || singularValues is null
                || singularValues.Length != row.ParameterCount
                || singularValues.Any(value => !double.IsFinite(value) || value < 0)
                || row.MinimumSingularValue != singularValues.Min()
                || row.MaximumSingularValue != singularValues.Max())
            {
                throw new InvalidOperationException("Successful T2.6 fit omitted or contradicted its FullArray solver diagnostics.");
            }

            double expectedTolerance = Math.Max(row.SampleCount.Value, row.ParameterCount.Value) * Epsilon * row.MaximumSingularValue.Value;
            if (row.RankTolerance != expectedTolerance
                || row.NumericalRank != singularValues.Count(value => value > expectedTolerance)
                || row.NumericalRank != row.ParameterCount
                || row.ConditionNumber != row.MaximumSingularValue / row.MinimumSingularValue
                || row.ConditionNumber > MaximumConditionNumber)
            {
                throw new InvalidOperationException("Successful T2.6 fit diagnostics do not reconcile to the frozen FD5.3 rank and conditioning rules.");
            }
        }

        return new Fd5HarmonicFitAttemptResult(row, fit);
    }

    private static void ValidateFrequencyProvenance(Fd5HarmonicFitRequest request, string[] tokens)
    {
        string[] configurationParts = request.ConfigurationId.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string fixtureId = configurationParts.Length > 2 ? configurationParts[2] : string.Empty;
        IReadOnlyList<string>? expected = request.FrequencySource switch
        {
            "direct_known_selector" when request.ConfigurationId.EndsWith("/DIRECT-KNOWN", StringComparison.Ordinal) =>
                Fd5HarmonicDiagnosticsInventory.DirectKnownFrequencies(fixtureId),
            "fixture_declared" when request.ConfigurationId.StartsWith("AC/G0/A10/", StringComparison.Ordinal)
                || request.ConfigurationId.StartsWith("AC/G2/", StringComparison.Ordinal) => FixtureDeclaredFrequencies(fixtureId),
            "selected_frequency_list" when request.ConfigurationId.StartsWith("AC/G5/", StringComparison.Ordinal)
                || request.ConfigurationId.StartsWith("AC/G8/", StringComparison.Ordinal)
                || request.ConfigurationId.StartsWith("AC/G9/", StringComparison.Ordinal) => null,
            _ => throw new ArgumentException("Configuration key is inconsistent with its FD5.3 frequency-source provenance.", nameof(request)),
        };

        if (expected is not null && !tokens.SequenceEqual(expected, StringComparer.Ordinal))
        {
            throw new ArgumentException("Frequency tokens differ from the exact frozen fixture-declared or direct-known list.", nameof(request));
        }
    }

    private static IReadOnlyList<string> FixtureDeclaredFrequencies(string fixtureId) => fixtureId switch
    {
        "C07" => ["1/20", "1/4"],
        "A02" => ["1/8", "5.25/64"],
        "A09" => ["1/96"],
        "A10" => [],
        _ => throw new ArgumentException($"No FD5.3 fixture-declared RM3 frequency list is defined for {fixtureId}."),
    };

    private static double ParseFrequencyToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        int separator = token.IndexOf('/');
        if (separator <= 0 || separator == token.Length - 1 || token.IndexOf('/', separator + 1) >= 0)
        {
            throw new ArgumentException($"Frequency token '{token}' is not an exact numerator/denominator token.", nameof(token));
        }

        double numerator = double.Parse(token[..separator], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        double denominator = double.Parse(token[(separator + 1)..], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        double frequency = numerator / denominator;
        if (!double.IsFinite(frequency) || frequency <= 0 || frequency >= 0.5)
        {
            throw new ArgumentOutOfRangeException(nameof(token), token, "FD5.3 frequencies must be finite and strictly inside (0, 0.5).");
        }

        return frequency;
    }

    private static string HashSource(SampledSeries source)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> bytes = stackalloc byte[sizeof(long)];
        for (int index = 0; index < source.Count; index++)
        {
            BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(source[index]));
            hash.AppendData(bytes);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static double[]? ReadDoubleArray(object? source, string propertyName)
    {
        object? value = ReadProperty(source, propertyName);
        if (value is not System.Collections.IEnumerable values || value is string)
        {
            return null;
        }

        List<double> result = [];
        foreach (object? item in values)
        {
            if (item is not double number)
            {
                return null;
            }

            result.Add(number);
        }

        return result.ToArray();
    }

    private static double? ReadAvailableConditionNumber(object? source)
    {
        if (ReadProperty(source, "ConditionNumberAvailable") is bool available && !available)
        {
            return null;
        }

        return ReadNullableDouble(source, "ConditionNumber");
    }

    private static double? ReadNullableDouble(object? source, string propertyName) =>
        ReadProperty(source, propertyName) is double value ? value : null;

    private static int? ReadNullableInt(object? source, string propertyName) =>
        ReadProperty(source, propertyName) is int value ? value : null;

    private static string? ReadString(object? source, string propertyName) =>
        ReadProperty(source, propertyName)?.ToString();

    private static object? ReadProperty(object? source, string propertyName) =>
        source?.GetType().GetProperty(propertyName)?.GetValue(source);
}
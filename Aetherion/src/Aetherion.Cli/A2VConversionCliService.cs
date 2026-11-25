using System.Security.Cryptography;
using Aetherion.MarketData.Conversion;
using Aetherion.MarketData.Historical;

internal sealed record A2VConversionCommandResult(
    string OutputDirectory,
    string CsvPath,
    string ReportPath,
    string ProviderId,
    string FormatId,
    int SourceBytes,
    int SourceObservationCount,
    int AdmittedObservationCount,
    string SourceSha256,
    string CsvSha256);

internal sealed class A2VConversionCliService
{
    public async Task<A2VConversionCommandResult> ConvertAsync(string configurationPath, CancellationToken cancellationToken)
    {
        A2VConversionConfiguration configuration = await A2VConfigurationLoader
            .LoadConversionAsync(configurationPath, cancellationToken)
            .ConfigureAwait(false);
        byte[] sourceBytes = await A2VConfigurationLoader
            .ReadBoundedFileAsync(configuration.SourceFilePath, CsvHistoricalMarketDataImporter.MaximumSourceBytes, cancellationToken)
            .ConfigureAwait(false);
        MarketDataConverterRegistry registry = CreateRegistry();
        IMarketDataConverter converter = registry.GetConverter(configuration.ProviderId, configuration.FormatId);
        MarketDataFormatDescriptor format = converter.Descriptor.Formats.Single(item =>
            string.Equals(item.FormatId, configuration.FormatId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.Equals(format.FormatVersion, configuration.FormatVersion, StringComparison.Ordinal))
        {
            throw new A2VConfigurationException(
                $"Format version '{configuration.FormatVersion}' is not supported; registered version is '{format.FormatVersion}'.");
        }

        MarketDataConversionRequest request = new(
            configuration.ProviderId,
            configuration.FormatId,
            Path.GetFileName(configuration.SourceFilePath),
            sourceBytes,
            configuration.InstrumentMapping,
            configuration.CalendarIdentifier,
            configuration.CalendarVersion,
            configuration.CompletionPolicy,
            configuration.SourceRetrievedAtUtc,
            configuration.SourceRetrievalEvidenceDescription);
        MarketDataConversionResult result = converter.Convert(request, cancellationToken);
        if (!result.Succeeded)
        {
            string diagnostics = string.Join(
                Environment.NewLine,
                result.Report.Diagnostics.Select(item => $"{item.Severity} {item.Code}: {item.Message}"));
            throw new A2VConversionException(
                result.FailureCode ?? "conversion.failed",
                result.FailureMessage ?? "Market-data conversion failed.",
                diagnostics);
        }

        string sourceSha256 = result.Report.SourceSha256
            ?? throw new InvalidOperationException("Successful conversion did not produce an admitted source checksum.");
        string csvSha256 = result.Report.ConvertedCsvSha256
            ?? throw new InvalidOperationException("Successful conversion did not produce a CSV checksum.");
        if (!string.Equals(Hash(sourceBytes), sourceSha256, StringComparison.Ordinal)
            || !string.Equals(Hash(result.CsvContent.AsSpan()), csvSha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Conversion checksums do not match the admitted source and emitted CSV bytes.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        string symbol = A2VOutputNames.SanitizeInstrumentName(configuration.InstrumentMapping.Instrument.Symbol);
        string csvName = $"{symbol}_market_data.csv";
        string reportName = $"{symbol}_conversion_report.json";
        string finalDirectory = configuration.OutputDirectory;
        string parentDirectory = Path.GetDirectoryName(finalDirectory)
            ?? throw new A2VConfigurationException("Conversion outputDirectory must have a parent directory.");
        Directory.CreateDirectory(parentDirectory);
        if (Directory.Exists(finalDirectory) || File.Exists(finalDirectory))
        {
            throw new IOException($"Conversion output directory already exists: {finalDirectory}");
        }

        string stagingDirectory = Path.Combine(parentDirectory, $".{Path.GetFileName(finalDirectory)}.{Guid.NewGuid():N}.staging");
        try
        {
            Directory.CreateDirectory(stagingDirectory);
            await WriteNewFileAsync(Path.Combine(stagingDirectory, csvName), result.CsvContent.ToArray(), cancellationToken).ConfigureAwait(false);
            byte[] reportBytes = MarketDataConversionReportSerializer.Serialize(result.Report);
            await WriteNewFileAsync(Path.Combine(stagingDirectory, reportName), reportBytes, cancellationToken).ConfigureAwait(false);
            await WriteNewFileAsync(Path.Combine(stagingDirectory, "conversion-config.json"), configuration.ConfigurationBytes, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(stagingDirectory, finalDirectory);
        }
        catch
        {
            if (Directory.Exists(stagingDirectory))
            {
                Directory.Delete(stagingDirectory, recursive: true);
            }

            throw;
        }

        return new A2VConversionCommandResult(
            finalDirectory,
            Path.Combine(finalDirectory, csvName),
            Path.Combine(finalDirectory, reportName),
            result.Report.ProviderId,
            result.Report.SourceFormatId,
            sourceBytes.Length,
            result.Report.SourceTimestampCount,
            result.Report.IncludedObservationCount,
            sourceSha256,
            csvSha256);
    }

    internal static MarketDataConverterRegistry CreateRegistry() =>
        new([new YahooFinanceChartJsonConverter()]);

    private static async Task WriteNewFileAsync(string path, byte[] content, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.WriteThrough);
        await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Hash(ReadOnlySpan<byte> content) => Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();
}

internal sealed class A2VConversionException(string code, string message, string? diagnostics = null)
    : IOException($"{code}: {message}{(string.IsNullOrWhiteSpace(diagnostics) ? string.Empty : Environment.NewLine + diagnostics)}")
{
    public string Code { get; } = code;
}
using Aetherion.Research.Contracts;
using Aetherion.Research.Specifications;
using System.Collections.Immutable;

namespace Aetherion.Application.Research.Historical;

public sealed class DescriptiveExperimentExecutionRequest
{
    public DescriptiveExperimentExecutionRequest(
        DescriptiveExperimentPreflightResult preflight,
        DescriptiveExperimentExecutionResourcePolicy? effectiveExecutionLimits = null)
    {
        ArgumentNullException.ThrowIfNull(preflight);
        if (!preflight.Succeeded || preflight.Cohort is null)
        {
            throw new ArgumentException("Execution requires a completed, application-controlled preflight result.", nameof(preflight));
        }

        Preflight = preflight;
        EffectiveExecutionLimits = effectiveExecutionLimits ?? DescriptiveExperimentExecutionResourcePolicy.Default;
    }

    public DescriptiveExperimentPreflightResult Preflight { get; }
    public DescriptiveExperimentExecutionResourcePolicy EffectiveExecutionLimits { get; }
}

internal interface INumericalDependencyEvidenceProvider
{
    Task<NumericalDependencyEvidence> VerifyAsync(CancellationToken cancellationToken);
}

internal sealed class TensorSpaceNumericalDependencyEvidenceProvider : INumericalDependencyEvidenceProvider
{
    private const string CoreAssemblyIdentity = "TensorSpace.Core, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";
    private const string SignalProcessingAssemblyIdentity = "TensorSpace.SignalProcessing, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null";
    private const string CorePackageIdentity = "TensorSpace.Core/1.0.0";
    private const string SignalProcessingPackageIdentity = "TensorSpace.SignalProcessing/1.0.0";

    public async Task<NumericalDependencyEvidence> VerifyAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            System.Reflection.Assembly coreAssembly = typeof(TensorSpace.Core.Execution.NumericContext).Assembly;
            System.Reflection.Assembly signalAssembly = typeof(TensorSpace.SignalProcessing.Smoothing.SimpleMovingAverageSmoother).Assembly;
            NumericalDependencyBaseline baseline = NumericalDependencyBaseline.AcceptedTensorSpaceT5;
            string assetsPath = FindProjectAssetsFile(AppContext.BaseDirectory);
            await using FileStream assetsStream = File.OpenRead(assetsPath);
            using System.Text.Json.JsonDocument assets = await System.Text.Json.JsonDocument.ParseAsync(
                assetsStream,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            ResolvedPackageEvidence corePackage = await VerifyPackageAsync(
                assets.RootElement,
                CorePackageIdentity,
                baseline.CorePackageArchiveSha256,
                "TensorSpace.Core.dll",
                coreAssembly,
                CoreAssemblyIdentity,
                baseline.CoreAssemblySha256,
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            ResolvedPackageEvidence signalPackage = await VerifyPackageAsync(
                assets.RootElement,
                SignalProcessingPackageIdentity,
                baseline.SignalProcessingPackageArchiveSha256,
                "TensorSpace.SignalProcessing.dll",
                signalAssembly,
                SignalProcessingAssemblyIdentity,
                baseline.SignalProcessingAssemblySha256,
                cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new NumericalDependencyEvidence(
                baseline.SourceCommit,
                NumericalDependencyBaseline.AcceptedBuildTimeSourceEvidenceProvenance,
                NumericalDependencyBaseline.AcceptedBuildTimeSourceWorkingTreeClean,
                CorePackageIdentity,
                corePackage.LocalFeedArchiveSha256,
                corePackage.ResolvedArchiveSha256,
                SignalProcessingPackageIdentity,
                signalPackage.LocalFeedArchiveSha256,
                signalPackage.ResolvedArchiveSha256,
                corePackage.AssemblyEvidence,
                signalPackage.AssemblyEvidence,
                System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString());
        }
        catch (NumericalDependencyVerificationException)
        {
            throw;
        }
        catch (System.Text.Json.JsonException)
        {
            throw new NumericalDependencyVerificationException("project_restore_evidence_invalid");
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            throw new NumericalDependencyVerificationException("project_restore_evidence_invalid");
        }
    }

    private static async Task<ResolvedPackageEvidence> VerifyPackageAsync(
        System.Text.Json.JsonElement assets,
        string packageIdentity,
        string expectedArchiveSha256,
        string assemblyFileName,
        System.Reflection.Assembly loadedAssembly,
        string expectedAssemblyIdentity,
        string expectedAssemblySha256,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        System.Text.Json.JsonElement libraries = assets.GetProperty("libraries");
        if (!libraries.TryGetProperty(packageIdentity, out System.Text.Json.JsonElement library)
            || !string.Equals(library.GetProperty("type").GetString(), "package", StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("resolved_package_missing");
        }

        string packagePath = library.GetProperty("path").GetString()
            ?? throw new NumericalDependencyVerificationException("resolved_package_path_missing");
        string expectedSha512 = library.GetProperty("sha512").GetString()
            ?? throw new NumericalDependencyVerificationException("resolved_package_hash_missing");
        string archiveFileName = packageIdentity.Replace('/', '.') + ".nupkg";
        string? resolvedArchivePath = null;
        string? resolvedPackageDirectory = null;
        foreach (System.Text.Json.JsonProperty folder in assets.GetProperty("packageFolders").EnumerateObject())
        {
            string candidateDirectory = GetContainedPath(folder.Name, packagePath);
            string candidateArchive = Path.Combine(candidateDirectory, archiveFileName.ToLowerInvariant());
            if (File.Exists(candidateArchive))
            {
                resolvedArchivePath = candidateArchive;
                resolvedPackageDirectory = candidateDirectory;
                break;
            }
        }

        if (resolvedArchivePath is null || resolvedPackageDirectory is null)
        {
            throw new NumericalDependencyVerificationException("resolved_package_archive_unavailable");
        }

        string resolvedSha512 = await ComputeSha512Base64Async(resolvedArchivePath, cancellationToken).ConfigureAwait(false);
        string sidecarSha512 = (await File.ReadAllTextAsync(resolvedArchivePath + ".sha512", cancellationToken).ConfigureAwait(false)).Trim();
        if (!string.Equals(expectedSha512, resolvedSha512, StringComparison.Ordinal)
            || !string.Equals(expectedSha512, sidecarSha512, StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("resolved_package_hash_mismatch");
        }

        string resolvedArchiveSha256 = await VerifyPackageArchiveHashAsync(
            resolvedArchivePath,
            expectedArchiveSha256,
            cancellationToken).ConfigureAwait(false);

        string? localFeedArchiveSha256 = null;
        foreach (System.Text.Json.JsonProperty source in assets
            .GetProperty("project")
            .GetProperty("restore")
            .GetProperty("sources")
            .EnumerateObject())
        {
            string sourcePath = source.Name;
            if (!Path.IsPathFullyQualified(sourcePath) || !Directory.Exists(sourcePath))
            {
                continue;
            }

            string sourceArchivePath = Path.Combine(sourcePath, archiveFileName);
            if (!File.Exists(sourceArchivePath))
            {
                continue;
            }

            string sourceArchiveSha512 = await ComputeSha512Base64Async(sourceArchivePath, cancellationToken).ConfigureAwait(false);
            if (string.Equals(sourceArchiveSha512, expectedSha512, StringComparison.Ordinal))
            {
                localFeedArchiveSha256 = await ComputeSha256Async(sourceArchivePath, cancellationToken).ConfigureAwait(false);
                break;
            }
        }

        if (localFeedArchiveSha256 is null
            || !string.Equals(localFeedArchiveSha256, resolvedArchiveSha256, StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("local_feed_package_mismatch");
        }

        NumericalAssemblyEvidence assemblyEvidence = await VerifyAssemblyAsync(
            loadedAssembly,
            expectedAssemblyIdentity,
            expectedAssemblySha256,
            cancellationToken).ConfigureAwait(false);
        string packageAssemblySha256 = await ComputePackageAssemblySha256Async(
            resolvedArchivePath,
            assemblyFileName,
            cancellationToken).ConfigureAwait(false);
        if (!string.Equals(packageAssemblySha256, assemblyEvidence.Sha256, StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("package_assembly_hash_mismatch");
        }

        return new ResolvedPackageEvidence(localFeedArchiveSha256, resolvedArchiveSha256, assemblyEvidence);
    }

    internal static string FindProjectAssetsFile(string baseDirectory)
    {
        DirectoryInfo? directory = new(baseDirectory);
        for (int depth = 0; directory is not null && depth < 16; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "obj", "project.assets.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new NumericalDependencyVerificationException("project_restore_evidence_unavailable");
    }

    private static async Task<string> ComputePackageAssemblySha256Async(
        string archivePath,
        string assemblyFileName,
        CancellationToken cancellationToken)
    {
        await using FileStream archiveStream = new(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using System.IO.Compression.ZipArchive archive = new(archiveStream, System.IO.Compression.ZipArchiveMode.Read);
        System.IO.Compression.ZipArchiveEntry entry = archive.GetEntry("lib/net10.0/" + assemblyFileName)
            ?? throw new NumericalDependencyVerificationException("package_assembly_entry_missing");
        await using Stream assemblyStream = entry.Open();
        byte[] digest = await System.Security.Cryptography.SHA256.HashDataAsync(assemblyStream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(digest);
    }

    private static string GetContainedPath(string root, string relativePath)
    {
        string fullRoot = Path.GetFullPath(root);
        string fullPath = Path.GetFullPath(Path.Combine(fullRoot, relativePath));
        string rootPrefix = Path.EndsInDirectorySeparator(fullRoot) ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new NumericalDependencyVerificationException("package_path_invalid");
        }

        return fullPath;
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        byte[] digest = await System.Security.Cryptography.SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(digest);
    }

    private static async Task<string> ComputeSha512Base64Async(string path, CancellationToken cancellationToken)
    {
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        byte[] digest = await System.Security.Cryptography.SHA512.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToBase64String(digest);
    }

    internal static async Task<NumericalAssemblyEvidence> VerifyAssemblyAsync(
        System.Reflection.Assembly assembly,
        string expectedIdentity,
        string expectedSha256,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(assembly);
        string? identity = assembly.FullName;
        string location;
        try
        {
            location = assembly.Location;
        }
        catch (NotSupportedException)
        {
            throw new NumericalDependencyVerificationException("loaded_assembly_location_unsupported");
        }
        if (!string.Equals(identity, expectedIdentity, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(location)
            || !Path.IsPathFullyQualified(location)
            || !File.Exists(location))
        {
            throw new NumericalDependencyVerificationException("loaded_assembly_identity_or_location_unavailable");
        }

        await using FileStream stream = new(location, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        byte[] digest = await System.Security.Cryptography.SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        string sha256 = Convert.ToHexStringLower(digest);
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(sha256, expectedSha256, StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("loaded_assembly_hash_mismatch");
        }

        return new NumericalAssemblyEvidence(identity!, location, sha256);
    }

    internal static async Task<string> VerifyPackageArchiveHashAsync(
        string archivePath,
        string expectedArchiveSha256,
        CancellationToken cancellationToken)
    {
        string actualSha256 = await ComputeSha256Async(archivePath, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(actualSha256, expectedArchiveSha256, StringComparison.Ordinal))
        {
            throw new NumericalDependencyVerificationException("accepted_package_archive_hash_mismatch");
        }

        return actualSha256;
    }

    private sealed record ResolvedPackageEvidence(
        string LocalFeedArchiveSha256,
        string ResolvedArchiveSha256,
        NumericalAssemblyEvidence AssemblyEvidence);
}

internal sealed class NumericalDependencyVerificationException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

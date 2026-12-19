using System.Text.Json;
using Aetherion.FD5.Verifier;

if (args.Length > 0 && args[0] == "--study" && args.Length > 2 && args[1] == "fd5.3" && args[2] == "--preflight")
{
    if (args.Length == 5 && args[3] == "--repo-root")
    {
        IReadOnlyDictionary<string, string> sourceHashes = Fd5HarmonicDiagnosticsPackageVerifier.VerifyHistoricalWorkspacePrerequisites(args[4]);
        Console.WriteLine(JsonSerializer.Serialize(new { ObservedSourceCsvSha256 = sourceHashes }));
        return;
    }

    if (args.Length < 9 || (args.Length - 3) % 2 != 0)
    {
        throw new ArgumentException("Usage: Aetherion.FD5.Verifier --study fd5.3 --preflight --repo-root <path> --implementation-commit <sha> --lockfile-sha256 <relative-path>=<sha256> (repeat exactly three times)");
    }

    Dictionary<string, string> preflightOptions = new(StringComparer.Ordinal);
    Dictionary<string, string> lockfileHashes = new(StringComparer.Ordinal);
    for (int index = 3; index < args.Length; index += 2)
    {
        string option = args[index];
        string value = args[index + 1];
        if (option == "--lockfile-sha256")
        {
            string[] identity = value.Split('=', 2);
            if (identity.Length != 2 || !lockfileHashes.TryAdd(identity[0], identity[1]))
            {
                throw new ArgumentException($"Invalid or duplicate lockfile identity '{value}'.");
            }
        }
        else if (option is "--repo-root" or "--implementation-commit")
        {
            if (!preflightOptions.TryAdd(option, value))
            {
                throw new ArgumentException($"Invalid or duplicate option '{option}'.");
            }
        }
        else
        {
            throw new ArgumentException($"Invalid preflight option '{option}'.");
        }
    }

    if (preflightOptions.Count != 2
        || !preflightOptions.TryGetValue("--repo-root", out string? repositoryRoot)
        || !preflightOptions.TryGetValue("--implementation-commit", out string? implementationCommit))
    {
        throw new ArgumentException("Complete FD5.3 preflight requires a repository root and implementation commit.");
    }

    Fd5HarmonicWorkspacePreflightResult preflight = Fd5HarmonicDiagnosticsPackageVerifier.VerifyCampaignWorkspacePrerequisites(
        repositoryRoot, implementationCommit, lockfileHashes);
    Console.WriteLine(JsonSerializer.Serialize(preflight));
    return;
}

if (args.Length > 0 && args[0] == "--study" && args.Length > 1 && args[1] == "fd5.3")
{
    if (args.Length < 4 || (args.Length - 2) % 2 != 0)
    {
        throw new ArgumentException("Usage: Aetherion.FD5.Verifier --study fd5.3 --package <directory> --report <path> --repo-root <path> --mode package-only|review-candidate [--acceptance-anchor <path> --expected-anchor-sha256 <sha256>]");
    }

    Dictionary<string, string> harmonicOptions = new(StringComparer.Ordinal);
    for (int index = 2; index < args.Length; index += 2)
    {
        if (!args[index].StartsWith("--", StringComparison.Ordinal) || !harmonicOptions.TryAdd(args[index], args[index + 1]))
        {
            throw new ArgumentException($"Invalid or duplicate option '{args[index]}'.");
        }
    }

    string[] harmonicRequired = ["--package", "--report", "--repo-root", "--mode"];
    string[] harmonicPermitted = [.. harmonicRequired, "--acceptance-anchor", "--expected-anchor-sha256"];
    if (harmonicRequired.Any(key => !harmonicOptions.ContainsKey(key))
        || harmonicOptions.Keys.Except(harmonicPermitted, StringComparer.Ordinal).Any())
    {
        throw new ArgumentException("FD5.3 requires package, report, repository root, and mode; optional review mode requires both anchor arguments.");
    }

    Fd5VerificationMode harmonicMode = harmonicOptions["--mode"] switch
    {
        "package-only" => Fd5VerificationMode.PackageOnly,
        "review-candidate" => Fd5VerificationMode.ReviewCandidate,
        _ => throw new ArgumentException("FD5.3 mode must be package-only or review-candidate."),
    };
    string? harmonicAnchor = harmonicOptions.TryGetValue("--acceptance-anchor", out string? harmonicAnchorPath) ? harmonicAnchorPath : null;
    string? harmonicAnchorSha256 = harmonicOptions.TryGetValue("--expected-anchor-sha256", out string? harmonicExpectedSha256) ? harmonicExpectedSha256 : null;
    Fd5HarmonicVerificationSummary harmonicResult = Fd5HarmonicDiagnosticsPackageVerifier.Verify(
        harmonicOptions["--package"], harmonicOptions["--report"], harmonicOptions["--repo-root"],
        harmonicMode, harmonicAnchor, harmonicAnchorSha256);
    Console.WriteLine(JsonSerializer.Serialize(harmonicResult));
    return;
}

if (args.Length > 0 && args[0] == "--study")
{
    if (args.Length < 4 || args[1] != "fd5.2" || (args.Length - 2) % 2 != 0)
    {
        throw new ArgumentException("Usage: Aetherion.FD5.Verifier --study fd5.2 --package <directory> --report <path> --repo-root <path> --mode package-only|review-candidate|accepted-complete|portable [--acceptance-anchor <path> --expected-anchor-sha256 <sha256>]");
    }

    Dictionary<string, string> selectionOptions = new(StringComparer.Ordinal);
    for (int index = 2; index < args.Length; index += 2)
    {
        if (!args[index].StartsWith("--", StringComparison.Ordinal) || !selectionOptions.TryAdd(args[index], args[index + 1]))
        {
            throw new ArgumentException($"Invalid or duplicate option '{args[index]}'.");
        }
    }

    string[] selectionRequired = ["--package", "--report", "--repo-root", "--mode"];
    string[] selectionPermitted = [.. selectionRequired, "--acceptance-anchor", "--expected-anchor-sha256"];
    if (selectionRequired.Any(key => !selectionOptions.ContainsKey(key))
        || selectionOptions.Keys.Except(selectionPermitted, StringComparer.Ordinal).Any())
    {
        throw new ArgumentException("FD5.2 requires package, report, repository root, and mode; optional review/accepted modes require both anchor arguments.");
    }

    Fd5VerificationMode selectionMode = selectionOptions["--mode"] switch
    {
        "package-only" => Fd5VerificationMode.PackageOnly,
        "review-candidate" => Fd5VerificationMode.ReviewCandidate,
        "accepted-complete" => Fd5VerificationMode.AcceptedComplete,
        "portable" => Fd5VerificationMode.Portable,
        _ => throw new ArgumentException("Mode must be package-only, review-candidate, accepted-complete, or portable."),
    };
    string? selectionAnchor = selectionOptions.TryGetValue("--acceptance-anchor", out string? selectionAnchorPath) ? selectionAnchorPath : null;
    string? selectionAnchorDigest = selectionOptions.TryGetValue("--expected-anchor-sha256", out string? selectionAnchorSha256) ? selectionAnchorSha256 : null;
    if ((selectionMode == Fd5VerificationMode.PackageOnly && (selectionAnchor is not null || selectionAnchorDigest is not null))
        || (selectionMode != Fd5VerificationMode.PackageOnly && (selectionAnchor is null || selectionAnchorDigest is null)))
    {
        throw new ArgumentException("Package-only mode takes no anchor; review-candidate, accepted-complete, and portable require both anchor arguments.");
    }

    Fd5SelectionVerificationSummary selectionResult = Fd5SelectionPackageVerifier.Verify(
        selectionOptions["--package"], selectionOptions["--report"], selectionOptions["--repo-root"],
        selectionMode, selectionAnchor, selectionAnchorDigest);
    Console.WriteLine(JsonSerializer.Serialize(selectionResult));
    return;
}

Dictionary<string, string> options = new(StringComparer.Ordinal);
for (int index = 0; index < args.Length; index += 2)
{
    if (index + 1 >= args.Length || !args[index].StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(args[index], args[index + 1]))
    {
        throw new ArgumentException($"Invalid or duplicate option '{args[index]}'.");
    }
}

string[] required = ["--package", "--report", "--repo-root", "--mode"];
string[] permitted = ["--package", "--report", "--repo-root", "--mode", "--acceptance-anchor", "--expected-anchor-sha256"];
if (required.Any(key => !options.ContainsKey(key)) || options.Keys.Except(permitted, StringComparer.Ordinal).Any())
{
    throw new ArgumentException("Usage: Aetherion.FD5.Verifier --package <directory> --report <path> --repo-root <path> --mode package-only|review-candidate|accepted-complete [--acceptance-anchor <path> --expected-anchor-sha256 <sha256>]");
}

Fd5VerificationMode mode = options["--mode"] switch
{
    "package-only" => Fd5VerificationMode.PackageOnly,
    "review-candidate" => Fd5VerificationMode.ReviewCandidate,
    "accepted-complete" => Fd5VerificationMode.AcceptedComplete,
    _ => throw new ArgumentException("Mode must be package-only, review-candidate, or accepted-complete."),
};

string? anchorPath = options.TryGetValue("--acceptance-anchor", out string? path) ? path : null;
string? expectedAnchorSha256 = options.TryGetValue("--expected-anchor-sha256", out string? digest) ? digest : null;
if ((mode == Fd5VerificationMode.PackageOnly && (anchorPath is not null || expectedAnchorSha256 is not null))
    || (mode != Fd5VerificationMode.PackageOnly && (anchorPath is null || expectedAnchorSha256 is null)))
{
    throw new ArgumentException("Package-only mode takes no anchor; review-candidate and accepted-complete require both anchor arguments.");
}

Fd5VerificationSummary result = Fd5PackageVerifier.Verify(
    options["--package"],
    options["--report"],
    options["--repo-root"],
    mode,
    anchorPath,
    expectedAnchorSha256);
Console.WriteLine(JsonSerializer.Serialize(result));

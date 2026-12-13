using System.Text.Json;
using Aetherion.FD5.Verifier;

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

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
if (required.Any(key => !options.ContainsKey(key)) || options.Keys.Except(required.Append("--expected-manifest-sha256"), StringComparer.Ordinal).Any())
{
    throw new ArgumentException("Usage: Aetherion.FD5.Verifier --package <directory> --report <path> --repo-root <path> --mode package-only|accepted-complete [--expected-manifest-sha256 <sha256>]");
}

Fd5VerificationMode mode = options["--mode"] switch
{
    "package-only" => Fd5VerificationMode.PackageOnly,
    "accepted-complete" => Fd5VerificationMode.AcceptedComplete,
    _ => throw new ArgumentException("Mode must be package-only or accepted-complete."),
};

string? expectedManifestSha256 = options.TryGetValue("--expected-manifest-sha256", out string? digest) ? digest : null;
Fd5VerificationSummary result = Fd5PackageVerifier.Verify(
    options["--package"],
    options["--report"],
    options["--repo-root"],
    mode,
    expectedManifestSha256);
Console.WriteLine(JsonSerializer.Serialize(result));

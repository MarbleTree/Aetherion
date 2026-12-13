using System.Text.Json;
using Aetherion.FD5.Runner;

if (args.Length != 10)
{
    throw new ArgumentException("Usage: Aetherion.FD5.Runner --package <directory> --report <path> --repo-root <path> --dotnet-sdk-version <version> --implementation-commit <sha>");
}

Dictionary<string, string> options = new(StringComparer.Ordinal);
for (int index = 0; index < args.Length; index += 2)
{
    if (!args[index].StartsWith("--", StringComparison.Ordinal) || !options.TryAdd(args[index], args[index + 1]))
    {
        throw new ArgumentException($"Invalid or duplicate option '{args[index]}'.");
    }
}

string[] required = ["--package", "--report", "--repo-root", "--dotnet-sdk-version", "--implementation-commit"];
if (required.Any(key => !options.ContainsKey(key)))
{
    throw new ArgumentException("All five named options are required.");
}

Fd5GenerationResult result = Fd5Study.Generate(
    options["--repo-root"],
    options["--package"],
    options["--report"],
    options["--dotnet-sdk-version"],
    options["--implementation-commit"]);
Console.WriteLine(JsonSerializer.Serialize(result));

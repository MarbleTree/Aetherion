using System.Text.Json;
using Aetherion.FD5.Runner;

if (args.Length > 0 && args[0] == "--study" && args.Length > 2 && args[1] == "fd5.3" && args[2] == "--preflight")
{
    if (args.Length != 5 || args[3] != "--repo-root")
    {
        throw new ArgumentException("Usage: Aetherion.FD5.Runner --study fd5.3 --preflight --repo-root <path>");
    }

    Fd5HarmonicPreflightResult preflight = Fd5SelectionStudy.VerifyHarmonicPrerequisites(args[4]);
    Console.WriteLine(JsonSerializer.Serialize(preflight));
    return;
}

if (args.Length > 0 && args[0] == "--study")
{
    if (args.Length != 12 || args[1] is not ("fd5.2" or "fd5.3"))
    {
        throw new ArgumentException("Usage: Aetherion.FD5.Runner --study fd5.2|fd5.3 --package <directory> --report <path> --repo-root <path> --dotnet-sdk-version <version> --implementation-commit <sha>");
    }

    Dictionary<string, string> selectionOptions = new(StringComparer.Ordinal);
    for (int index = 2; index < args.Length; index += 2)
    {
        if (!args[index].StartsWith("--", StringComparison.Ordinal) || !selectionOptions.TryAdd(args[index], args[index + 1]))
        {
            throw new ArgumentException($"Invalid or duplicate option '{args[index]}'.");
        }
    }

    string[] selectionRequired = ["--package", "--report", "--repo-root", "--dotnet-sdk-version", "--implementation-commit"];
    if (selectionOptions.Keys.Except(selectionRequired, StringComparer.Ordinal).Any() || selectionRequired.Any(key => !selectionOptions.ContainsKey(key)))
    {
        throw new ArgumentException("All five named options are required for FD5.2 or FD5.3.");
    }

    if (args[1] == "fd5.2")
    {
        Fd5SelectionGenerationResult selectionResult = Fd5SelectionStudy.Generate(
            selectionOptions["--repo-root"],
            selectionOptions["--package"],
            selectionOptions["--report"],
            selectionOptions["--dotnet-sdk-version"],
            selectionOptions["--implementation-commit"]);
        Console.WriteLine(JsonSerializer.Serialize(selectionResult));
    }
    else
    {
        Fd5HarmonicGenerationResult harmonicResult = Fd5SelectionStudy.GenerateHarmonic(
            selectionOptions["--repo-root"],
            selectionOptions["--package"],
            selectionOptions["--report"],
            selectionOptions["--dotnet-sdk-version"],
            selectionOptions["--implementation-commit"]);
        Console.WriteLine(JsonSerializer.Serialize(harmonicResult));
    }

    return;
}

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

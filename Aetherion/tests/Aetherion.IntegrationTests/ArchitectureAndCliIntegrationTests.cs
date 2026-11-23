using System.Xml.Linq;

namespace Aetherion.IntegrationTests;

public sealed class ArchitectureAndCliIntegrationTests
{
    [Fact]
    public void SourceProjectReferences_MatchLayerBoundaries()
    {
        string solutionRoot = FindSolutionRoot();

        var allowedReferences = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Aetherion.Domain"] = [],
            ["Aetherion.Analysis"] = ["Aetherion.Domain"],
            ["Aetherion.Research"] = ["Aetherion.Domain", "Aetherion.Analysis"],
            ["Aetherion.Application"] = ["Aetherion.Domain", "Aetherion.Research", "Aetherion.MarketData"],
            ["Aetherion.MarketData"] = ["Aetherion.Domain"],
            ["Aetherion.Cli"] = ["Aetherion.Application"],
        };

        foreach ((string projectName, string[] expectedReferences) in allowedReferences)
        {
            string projectPath = Path.Combine(solutionRoot, "src", projectName, $"{projectName}.csproj");
            string[] actualReferences = GetProjectReferenceNames(projectPath);

            Assert.Equal(expectedReferences.OrderBy(x => x, StringComparer.Ordinal), actualReferences.OrderBy(x => x, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void TensorSpacePackageVersion_IsPinnedTo100()
    {
        string solutionRoot = FindSolutionRoot();
        string packagesPropsPath = Path.Combine(solutionRoot, "Directory.Packages.props");
        XDocument packagesProps = XDocument.Load(packagesPropsPath);

        XElement? tensorSpaceVersion = packagesProps
            .Descendants("PackageVersion")
            .FirstOrDefault(element => string.Equals((string?)element.Attribute("Include"), "TensorSpace.SignalProcessing", StringComparison.Ordinal));

        Assert.NotNull(tensorSpaceVersion);
        Assert.Equal("1.0.0", (string?)tensorSpaceVersion!.Attribute("Version"));
    }

    [Fact]
    public void TensorSpaceProjects_DoNotReferenceAetherion()
    {
        string solutionRoot = FindSolutionRoot();
        string tensorSpaceSourceRoot = Path.Combine(solutionRoot, "..", "TensorSpace", "src");
        string[] tensorSpaceProjects = Directory.GetFiles(tensorSpaceSourceRoot, "*.csproj", SearchOption.AllDirectories);

        Assert.NotEmpty(tensorSpaceProjects);

        foreach (string projectPath in tensorSpaceProjects)
        {
            XDocument document = XDocument.Load(projectPath);
            var dependencies = document
                .Descendants()
                .Where(element => string.Equals(element.Name.LocalName, "ProjectReference", StringComparison.Ordinal)
                               || string.Equals(element.Name.LocalName, "PackageReference", StringComparison.Ordinal))
                .Select(element => (string?)element.Attribute("Include"))
                .Where(include => !string.IsNullOrWhiteSpace(include));

            Assert.DoesNotContain(dependencies, dependency => dependency!.Contains("Aetherion", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task CliHelp_PrintsUsageAndReturnsSuccess()
    {
        using var writer = new StringWriter();

        int exitCode = await AetherionCliHost.RunAsync(["--help"], writer, CancellationToken.None);
        string output = writer.ToString();

        Assert.Equal(0, exitCode);
        Assert.Contains("Usage:", output, StringComparison.Ordinal);
        Assert.Contains("aetherion run", output, StringComparison.Ordinal);
    }

    private static string FindSolutionRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            string slnxPath = Path.Combine(current.FullName, "Aetherion.slnx");
            if (File.Exists(slnxPath))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Aetherion solution root.");
    }

    private static string[] GetProjectReferenceNames(string projectPath)
    {
        XDocument projectDocument = XDocument.Load(projectPath);
        return projectDocument
            .Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(include => !string.IsNullOrWhiteSpace(include))
            .Select(include => Path.GetFileNameWithoutExtension(include!))
            .ToArray();
    }
}
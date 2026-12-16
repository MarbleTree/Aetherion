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
            ["Aetherion.Application"] = ["Aetherion.Domain", "Aetherion.Research", "Aetherion.MarketData", "Aetherion.Analysis"],
            ["Aetherion.MarketData"] = ["Aetherion.Domain"],
            ["Aetherion.Cli"] = ["Aetherion.Application", "Aetherion.MarketData", "Aetherion.Visualization"],
        };

        foreach ((string projectName, string[] expectedReferences) in allowedReferences)
        {
            string projectPath = Path.Combine(solutionRoot, "src", projectName, $"{projectName}.csproj");
            string[] actualReferences = GetProjectReferenceNames(projectPath);

            Assert.Equal(expectedReferences.OrderBy(x => x, StringComparer.Ordinal), actualReferences.OrderBy(x => x, StringComparer.Ordinal));
        }
    }

    [Fact]
    public void DomainProject_HasNoProjectOrPackageDependencies()
    {
        string projectPath = Path.Combine(FindSolutionRoot(), "src", "Aetherion.Domain", "Aetherion.Domain.csproj");
        XDocument document = XDocument.Load(projectPath);

        Assert.Empty(document.Descendants("ProjectReference"));
        Assert.Empty(document.Descendants("PackageReference"));
    }

    [Fact]
    public void AetherionProjects_ConsumeTensorSpaceOnlyThroughThePinnedPackage()
    {
        string solutionRoot = FindSolutionRoot();
        string[] projectPaths = Directory.GetFiles(Path.Combine(solutionRoot, "src"), "*.csproj", SearchOption.AllDirectories);

        foreach (string projectPath in projectPaths)
        {
            XDocument document = XDocument.Load(projectPath);
            Assert.DoesNotContain(
                document.Descendants("ProjectReference"),
                reference => ((string?)reference.Attribute("Include"))?.Contains("TensorSpace", StringComparison.OrdinalIgnoreCase) == true);

            string projectName = Path.GetFileNameWithoutExtension(projectPath);
            string[] tensorSpacePackages = document
                .Descendants("PackageReference")
                .Select(reference => (string?)reference.Attribute("Include"))
                .Where(include => include?.StartsWith("TensorSpace.", StringComparison.Ordinal) == true)
                .Select(include => include!)
                .ToArray();

            if (string.Equals(projectName, "Aetherion.Analysis", StringComparison.Ordinal))
            {
                Assert.Equal(["TensorSpace.SignalProcessing"], tensorSpacePackages);
            }
            else
            {
                Assert.Empty(tensorSpacePackages);
            }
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

    [Fact]
    public async Task CliRun_ExecutesScaffoldSuccessfully()
    {
        using var writer = new StringWriter();

        int exitCode = await AetherionCliHost.RunAsync(["run"], writer, CancellationToken.None);
        string output = writer.ToString();

        Assert.Equal(0, exitCode);
        Assert.Contains("not a validated forecasting model", output, StringComparison.Ordinal);
        Assert.Contains("Forecast count: 3", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CliRun_UnknownCommandReturnsFailure()
    {
        using var writer = new StringWriter();

        int exitCode = await AetherionCliHost.RunAsync(["forecast"], writer, CancellationToken.None);

        Assert.Equal(1, exitCode);
        Assert.Contains("Unknown command 'forecast'.", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CliRun_UnsupportedArgumentsReturnFailure()
    {
        using var writer = new StringWriter();

        int exitCode = await AetherionCliHost.RunAsync(["run", "--unknown"], writer, CancellationToken.None);

        Assert.Equal(1, exitCode);
        Assert.Contains("Unsupported arguments.", writer.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CliRun_CancellationReturnsCanceledExitCode()
    {
        using var writer = new StringWriter();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        int exitCode = await AetherionCliHost.RunAsync(["run"], writer, cancellationSource.Token);

        Assert.Equal(130, exitCode);
        Assert.Contains("Operation canceled.", writer.ToString(), StringComparison.Ordinal);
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
            .Select(include => Path.GetFileNameWithoutExtension(include!.Replace('\\', '/')))
            .ToArray();
    }
}
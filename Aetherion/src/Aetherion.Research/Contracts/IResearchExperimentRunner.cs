namespace Aetherion.Research.Contracts;

public interface IResearchExperimentRunner
{
    Task<ResearchExperimentResult> RunAsync(ResearchExperimentRequest request, CancellationToken cancellationToken);
}
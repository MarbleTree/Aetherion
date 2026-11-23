using Aetherion.Application.Contracts;
using Aetherion.Research.Contracts;

namespace Aetherion.Application;

public sealed class AetherionApplicationService
{
    private readonly IResearchExperimentRunner _researchExperimentRunner;

    public AetherionApplicationService(IResearchExperimentRunner researchExperimentRunner)
    {
        _researchExperimentRunner = researchExperimentRunner ?? throw new ArgumentNullException(nameof(researchExperimentRunner));
    }

    public async Task<RunResearchExperimentResult> RunExperimentAsync(
        RunResearchExperimentCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ResearchExperimentResult experimentResult = await _researchExperimentRunner.RunAsync(command.Request, cancellationToken).ConfigureAwait(false);
        return new RunResearchExperimentResult(experimentResult);
    }
}
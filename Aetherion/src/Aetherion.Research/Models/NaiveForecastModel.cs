using System.Collections.Immutable;
using Aetherion.Research.Configuration;
using Aetherion.Research.Contracts;

namespace Aetherion.Research.Models;

public sealed class NaiveForecastModel : IForecastModel
{
    public ForecastModelIdentity Identity { get; } = new("baseline.naive", "1.0");

    public Task<ForecastModelResult> ForecastAsync(ForecastModelRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureEmptyConfiguration(request.ModelConfiguration);

        decimal originAdjustedClose = request.TrainingObservations[^1].Bar.AdjustedClose
            ?? throw new InvalidOperationException("The validated origin observation has no adjusted close.");
        ImmutableArray<ForecastHorizonResult>.Builder forecasts = ImmutableArray.CreateBuilder<ForecastHorizonResult>(request.Targets.Length);
        foreach (ForecastTarget target in request.Targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            forecasts.Add(new ForecastHorizonResult(
                target.Horizon,
                target.TargetSession,
                ForecastStatus.Success,
                originAdjustedClose));
        }

        ForecastModelResult result = new(
            Identity,
            request.Instrument,
            request.OriginSession,
            request.OriginInformationCutoffUtc,
            forecasts.ToImmutable());
        result.ValidateFor(request, Identity);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(result);
    }

    private static void EnsureEmptyConfiguration(CanonicalJsonConfiguration configuration)
    {
        if (!string.Equals(configuration.CanonicalJson, CanonicalJsonConfiguration.Empty.CanonicalJson, StringComparison.Ordinal))
        {
            throw new ArgumentException("The naive baseline does not support model configuration parameters.", nameof(configuration));
        }
    }
}

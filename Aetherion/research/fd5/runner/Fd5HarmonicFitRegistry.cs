using System.Text.Json;
using TensorSpace.Core.Data;
using TensorSpace.Core.Execution;

namespace Aetherion.FD5.Runner;

public sealed class Fd5HarmonicFitRegistry
{
    private readonly object _sync = new();
    private readonly Dictionary<string, Entry> _fits = new(StringComparer.Ordinal);

    public Fd5HarmonicFitAttemptResult AttemptOnce(Fd5HarmonicFitRequest request, NumericContext? context = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        string key = CreateKey(request);
        lock (_sync)
        {
            if (_fits.TryGetValue(key, out Entry? entry))
            {
                if (!ReferenceEquals(entry.Source, request.UntaperedResidual))
                {
                    throw new InvalidOperationException("A repeated FD5.3 fit key supplied an equal-or-different residual object instead of the exact source instance.");
                }

                if (entry.Fit.Diagnostics.FitId != request.FitId)
                {
                    throw new InvalidOperationException("A repeated FD5.3 fit key attempted to change its canonical fit_id.");
                }

                return entry.Fit;
            }

            Fd5HarmonicFitAttemptResult result = Fd5HarmonicFitRunner.Attempt(request, context);
            _fits.Add(key, new Entry(request.UntaperedResidual, result));
            return result;
        }
    }

    public IReadOnlyCollection<Fd5HarmonicFitAttemptResult> Results
    {
        get
        {
            lock (_sync)
            {
                return _fits.Values.Select(entry => entry.Fit).ToArray();
            }
        }
    }

    private static string CreateKey(Fd5HarmonicFitRequest request) => string.Join('\0',
        request.ConfigurationId,
        request.SelectionId,
        request.FrequencySource,
        JsonSerializer.Serialize(request.OrderedFrequencyTokens),
        request.SourceRepresentationId);

    private sealed record Entry(SampledSeries Source, Fd5HarmonicFitAttemptResult Fit);
}
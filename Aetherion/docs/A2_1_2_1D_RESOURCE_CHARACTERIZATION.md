# Aetherion A2.1.2.1d — Resource Characterization

**Status:** Measured with the existing sequential runner; descriptive observations only. No timing threshold is part of regression acceptance, and no performance optimization or parallel execution was introduced.

## Environment and method

- Measurement date: 2026-12-01.
- CPU: AMD Ryzen 9 7940HS, 8 cores / 16 logical processors.
- Operating system: Windows 11 Pro x64, build `10.0.26300`; process architecture X64.
- .NET runtime: `10.0.15`; SDK `11.0.100`.
- TensorSpace: accepted T5 source `499e2dff34637386bdea82663d0871fe08fe6392`; approved package/assembly hashes as listed in [the dependency record](A2_1_1_SIGNAL_TRANSFORMATION.md).
- System RAM: 27.79 GiB total; approximately 14.54 GiB available before the profile sequence.
- Workload: one fixed 630-session positive synthetic source, accepted NYSE calendar and closure, strict point-in-time admission, fixed E01–E04 matrix, 126 fitting observations, unchanged 0/1/2/4 warm-up.
- For each profile, a separate `dotnet` process performed one unmeasured warm-up followed by three measured repetitions. Release configuration, no attached debugger. Timings and allocation/heap columns are the arithmetic mean of the three measured repetitions. The sampled working-set value is the process-lifetime maximum from the runner's 10 ms sampler, so it includes startup/warm-up and all three repetitions.
- The runner recorded import preparation, preflight, and execution separately. `GC.GetTotalAllocatedBytes` reports allocated managed bytes, not retained bytes. Full-GC heap observations bracket execution. The retained-heap delta is a sampled estimate, not an exact object-graph measurement. The process working set is sampled and is not a total-process-memory guarantee.

## Time and memory observations

Times are milliseconds; sizes are bytes. Values are measured averages except sampled process peak working set.

| Profile | Candidates | Max attempts | Import | Preflight | Execution | Total | Managed allocated | Heap before execution | Heap after execution | Retained heap delta estimate | Sampled peak working set |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| P01 | 10 | 40 | 30.48 | 44.99 | 246.75 | 331.33 | 117,906,504 | 4,105,397 | 7,206,232 | 3,100,835 | 83,881,984 |
| P02 | 50 | 200 | 26.07 | 49.39 | 575.67 | 670.06 | 517,061,416 | 4,978,632 | 21,804,627 | 16,825,995 | 109,305,856 |
| P03 | 100 | 400 | 25.94 | 85.73 | 908.05 | 1,049.22 | 1,018,529,776 | 5,736,099 | 39,723,003 | 33,986,904 | 124,870,656 |
| P04 | 250 | 1,000 | 25.73 | 200.74 | 2,221.96 | 2,490.18 | 2,541,152,616 | 8,026,387 | 93,459,379 | 85,432,992 | 185,262,080 |
| P05 | 500 | 2,000 | 27.93 | 399.28 | 4,393.07 | 4,898.78 | 5,142,080,488 | 11,508,851 | 182,571,603 | 171,062,752 | 283,705,344 |

## Retained-result and population counts

These are exact runner counters for one completed measured result at the listed scale, except that coordinate/diagnostic quantities are reference occurrences and may repeat the same underlying source mapping/diagnostic across result surfaces.

| Profile | Eligible configurations | Attempted | Successful | Retained series-value occurrences | Coordinate-reference occurrences | Diagnostic-reference occurrences | Warning-reference occurrences | Aggregates | Primary comparisons | Supplementary comparisons |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| P01 | 40 | 40 | 40 | 20,040 | 256,740 | 1,680 | 0 | 80 | 30 | 30 |
| P02 | 200 | 200 | 200 | 100,200 | 1,283,700 | 8,080 | 0 | 80 | 150 | 150 |
| P03 | 400 | 400 | 400 | 200,400 | 2,567,400 | 16,080 | 0 | 80 | 300 | 300 |
| P04 | 1,000 | 1,000 | 1,000 | 501,000 | 6,418,500 | 40,080 | 0 | 80 | 750 | 750 |
| P05 | 2,000 | 2,000 | 2,000 | 1,002,000 | 12,837,000 | 80,080 | 0 | 80 | 1,500 | 1,500 |

All profiles completed their exact candidate and attempt schedules. P05 is the largest requested measured profile (500 origins/2,000 attempts) and completed without observed failure. The production hard ceiling is 2,000 candidate origins and 8,000 configuration attempts; no profile at that ceiling was run. The counters confirm linear growth in retained series and coordinate references at these fixed controls, while preflight and execution time increased with candidate count. This is not a claim about asymptotic behavior outside the measured sizes.

R1 did not change the production research engine, profiling runner, or retained-result accounting. It added validation-only preparation/mapping projections, so the accepted P01–P05 measurements above were preserved without a profiling rerun.

## Reproduction

Run each profile in its own fresh `dotnet` process after building the Release validation tool as described in [scientific integration](A2_1_2_1D_SCIENTIFIC_INTEGRATION_AND_VALIDATION.md). From the solution directory, give each run a unique temporary root and output path; the GUID prevents collisions with prior runs:

```powershell
$runner = '.\tools\Aetherion.ScientificValidation\bin\Release\net10.0\Aetherion.ScientificValidation.dll'
$runId = [Guid]::NewGuid().ToString('N')
dotnet $runner resource 10  (Join-Path $env:TEMP "Aetherion-1d-$runId-P01") (Join-Path $env:TEMP "Aetherion-1d-$runId-P01.json")
dotnet $runner resource 50  (Join-Path $env:TEMP "Aetherion-1d-$runId-P02") (Join-Path $env:TEMP "Aetherion-1d-$runId-P02.json")
dotnet $runner resource 100 (Join-Path $env:TEMP "Aetherion-1d-$runId-P03") (Join-Path $env:TEMP "Aetherion-1d-$runId-P03.json")
dotnet $runner resource 250 (Join-Path $env:TEMP "Aetherion-1d-$runId-P04") (Join-Path $env:TEMP "Aetherion-1d-$runId-P04.json")
dotnet $runner resource 500 (Join-Path $env:TEMP "Aetherion-1d-$runId-P05") (Join-Path $env:TEMP "Aetherion-1d-$runId-P05.json")
```

Each invocation enforces the frozen profile, generates and imports the deterministic source, runs strict preflight, and performs the unmeasured warm-up plus three measured repetitions. Do not execute multiple profiles concurrently; that would distort timing and working-set evidence. Temporary JSON is local, nonauthoritative measurement output and is not committed.

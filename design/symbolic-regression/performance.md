# Performance and migration evidence

[Overview](README.md) · [Checklist](implementation.md) · [Acceptance](acceptance.md)

## Reference for the ordinary path

One pre-change Release run on revision `ebf194b01650d56d756af54cb1296844a07647de` used .NET 10.0.16 on x64, 20 logical processors and a vector width of four doubles. It measures the existing implementation. These are starting values for repeating the experiment under comparable conditions.

| Workload                        | Unit                        | Median µs | Allocated bytes per unit in the final batch |
| ------------------------------- | --------------------------- | --------: | ------------------------------------------: |
| Compile                         | tree                        |    0.7374 |                                     2168.86 |
| Interpret with reused workspace | compiled tree over 500 rows |    1.8758 |                                       51.25 |
| Evaluate with scaling           | tree over 500 rows          |    3.4312 |                                     2356.13 |
| Create                          | candidate                   |    1.0165 |                                     3223.90 |
| Cross                           | child                       |    0.3981 |                                      379.80 |
| Mutate                          | child                       |    0.3833 |                                      783.06 |
| GA with refinement              | run                         |   62322.1 |                                   188605296 |

Use a 1,000-tree pool with 13,498 total nodes, maximum length 25 and depth 8, three double features, data seed 1, tree seed 5 and job seed 77. The small GA uses population 100, ten generations, mutation probability 0.25, tournament size three and up to ten refinement iterations. The reference harness is in the private snapshot under `phase-3/checks/pre-overhaul`.

## Measurement protocol

- Rebuild both revisions in Release with the same SDK and machine. Report processor, runtime and SIMD width. Alternate warmed-up runs. Record the distribution, allocations and seed policy. Compare the same trees and observations. If generation changes, replay fixed fixtures as well as running the full search.
- Keep scaling identical. Separate compilation, repeated interpretation, scoring, variation and full runs. Measure new and aged populations. Target at most 5% scalar overhead and no extra bytes per ordinary node for unused optional capabilities. Investigate noise before attributing a regression to the new design.
- The allocation column uses process-wide counters for the last measured batch. It can include unrelated work. Measure retained node layout and path-copy costs separately.
- For [#24](https://github.com/heal-research/HeuristicLib/issues/24), compare grammar-aware creation, mutation and crossover with legacy behavior on population-sized batches across representative sizes. Measure validity, rejection and allocation alongside elapsed time. The ordinary baseline above cannot answer this comparison.

## Migration scope

The initial Roslyn syntax scan found 536 candidate sites in 60 files, including 94 calls spelled `Constant`, 142 spelled `FixedConstant`, 116 explicit search space constructions and 36 explicit regression problem constructions. The counts are leads. Resolve symbols before changing callers. Scan aliases, target-typed creation, saved text, documentation and interop separately.

Twenty-one earlier standalone probes completed successfully. They used different generations of the prototypes. No integrated speed, compatibility or correctness claim follows from those runs.

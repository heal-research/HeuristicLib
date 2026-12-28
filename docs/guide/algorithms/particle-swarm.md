# Particle swarm

A particle swarm searches a box of real vectors with a group of moving points. Each particle remembers the best position it has visited, hears about the best positions of a few others, and is drawn to both (Kennedy and Eberhart, 1995). Use it when a mutation or crossover for your real vectors is hard to choose.

## How does a particle move?

<ConceptFlow :steps="[['Keep moving', 'Retain a share of the last velocity, the inertia'], ['Look back', 'Be drawn to the best position the particle has visited'], ['Listen', 'Be drawn to the best position its informants have visited'], ['Evaluate', 'Score the new position and remember it if it is better']]">

All particles move at the same time, so each iteration evaluates the whole swarm once.

</ConceptFlow>

In standard particle swarm optimization 2011, the particles move one after another in random order instead (Clerc, 2012).

Random numbers scale the two attractions in every step, so particles explore the area around the remembered positions instead of jumping onto them.

## Run a swarm

Construct `ParticleSwarmOptimization` directly. It needs no operators, only a problem whose variables all have finite bounds.

::: details Namespaces for the example
<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ParticleSwarmDocumentationSpecs.cs#particle-swarm-imports{csharp}
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ParticleSwarmDocumentationSpecs.cs#particle-swarm-run{csharp}

Read the result from `PersonalBests`. `Population` holds the current positions, and particles leave good positions again. To resume a search, pass the last state as `initialState` and change the seed. The state holds the velocities, the remembered positions and the links between the particles.

## Choose who informs whom

The topology decides how fast news of a good position travels.

| Topology              | Informants of a particle                                                                              | Effect                                                 |
| --------------------- | ----------------------------------------------------------------------------------------------------- | ------------------------------------------------------ |
| `GlobalSwarmTopology` | All particles                                                                                         | Gathers fast, and can settle on the first good region  |
| `RingSwarmTopology`   | Its nearest neighbors in a ring, one on each side by default                                          | Gathers slowly, and explores several regions meanwhile |
| `RandomSwarmTopology` | A few random particles, drawn again after an iteration without improvement of the best known position | The default, between the other two                     |

Eberhart and Kennedy (1995) compared the global and the ring model. Clerc (2012) describes the random one. Derive a record from `SwarmTopology` for a topology of your own.

## Match the velocity update to the problem

`VelocityUpdate.Spherical`, the default, draws the attraction from a sphere (Clerc, 2012). It does not prefer the directions of the coordinate axes, so it suits variables that depend on each other. The sphere is equally wide in every variable, so variables with much wider bounds than others dominate the search. Scale the variables to similar ranges in that case.

`VelocityUpdate.Componentwise` draws separate random factors for every variable (Shi and Eberhart, 1998). It suits problems whose variables can be optimized one by one or have different ranges, and swarms with fixed links:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ParticleSwarmDocumentationSpecs.cs#particle-swarm-ring{csharp}

## Decide what happens at the bounds

A particle never leaves the search space. With `BoundHandling.TurnBack` it stops at the bound and turns back with half its speed (Clerc, 2012). With `BoundHandling.Reflect` the bound acts as a mirror. The rule for the bounds can have a large effect on the result (Helwig et al., 2013), so compare both.

## Choose the next experiment

Keep the inertia and the attractions at first. Vary `SwarmSize`, the topology and the velocity update [under the same evaluation budget](/examples/compare-algorithms#give-every-algorithm-the-same-budget). If variables depend strongly on each other or differ in scale, compare [CMA-ES](./cma-es). The [defaults](/reference/algorithms#particleswarmoptimizationdefaults) list every setting.

## References

- Clerc, M. (2012). [Standard particle swarm optimisation](https://hal.science/hal-00764996). HAL hal-00764996.
- Eberhart, R. and Kennedy, J. (1995). [A new optimizer using particle swarm theory](https://doi.org/10.1109/MHS.1995.494215). MHS'95, Proceedings of the Sixth International Symposium on Micro Machine and Human Science, 39–43.
- Helwig, S., Branke, J. and Mostaghim, S. (2013). [Experimental analysis of bound handling techniques in particle swarm optimization](https://doi.org/10.1109/TEVC.2012.2189404). IEEE Transactions on Evolutionary Computation 17(2), 259–271.
- Kennedy, J. and Eberhart, R. (1995). [Particle swarm optimization](https://doi.org/10.1109/ICNN.1995.488968). Proceedings of ICNN'95 – International Conference on Neural Networks 4, 1942–1948.
- Shi, Y. and Eberhart, R. (1998). [A modified particle swarm optimizer](https://doi.org/10.1109/ICEC.1998.699146). 1998 IEEE International Conference on Evolutionary Computation Proceedings, 69–73.

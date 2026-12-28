using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Goes through the neighbors of another neighborhood in random order, each once.</summary>
/// <remarks>
/// A first-improvement search over a fixed order takes the improvements at the front of the list more often. A random
/// order avoids that. The other neighborhood lists all of its moves before the first neighbor is returned, but the order is
/// drawn only as far as the search reads, and no neighbor is built for it.
/// </remarks>
[Configuration("ShuffledNeighborhood")]
public sealed record ShuffledNeighborhood<TCandidate> : WrappingOperator<Exploration, TCandidate>
{
    public ShuffledNeighborhood(IOperator<Exploration, TCandidate> childOperator)
        : base(childOperator)
    { }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor(scope.Resolve(ChildOperator));
    }

    private sealed class Executor(IExplorationExecutor<TCandidate> child) : ExplorationExecutor<TCandidate>
    {
        // The largest batch size keeps the moves of one kind together, so that a shuffled batch is scored in one call.
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            var batches = child.Explore(current, int.MaxValue, random.Fork(nameof(ChildOperator))).ToArray();
            var orderRandom = random.Fork("Order");
            var shuffled = batches is [var single]
                ? Shuffle(Enumerable.Range(0, single.Count).ToArray(), batchSize, orderRandom).Select(single.Select)
                : Shuffle(
                    batches.SelectMany(static batch => Enumerable.Range(0, batch.Count).Select(index => (batch, index))).ToArray(),
                    batchSize, orderRandom)
                    .Select(picks => Neighbors.Mix(current, picks));

            // An iterator, so that reading the sequence again starts with a new order array and the same draws.
            foreach (var neighbors in shuffled)
                yield return neighbors;
        }

        // The Fisher-Yates shuffle, stopped where the search stops reading.
        private static IEnumerable<T[]> Shuffle<T>(T[] items, int batchSize, IRandomNumberGenerator random)
        {
            for (var start = 0; start < items.Length;)
            {
                var batch = new T[Math.Min(batchSize, items.Length - start)];
                for (var i = 0; i < batch.Length; i++, start++)
                {
                    var picked = random.NextInt(start, items.Length);
                    batch[i] = items[picked];
                    items[picked] = items[start];
                }

                yield return batch;
            }
        }
    }
}

public static class ShuffledNeighborhoodExtensions
{
    extension<TCandidate>(IOperator<Exploration, TCandidate> neighborhood)
    {
        /// <summary>Returns the neighborhood whose neighbors come in random order, each once.</summary>
        public ShuffledNeighborhood<TCandidate> Shuffled() => new(neighborhood);
    }
}

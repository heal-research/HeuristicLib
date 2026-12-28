using System.Text;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// The descent graph of a run, built one generation at a time.
/// </summary>
/// <remarks>
/// This is an accumulator: one mutable graph that grows while the run executes, and reading it means reading that
/// graph. <see cref="Read"/> is safe during the run. The generations and nodes are live views, so read them once the run
/// has finished. Its own writes take a lock so one run can collect observations from concurrent boundaries.
/// </remarks>
public class GenealogyGraph<TCandidate> : IRunResult, IRowSource<GenealogyRow<TCandidate>>
    where TCandidate : notnull
{
    private readonly Lock sync = new();
    private readonly List<Dictionary<TCandidate, Node>> nodes = [];
    private readonly IEqualityComparer<TCandidate> equality;
    // The version at which each generation was closed. From then on, its nodes keep their parents, layer and rank.
    private readonly List<long> closedAt = [];
    private long version;
    private int nextId;

    public GenealogyGraph(IEqualityComparer<TCandidate> equality)
    {
        nodes.Add(new Dictionary<TCandidate, Node>(equality));
        this.equality = equality;
    }

    /// <summary>How many generations the graph holds, including the one in progress.</summary>
    public int GenerationCount { get { lock (sync) return nodes.Count; } }

    /// <summary>The nodes of one generation, counting from the oldest.</summary>
    public IReadOnlyCollection<Node> Generation(int index)
    {
        lock (sync)
            return nodes[index].Values;
    }

    /// <summary>The generation being built.</summary>
    public IReadOnlyCollection<Node> CurrentGeneration
    {
        get { lock (sync) return nodes[^1].Values; }
    }

    /// <summary>Copies the nodes that are new or can have changed since an earlier read, oldest generation first.</summary>
    /// <remarks>
    /// A reader keeps the generations that it has seen closed. If the graph keeps only the latest generations, the older ones
    /// have no nodes, and a reader receives the remaining nodes again after each generation.
    /// </remarks>
    public RowSlice<GenealogyRow<TCandidate>> Read(ResultCursor since)
    {
        lock (sync)
        {
            var unchanged = since.Version == version ? nodes.Count : closedAt.Count(change => change <= since.Version);
            var keep = since.Version <= version && since.Rows <= nodes.Sum(generation => generation.Count)
                ? Math.Min(since.Rows, nodes.Take(unchanged).Sum(generation => generation.Count))
                : 0;

            var rows = new List<GenealogyRow<TCandidate>>();
            var skip = keep;
            foreach (var generation in nodes)
            {
                // Skipping nodes visits them, so a kept generation is passed as a whole.
                if (skip < generation.Count)
                    rows.AddRange(generation.Values.Skip(skip).Select(node => node.ToRow()));
                skip = Math.Max(0, skip - generation.Count);
            }
            return new(keep, version, rows.ToValueArray());
        }
    }

    public void AddConnection(ICollection<TCandidate> parent, TCandidate child)
    {
        lock (sync)
        {
            var current = nodes[^1];
            if (current.ContainsKey(child) && parent.Any(x => equality.Equals(x, child)))
            {
                return; // operators sometimes just "give up" and return one of the parents as child
            }
            version++;

            var parentNodes = parent.Where(x => !equality.Equals(x, child))
                                    .Select(x => current.TryGetValue(x, out var node) ? node : null)
                                    .Where(x => x is not null)
                                    .Cast<Node>()
                                    .ToArray();
            if (current.TryGetValue(child, out var existingChild))
            {
                foreach (var parentNode in parentNodes)
                    existingChild.MergeParent(parentNode);

                return;
            }

            var layer = parentNodes.Length > 0 ? parentNodes.Max(x => x.Layer) + 1 : 1;
            var childNode = new Node(nextId++, child, nodes.Count - 1, layer, -1);
            current.Add(child, childNode);
            foreach (var parentNode in parentNodes)
                parentNode.Link(childNode);
        }
    }

    /// <summary>Closes the generation in progress and starts the next one with the survivors.</summary>
    /// <param name="survivors">The survivors, best first. Equal survivors become one node, ranked by the first of them.</param>
    /// <param name="saveSpace">Keeps parent links for the latest generation only.</param>
    public void SetAsNewGeneration(IEnumerable<TCandidate> survivors, bool saveSpace = false)
    {
        lock (sync)
        {
            var current = nodes[^1];
            var newGeneration = new Dictionary<TCandidate, Node>(current.Comparer);
            foreach (var (rank, survivor) in survivors.Index())
            {
                if (newGeneration.ContainsKey(survivor))
                    continue;

                var newNode = new Node(nextId++, survivor, nodes.Count, 0, rank);
                newGeneration.Add(survivor, newNode);
                if (current.TryGetValue(survivor, out var oldNode))
                    oldNode.Link(newNode);
            }

            // only keep parents for the last generation to save space
            if (saveSpace && nodes.Count > 1)
            {
                foreach (var node in current.Values.Where(x => x.Layer == 0))
                    node.ForgetParents();

                nodes[^2].Clear();
            }

            nodes.Add(newGeneration);
            closedAt.Add(++version);
        }
    }

    /// <summary>
    /// For every candidate of the generation before the one in progress, the average rank of its descendants.
    /// A candidate without a ranked descendant contributes <see cref="double.NaN"/>. Empty while the graph holds
    /// fewer than two generations.
    /// </summary>
    internal ImmutableArray<double> AverageDescendantRanksOfPreviousGeneration()
    {
        lock (sync)
        {
            if (nodes.Count < 2)
                return [];

            var averages = ImmutableArray.CreateBuilder<double>();
            foreach (var survivor in nodes[^2].Values.Where(node => node.Layer == 0).OrderBy(node => node.Rank))
            {
                var ranks = survivor.Descendants().Where(node => node.Rank >= 0).Select(node => (double)node.Rank);
                averages.Add(ranks.DefaultIfEmpty(double.NaN).Average());
            }

            return averages.ToImmutable();
        }
    }

    /// <summary>
    /// Renders the graph in the DOT language. Ranked survivors sit on one row per generation, and a node drawn as a
    /// double circle carries the value of a survivor it descends from unchanged.
    /// </summary>
    public string ToGraphViz()
    {
        lock (sync)
        {
            StringBuilder sb = new();
            sb.AppendLine("digraph G {");
            sb.AppendLine("rankdir=TB;");

            foreach (var (generationId, generation) in nodes.Select((x, i) => (i, x.Values)))
            {
                if (generation.Count == 0)
                {
                    continue;
                }

                sb.AppendLine($"subgraph cluster_gen{generationId} {{");
                sb.AppendLine($"label=\"Generation {generationId}\"");
                foreach (var layer in generation.GroupBy(x => x.Layer).OrderBy(x => x.Key))
                {
                    sb.AppendLine($"subgraph cluster_gen{generationId}_{layer.Key} {{");
                    sb.AppendLine("label=\"\"");
                    sb.AppendLine(layer.Key != 0 ? "style=invis;" : "style=solid;");
                    sb.AppendLine("{");
                    sb.AppendLine("rank=same;");

                    if (layer.Key != 0)
                    {
                        foreach (var node in layer)
                        {
                            sb.AppendLine($"\"{node.Id}\" [label = {node.Id}, shape={Shape(node)}]");
                        }
                    }
                    else
                    {
                        var ranked = layer.Where(x => x.Rank != -1).OrderBy(x => x.Rank).ToArray();
                        foreach (var node in ranked)
                        {
                            sb.AppendLine($"\"{node.Id}\" [label = {node.Id}, shape={Shape(node)}]");
                        }

                        // set invisible edges to help ranked-layout
                        for (var i = 0; i < ranked.Length - 1; i++)
                        {
                            sb.AppendLine($"\"{ranked[i].Id}\"->\"{ranked[i + 1].Id}\" [style=invis]");
                        }
                    }

                    sb.AppendLine("}");
                    sb.AppendLine("}");
                }

                sb.AppendLine("}");
            }

            foreach (var node in nodes.SelectMany(x => x.Values))
            {
                foreach (var parent in node.Parents)
                {
                    sb.AppendLine($"\"{parent.Id}\"->\"{node.Id}\"");
                }
            }

            sb.AppendLine("}");
            return sb.ToString();
        }
    }

    private string Shape(Node node) =>
        node.Parents.Any(parent => equality.Equals(parent.Value, node.Value) && parent.Layer == 0)
            ? "doublecircle"
            : "circle";

    /// <summary>
    /// One candidate in the graph. Its links are live: the graph adds to them while the run builds it.
    /// </summary>
    public sealed class Node(int id, TCandidate value, int generation, int layer, int rank)
    {
        private readonly HashSet<Node> children = [];
        private readonly HashSet<Node> parents = [];

        public int Id { get; } = id;
        public TCandidate Value { get; } = value;
        public int Generation { get; } = generation;
        /// <summary>Survivors start at layer zero. Observing another parent can move an offspring and its descendants deeper.</summary>
        public int Layer { get; private set; } = layer;
        /// <summary>The position of a survivor in its generation, counting from the best at zero, or -1 for an offspring.</summary>
        public int Rank { get; } = rank;

        public IReadOnlyCollection<Node> Children => children;
        public IReadOnlyCollection<Node> Parents => parents;

        /// <summary>Every node reachable by following children, breadth first and each one once.</summary>
        public IEnumerable<Node> Descendants() => Reachable(node => node.children);

        /// <summary>Every node reachable by following parents, breadth first and each one once.</summary>
        public IEnumerable<Node> Ancestors() => Reachable(node => node.parents);

        internal void Link(Node child)
        {
            children.Add(child);
            child.parents.Add(this);
        }

        internal void MergeParent(Node parent)
        {
            if (Layer == 0)
                return;

            if (parent.Layer >= Layer)
            {
                var descendants = Descendants().ToArray();
                if (descendants.Contains(parent))
                    return;

                // A deeper parent raises this node and can raise its descendants. Their old layer order
                // visits every parent before its children, including where two paths meet again.
                Layer = parent.Layer + 1;
                foreach (var descendant in descendants.OrderBy(node => node.Layer))
                    descendant.Layer = descendant.parents.Max(node => node.Layer) + 1;
            }

            parent.Link(this);
        }

        internal void ForgetParents() => parents.Clear();

        internal GenealogyRow<TCandidate> ToRow() =>
            new(Id, Generation, Layer, Rank, Value, [.. parents.Select(parent => parent.Id).Order()]);

        private IEnumerable<Node> Reachable(Func<Node, HashSet<Node>> step)
        {
            var seen = new HashSet<Node> { this };
            var queue = new Queue<Node>();
            queue.Enqueue(this);

            while (queue.TryDequeue(out var current))
            {
                foreach (var next in step(current))
                {
                    if (!seen.Add(next))
                        continue;

                    yield return next;
                    queue.Enqueue(next);
                }
            }
        }
    }
}

/// <summary>One node of a genealogy as it was at one moment, with the identifiers of its parents instead of links.</summary>
/// <param name="Id">Unique within the graph.</param>
/// <param name="Generation">Counts from the oldest.</param>
/// <param name="Layer">Zero for a survivor, deeper for each step of variation within the generation.</param>
/// <param name="Rank">The position of a survivor in its generation, counting from the best at zero, or -1 for an offspring.</param>
/// <param name="Candidate">The candidate of the node.</param>
/// <param name="Parents">The identifiers of its parents in ascending order. Their rows are in the same table.</param>
public sealed record GenealogyRow<TCandidate>(int Id, int Generation, int Layer, int Rank, TCandidate Candidate, ValueArray<int> Parents);

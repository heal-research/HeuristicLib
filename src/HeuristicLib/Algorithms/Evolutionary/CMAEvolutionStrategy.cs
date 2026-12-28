using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Optimizes real vectors by sampling a normal distribution and adapting its mean, step size and covariance matrix to
/// the best samples (CMA-ES).
/// </summary>
/// <remarks>
/// Implements the (μ/μ_W, λ)-CMA-ES with negative recombination weights and the default parameters of Hansen (2016),
/// The CMA Evolution Strategy: A Tutorial, arXiv:1604.00772. It uses only the ranking of the candidates, so any
/// objective with a total order works. A <c>NaN</c> quality ranks last.
/// <para>
/// The algorithm learns the scales of the variables and the dependencies between them by itself. Each generation
/// decomposes the covariance matrix, which takes time cubic and memory quadratic in the number of variables.
/// </para>
/// <para>
/// Every evaluated candidate lies within the bounds. A smooth mapping moves the samples into them before evaluation. It
/// changes only values outside the bounds or close to them, within 5% of the distance between the two bounds of a
/// variable. The strategy therefore finds an optimum on a bound without resampling or penalties.
/// </para>
/// <para>
/// The run ends by itself when continuing is pointless, for the reason in
/// <see cref="CMAEvolutionStrategyState.StopReason"/>. It does not restart.
/// </para>
/// </remarks>
#pragma warning disable S101
[Configuration("CMAEvolutionStrategy")]
public record CMAEvolutionStrategy
#pragma warning restore S101
    : IterativeAlgorithm<CMAEvolutionStrategy, RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, CMAEvolutionStrategyState>
{
    /// <summary>
    /// Gets the number of candidates λ sampled each generation, or <see langword="null"/> for 4 + ⌊3 ln n⌋ with n
    /// variables. The expected value is at least that default.
    /// </summary>
    /// <remarks>
    /// A larger population searches more globally and copes better with noise, but converges more slowly per evaluation.
    /// Values below two are rejected, because one candidate leaves nothing to select.
    /// </remarks>
    public int? PopulationSize { get; init; }

    /// <summary>
    /// Gets the initial standard deviation of each variable, with one value for all variables or one for each, or
    /// <see langword="null"/> for 30% of the distance between its bounds. The optimum should lie within about three
    /// of them from the start. The expected values are positive and finite.
    /// </summary>
    /// <remarks>
    /// Their ratios also set the units the algorithm measures the variables in. Negative values act as their absolute
    /// values. Zero and values that are not finite are rejected, because they leave no distribution to adapt. To fix
    /// a variable, give it equal bounds. A variable without two finite bounds needs a value here.
    /// </remarks>
    public RealVector? InitialStepSizes { get; init; }

    /// <summary>Gets the creator of the one candidate the first generation is sampled around. It is not evaluated itself.</summary>
    /// <remarks>To start from a known vector, use <c>new NormalDistributedCreator(start, 0.0)</c>.</remarks>
    public IOperator<Creation, RealVector> Creator { get; init; } = CMAEvolutionStrategyDefaults.Creator();

    /// <summary>Evaluates the candidates of each generation.</summary>
    public IOperator<Evaluation, RealVector> Evaluator { get; init; } = CMAEvolutionStrategyDefaults.Evaluator();

    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// A nonpositive limit completes before the first generation is produced. Difficult problems need more generations
    /// than the default from about 20 variables on. Without a limit, a run on a noisy problem may never end.
    /// </remarks>
    public int? MaximumGenerations { get; init; } = CMAEvolutionStrategyDefaults.MaximumGenerations;

    public static Parameter<CMAEvolutionStrategy, int?> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

    public static Parameter<CMAEvolutionStrategy, RealVector?> InitialStepSizesParameter { get; } =
        new(nameof(InitialStepSizes), static algorithm => algorithm.InitialStepSizes, static (algorithm, value) => algorithm with { InitialStepSizes = value });

    public static Parameter<CMAEvolutionStrategy, IOperator<Creation, RealVector>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<CMAEvolutionStrategy, IOperator<Evaluation, RealVector>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<CMAEvolutionStrategy, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, InitialStepSizesParameter, CreatorParameter, EvaluatorParameter, MaximumGenerationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
        context.Require(PopulationSize is null or >= 2, PopulationSizeParameter, "must be at least 2");
        if (InitialStepSizes is not null)
            context.Require(InitialStepSizes.All(value => double.IsFinite(value) && value != 0), InitialStepSizesParameter, "must be finite and not zero");
        if (context.SearchSpace is not BoundedRealVectorSearchSpace searchSpace)
            return;

        context.Require(searchSpace.Length > 0, "needs at least one variable");
        if (InitialStepSizes is null)
            context.Require(searchSpace.Minimum.All(double.IsFinite) && searchSpace.Maximum.All(double.IsFinite), InitialStepSizesParameter, "must be set, because not every variable has two finite bounds");
        else
            context.Require(Vector.AreBroadcastableTo(searchSpace.Length, InitialStepSizes), InitialStepSizesParameter, $"must hold one value or one for each of the {searchSpace.Length} variables");
    }

    protected override IterativeAlgorithmExecutor<CMAEvolutionStrategyState> CreateExecutor(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, CMAEvolutionStrategyState> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var creator = scope.Resolve(Creator);
        var searchSpace = scope.SearchSpace;
        var populationSize = PopulationSize ?? CMAEvolutionStrategyDefaults.PopulationSize(searchSpace.Length);
        var scales = new RealVector(Enumerable.Range(0, searchSpace.Length).Select(i => GetInitialStepSize(i, searchSpace)));
        return new Executor(interceptor, evaluator, creator, searchSpace, scales, populationSize, MaximumGenerations, scope.Problem.Objective.GetRequiredTotalOrder(), scope.CancellationToken);
    }

    private double GetInitialStepSize(int variable, BoundedRealVectorSearchSpace searchSpace)
    {
        var (minimum, maximum) = (searchSpace.GetMinimum(variable), searchSpace.GetMaximum(variable));
        if (minimum >= maximum)
            return 0;
        if (InitialStepSizes is not null)
            return Math.Abs(InitialStepSizes.BroadcastAt(variable));

        // Halving the bounds first keeps the distance between extreme bounds finite.
        return 2 * CMAEvolutionStrategyDefaults.InitialStepSizeRatio * ((maximum / 2) - (minimum / 2));
    }

    private sealed class Executor(
        IInterceptionExecutor<CMAEvolutionStrategyState>? interceptor,
        IEvaluationExecutor<RealVector> evaluator,
        ICreationExecutor<RealVector> creator,
        BoundedRealVectorSearchSpace searchSpace,
        RealVector scales,
        int populationSize,
        int? maximumGenerations,
        IComparer<ObjectiveVector> comparer,
        CancellationToken cancellationToken)
        : IterativeAlgorithmExecutor<CMAEvolutionStrategyState>(interceptor)
    {
        private readonly CovarianceMatrixAdaptation adaptation = new(searchSpace.Length, populationSize);
        private readonly SmoothBounds bounds = new(searchSpace);

        // The stopping criteria and the next generation need the same decomposition. It is found again by its
        // distribution, so a run that continues from another state computes its own.
        private CovarianceMatrixAdaptation.Eigensystem? lastEigensystem;

        protected override bool HasCompleted(int yieldedStateCount, CMAEvolutionStrategyState? previousState) =>
            previousState?.StopReason is not null || yieldedStateCount >= maximumGenerations;

        protected override bool IsTerminalState(CMAEvolutionStrategyState state, int yieldedStateCount, CMAEvolutionStrategyState? previousState, IRandomNumberGenerator random) =>
            state.StopReason is not null;

        protected override CMAEvolutionStrategyState ExecuteStep(CMAEvolutionStrategyState? previousState, IRandomNumberGenerator random)
        {
            var distribution = previousState?.Distribution
                ?? CovarianceMatrixAdaptation.CreateInitial(bounds.Invert(creator.Create(1, random.Fork(nameof(Creator)))[0]), scales);
            EnsureSizeMatches(distribution);
            var eigensystem = Decompose(distribution)
                ?? throw new InvalidOperationException("The distribution cannot be sampled. It has values that are not finite, a step size that is not positive, a negative generation, or a covariance matrix that is not positive definite or too ill-conditioned.");
            var samplingRandom = random.Fork("Sampling");
            var samples = new CovarianceMatrixAdaptation.Sample[populationSize];
            for (var i = 0; i < samples.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                samples[i] = CovarianceMatrixAdaptation.Draw(eigensystem, samplingRandom);
            }

            var candidates = samples.Select(sample => bounds.Map(sample.X)).ToArray();
            var evaluated = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Evaluator))));
            var ranking = Enumerable.Range(0, samples.Length).OrderBy(i => evaluated[i].ObjectiveVector, comparer).ToArray();

            var learned = adaptation.Update(distribution, [.. ranking.Select(i => samples[i])], cancellationToken);
            learned = learned with { Mean = bounds.Recenter(learned.Mean) };
            var previousBest = previousState?.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector).Min(comparer);
            var generationsWithEqualBest = previousBest is not null && comparer.Compare(previousBest, evaluated[ranking[0]].ObjectiveVector) == 0
                ? previousState!.GenerationsWithEqualBest + 1
                : 1;
            return new()
            {
                Population = Population.From(evaluated),
                Distribution = learned,
                GenerationsWithEqualBest = generationsWithEqualBest,
                StopReason = adaptation.FindStopReason(learned, Decompose(learned), generationsWithEqualBest)
            };
        }

        // The distribution comes from outside when a run starts from a state or an interceptor replaces it.
        private void EnsureSizeMatches(CMADistribution distribution)
        {
            var sizes = (int[])[distribution.Mean.Count, distribution.Scales.Count, distribution.StepSizePath.Count, distribution.CovariancePath.Count, distribution.Covariance.Rows, distribution.Covariance.Columns];
            if (sizes.Any(size => size != searchSpace.Length))
                throw new InvalidOperationException($"The search space has {searchSpace.Length} variables, but the mean, scales, paths and covariance matrix of the distribution have the sizes {string.Join(", ", sizes)}.");
        }

        private CovarianceMatrixAdaptation.Eigensystem? Decompose(CMADistribution distribution)
        {
            var eigensystem = lastEigensystem;
            if (!ReferenceEquals(eigensystem?.Distribution, distribution))
            {
                eigensystem = CovarianceMatrixAdaptation.Decompose(distribution);
                lastEigensystem = eigensystem;
            }

            return eigensystem;
        }
    }
}

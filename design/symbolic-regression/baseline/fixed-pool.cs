#:project ../../../src/HeuristicLib/HeuristicLib.csproj

// Freezes the 1,000 trees of the scalar workload as text, so later revisions can score and time the same candidates
// even if their creators draw differently.
//
//   export <file>   writes the seeded pool. Use it only on the base revision.
//   check <file>    parses the pool and compares membership, text and calibrated scores with the file.
//   seeded <file>   also requires the pool to equal the trees the creator draws. This holds on the base revision.
//
// Exit code 0 means that everything agrees, 1 that a tree differs and 2 that the arguments or the file are unusable.

using System.Globalization;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Random;

const int poolSize = 1000;
const int poolNodes = 13498;
const double relativeTolerance = 1e-9;
if (args is not [("export" or "check" or "seeded") and var mode, var path])
    return Fail("Usage: fixed-pool.cs export|check|seeded <file>");
if (mode != "export" && !File.Exists(path))
    return Fail($"'{path}' does not exist.");

// The data, space and seeds repeat the workload in performance.md.
var random = new Random(1);
var rows = new double[500, 3];
var target = new double[500];
for (var i = 0; i < target.Length; i++)
{
    rows[i, 0] = 0.5 + 7.5 * random.NextDouble();
    rows[i, 1] = 0.1 + 19.9 * random.NextDouble();
    rows[i, 2] = 20 + 380 * random.NextDouble();
    target[i] = 0.45 * Math.Exp(-0.002 * rows[i, 2]) + 0.01 * rows[i, 0];
}

string[] variables = ["pressure", "speed", "temperature"];
var data = new RegressionData(DataFrame.FromMatrix(variables, rows), new Series<double>("friction", target));
var space = new ExpressionTreeSearchSpace(25, 8, Symbols.DefaultOperations, variables);
var problem = new SymbolicRegressionProblem(data, Metrics.MSE, space, useLinearScaling: true);

if (mode == "export")
{
    var drawn = DrawPool();
    if (drawn.Sum(tree => tree.Length) != poolNodes)
        return Fail($"The creator draws {drawn.Sum(tree => tree.Length)} nodes instead of {poolNodes}. Export on the base revision.");

    File.WriteAllText(path, string.Concat(drawn.Select(tree => $"{tree.ToInfixString(InfixConstantNotation.MarkAll)}\t{Format(Score(tree))}\n")));
    return 0;
}

var lines = File.ReadAllLines(path).Select(line => line.Split('\t')).ToArray();
if (lines.Length != poolSize)
    return Fail($"Expected {poolSize} trees but found {lines.Length}.");

var pool = new ExpressionTree[poolSize];
var expected = new double[poolSize];
for (var i = 0; i < poolSize; i++)
{
    if (lines[i].Length != 2 || !InfixExpressionParser.TryParse(lines[i][0], space, out var tree) || !double.TryParse(lines[i][1], CultureInfo.InvariantCulture, out expected[i]))
        return Fail($"Line {i + 1} is not a tree of the search space and its score, separated by a tab.");
    pool[i] = tree;
}

if (pool.Sum(tree => tree.Length) != poolNodes)
    return Fail($"Expected {poolNodes} nodes but found {pool.Sum(tree => tree.Length)}.");

var invalid = pool.Count(tree => !space.Contains(tree));
var changedText = pool.Where((tree, i) => tree.ToInfixString(InfixConstantNotation.MarkAll) != lines[i][0]).Count();
var differentScores = pool.Where((tree, i) => !IsClose(Score(tree), expected[i])).Count();
var differentTrees = mode == "seeded" ? DrawPool().Where((tree, i) => tree != pool[i]).Count() : 0;

Console.WriteLine(FormattableString.Invariant($"pool={pool.Length} totalNodes={pool.Sum(tree => tree.Length)} finiteScores={expected.Count(double.IsFinite)} nanScores={expected.Count(double.IsNaN)}"));
Console.WriteLine($"invalid={invalid} changedText={changedText} differentScores={differentScores} differentTrees={(mode == "seeded" ? differentTrees : "not compared")}");
return invalid + changedText + differentScores + differentTrees == 0 ? 0 : 1;

ExpressionTree[] DrawPool()
{
    var generator = RandomNumberGenerator.Create(5);
    return [.. Enumerable.Range(0, poolSize).Select(_ => new ProbabilisticTreeCreator().CreateCandidate(generator, space))];
}

double Score(ExpressionTree tree) => problem.Evaluate(tree)[0];

static string Format(double value) => value.ToString("R", CultureInfo.InvariantCulture);

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}

// A tolerance relative to an infinite score would accept every number, so only finite scores are compared by distance.
static bool IsClose(double actual, double expected) =>
    actual.Equals(expected) || double.IsFinite(actual) && double.IsFinite(expected) && Math.Abs(actual - expected) <= relativeTolerance * Math.Abs(expected);

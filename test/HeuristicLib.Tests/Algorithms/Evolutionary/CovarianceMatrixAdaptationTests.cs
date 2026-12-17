using HEAL.HeuristicLib.Encodings.RealVectors;

namespace HEAL.HeuristicLib.Tests.Algorithms.Evolutionary;

// The weights come from pycma 4.6.0, RecombinationWeights. The rates are the formulas of Table 1 in Hansen (2016), The CMA
// Evolution Strategy: A Tutorial, arXiv:1604.00772, evaluated outside this repository.
public class CovarianceMatrixAdaptationTests
{
    private const double Tolerance = 1e-12;

    // One variable, an odd population with a weight of zero, ten variables, and the smallest population.
    public static TheoryData<int, double[], double[]> Constants => new()
    {
        {
            1,
            [0.80416285993273, 0.195837140067271, -0.550016285328543, -1.417877593820792],
            [1.4597898888525862, 0.46379186818956736, 1.4637918681895674, 0.6894039888609658, 0.2963055195692892, 0.07549290832280986]
        },
        {
            3,
            [0.585645106509765, 0.292822553254883, 0.121532340235352, 0, -0.424126941843174, -0.770663885705922, -1.063656696984256],
            [2.2548150822016044, 0.4149090010980616, 1.4149090010980616, 0.5588013228860189, 0.09640963257927214, 0.0695884692329107]
        },
        {
            10,
            [0.456272646903406, 0.270753097001785, 0.16223111715867, 0.085233547100164, 0.025509591835975, -0.080012607580872, -0.221764160999147, -0.344554941784821, -0.452864086378422, -0.549749917697385],
            [3.1672992814107035, 0.2844285879463675, 1.2844285879463675, 0.29499038303562225, 0.015283824524751714, 0.02355177665041749]
        },
        {
            2,
            [1, -1.666666666666667],
            [1, 0.375, 1.375, 0.6428571428571429, 0.16820857863751054, 0.029411764705882353]
        }
    };

    [Theory]
    [MemberData(nameof(Constants))]
    public void Constants_MatchTheReference(int dimension, double[] weights, double[] rates)
    {
        var adaptation = new CovarianceMatrixAdaptation(dimension, weights.Length);

        adaptation.Weights.ShouldBe(weights, Tolerance);
        Rates(adaptation).ShouldBe(rates, Tolerance);
    }

    // With many samples per variable, nothing of the old matrix may remain for a negative weight to remove.
    [Fact]
    public void Constants_ForALargePopulation_HaveNoNegativeWeights()
    {
        var adaptation = new CovarianceMatrixAdaptation(5, 200);

        adaptation.Weights[0].ShouldBe(0.047392356835425, Tolerance);
        adaptation.Weights[99].ShouldBe(5.1271856842e-05, Tolerance);
        adaptation.Weights.Skip(100).ShouldAllBe(weight => weight == 0);
        Rates(adaptation).ShouldBe([52.60152859296629, 0.8722075933318527, 5.737445786447076, 0.48335586474178543, 0.02167046131417552, 0.9783295386858245], Tolerance);
    }

    // Equation 48: the values of the tutorial's formula around its first steps, and for 10 and 100 variables.
    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 6)]
    [InlineData(3, 7)]
    [InlineData(10, 10)]
    [InlineData(100, 17)]
    public void DefaultPopulationSize_GrowsWithTheLogarithmOfTheDimension(int dimension, int expected)
    {
        CMAEvolutionStrategyDefaults.PopulationSize(dimension).ShouldBe(expected);
    }

    // variance, next to a variance of one: sampled when positive and at most 1e14; not sampled otherwise.
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(1e14, true)]
    [InlineData(100000000000000.02, false)]
    [InlineData(double.PositiveInfinity, false)]
    [InlineData(double.NaN, false)]
    public void Decompose_AcceptsPositiveDefiniteMatricesUpToTheConditionLimit(double variance, bool expected)
    {
        var distribution = CovarianceMatrixAdaptation.CreateInitial(new RealVector(0, 0), 1.0) with { Covariance = new(new[,] { { variance, 0 }, { 0, 1 } }) };

        (CovarianceMatrixAdaptation.Decompose(distribution) is not null).ShouldBe(expected);
    }

    [Fact]
    public void Update_StopsWhenItsRunIsCanceled()
    {
        var distribution = CovarianceMatrixAdaptation.CreateInitial(new RealVector(0, 0), new RealVector(1, 1));
        var eigensystem = CovarianceMatrixAdaptation.Decompose(distribution)!;
        var random = RandomNumberGenerator.Create(42);
        var samples = Enumerable.Range(0, 4).Select(_ => CovarianceMatrixAdaptation.Draw(eigensystem, random)).ToArray();

        Should.Throw<OperationCanceledException>(() => new CovarianceMatrixAdaptation(2, 4).Update(distribution, samples, new CancellationToken(canceled: true)));
    }

    // The update computes the lower triangle and mirrors it. Later generations also carry correlations of the old matrix.
    [Fact]
    public void Update_KeepsTheCovarianceExactlySymmetric()
    {
        const int dimension = 4;
        var adaptation = new CovarianceMatrixAdaptation(dimension, 8);
        var distribution = CovarianceMatrixAdaptation.CreateInitial(RealVector.Repeat(0, dimension), RealVector.Repeat(1, dimension));
        var random = RandomNumberGenerator.Create(42);
        for (var generation = 0; generation < 3; generation++)
        {
            var eigensystem = CovarianceMatrixAdaptation.Decompose(distribution)!;
            var samples = Enumerable.Range(0, 8).Select(_ => CovarianceMatrixAdaptation.Draw(eigensystem, random)).ToArray();
            distribution = adaptation.Update(distribution, samples, CancellationToken.None);
        }

        var covariance = distribution.Covariance;
        for (var i = 0; i < dimension; i++)
        {
            for (var j = 0; j < i; j++)
            {
                covariance[i, j].ShouldNotBe(0);
                covariance[j, i].ShouldBe(covariance[i, j]);
            }
        }
    }

    private static double[] Rates(CovarianceMatrixAdaptation adaptation)
    {
        return [adaptation.EffectiveParents, adaptation.StepSizePathRate, adaptation.StepSizeDamping, adaptation.CovariancePathRate, adaptation.RankOneRate, adaptation.RankMuRate];
    }
}

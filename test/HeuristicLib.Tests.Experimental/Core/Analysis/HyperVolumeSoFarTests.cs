namespace HEAL.HeuristicLib.Tests.Core.Analysis;

public class HyperVolumeSoFarTests
{
    [Fact]
    public void Update_RejectsNaNReferenceEvenAfterAnEarlierFailure()
    {
        var trace = new HyperVolumeSoFar<int>(new ObjectiveVector(1, double.NaN));
        var objective = MultiObjective.Minimize(2);
        Should.Throw<ArgumentException>(() => trace.Update([new EvaluatedCandidate<int>(1, new ObjectiveVector(0, 0))], objective));
        Should.Throw<ArgumentException>(() => trace.Update([new EvaluatedCandidate<int>(2, new ObjectiveVector(0.5, 0.5))], objective));
    }

    // Two, three and four objectives use the 2D sweep, the 3D sweep and WFG.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Update_MatchesARecalculationOverEveryCandidateSeen(int dimensions)
    {
        var reference = new ObjectiveVector(Enumerable.Repeat(4.0, dimensions));
        var objective = MultiObjective.Minimize(dimensions);
        for (var seed = 0; seed < 20; seed++)
        {
            var random = RandomNumberGenerator.Create(seed);
            var trace = new HyperVolumeSoFar<int>(reference);
            var seen = new List<ObjectiveVector>();
            var previous = 0.0;
            for (var update = 0; update < 6; update++)
            {
                // Integer coordinates keep every volume exact. Values 4 and 5 lie on or beyond the reference.
                var batch = new List<EvaluatedCandidate<int>>();
                for (var count = random.NextInt(4); count > 0; count--)
                {
                    var coordinates = new double[dimensions];
                    for (var axis = 0; axis < dimensions; axis++)
                    {
                        coordinates[axis] = random.NextInt(6);
                    }

                    batch.Add(new EvaluatedCandidate<int>(seen.Count, new ObjectiveVector(coordinates)));
                    seen.Add(batch[^1].ObjectiveVector);
                }

                var volume = trace.Update(batch, objective);

                volume.ShouldBe(HyperVolumeCalculator.Calculate(seen, reference, objective), $"seed {seed}, update {update}");
                volume.ShouldBeGreaterThanOrEqualTo(previous, $"seed {seed}, update {update}");
                previous = volume;
            }
        }
    }

    /// <summary>
    /// The front a hypervolume-so-far object accumulates is its own, so two of them never see each other's points.
    /// </summary>
    [Fact]
    public void SeparateObjects_AccumulateIndependentParetoFronts()
    {
        var first = new HyperVolumeSoFar<int>(new ObjectiveVector(5, 5));
        var second = new HyperVolumeSoFar<int>(new ObjectiveVector(5, 5));
        var objective = new ObjectiveDirections([ObjectiveDirection.Minimize, ObjectiveDirection.Minimize], totalOrderComparer: null);

        var earlier = first.Update([new EvaluatedCandidate<int>(1, new ObjectiveVector(1, 4))], objective);
        first.Update([new EvaluatedCandidate<int>(2, new ObjectiveVector(4, 1))], objective).ShouldBe(7);
        second.Update([new EvaluatedCandidate<int>(2, new ObjectiveVector(4, 1))], objective).ShouldBe(4);
        earlier.ShouldBe(4);
    }

    /// <summary>
    /// The first objective directions fix the front, because candidates ranked by other directions do not belong on it.
    /// </summary>
    [Fact]
    public void ACallWithOtherObjectiveDirections_Throws()
    {
        var hyperVolume = new HyperVolumeSoFar<int>(new ObjectiveVector(5, 5));
        hyperVolume.Update([new EvaluatedCandidate<int>(1, new ObjectiveVector(1, 4))], MultiObjective.Minimize(2));

        Should.Throw<InvalidOperationException>(() =>
            hyperVolume.Update([new EvaluatedCandidate<int>(2, new ObjectiveVector(4, 1))], MultiObjective.Create(false, true)));
    }
}

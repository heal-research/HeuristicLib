using System.Globalization;
using System.Text.Json.Nodes;

namespace HEAL.HeuristicLib.Tests.Server;

// The sample program that brings its own candidate type, operators and problems.
internal static class ShiftPlans
{
    public const string Program = "HEAL.HeuristicLib.Samples.ShiftPlanning.dll";

    public static JsonObject Search(int generations)
    {
        return JsonNode.Parse($$$"""
            {"version":1,"root":{"type":"GeneticAlgorithm","parameters":{
              "Creator":{"type":"Shifts.RandomPlan"},
              "Crossover":{"type":"Shifts.MixNurses"},
              "Mutator":{"type":"Shifts.ChangeShift"},
              "MaximumGenerations":{{{generations.ToString(CultureInfo.InvariantCulture)}}}
            } } }
            """)!.AsObject();
    }
}

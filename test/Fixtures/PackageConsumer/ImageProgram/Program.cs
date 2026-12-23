using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Worker;

return await new WorkerProgram()
    .Offer("sphere", new TestFunctionProblem(new SphereFunction(dimension: 3)))
    .RunAsync(args);

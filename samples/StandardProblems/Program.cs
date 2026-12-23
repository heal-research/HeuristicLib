using HEAL.HeuristicLib.Samples.StandardProblems;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Worker;

return await new WorkerProgram()
    .Offer("test-function", data => new TestFunctionProblem(data.CreateFunction()), example: new TestFunctionData(FunctionName.Rastrigin, Dimension: 10))
    .RunAsync(args);

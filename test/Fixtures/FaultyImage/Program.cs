using HEAL.HeuristicLib.Tests.FaultyImage;
using HEAL.HeuristicLib.Worker;

return await new WorkerProgram()
    .Offer("faulty", data => new FaultyProblem(data), example: new FaultData(Fault.None))
    .RunAsync(args);

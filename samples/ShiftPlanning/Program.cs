using HEAL.HeuristicLib.Samples.ShiftPlanning;
using HEAL.HeuristicLib.Worker;

var clinic = new WardData(Nurses: 8, Days: 7, new Demand(Early: 2, Late: 2, Night: 1));

return await new WorkerProgram(typeof(ChangeShift).Assembly)
    // Brings its own data.
    .Offer("clinic", new ShiftPlanningProblem(clinic))
    // Receives the data with each job.
    .Offer("ward", data => new ShiftPlanningProblem(data), example: clinic)
    .RunAsync(args);

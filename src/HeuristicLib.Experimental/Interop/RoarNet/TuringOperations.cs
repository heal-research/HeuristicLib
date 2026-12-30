namespace HEAL.HeuristicLib.Interop.RoarNet;

public record TuringOperations(ValueArray<ValueArray<TuringOperations.Move>> Transitions) : Operations, Problem, Neighbourhood
{
    public HEAL.HeuristicLib.Interop.RoarNet.Solution apply_move(HEAL.HeuristicLib.Interop.RoarNet.Move move, HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => ((Solution)solution).Apply((Move)move);
    public Neighbourhood construction_neighbourhood(Problem problem) => this;
    public HEAL.HeuristicLib.Interop.RoarNet.Solution copy_solution(HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => (Solution)solution with { };
    public Neighbourhood destruction_neighbourhood(Problem problem) => this;
    public HEAL.HeuristicLib.Interop.RoarNet.Solution empty_solution(Problem problem) => new Solution(0, 0, [], 0);
    public HEAL.HeuristicLib.Interop.RoarNet.Solution heuristic_solution(Problem problem) => new Solution(0, 0, [], 0);
    public Neighbourhood local_neighbourhood(Problem problem) => this;
    public double? lower_bound(HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => int.MinValue;
    public double? lower_bound_increment(HEAL.HeuristicLib.Interop.RoarNet.Move move, HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => 0;

    public IEnumerable<HEAL.HeuristicLib.Interop.RoarNet.Move> moves(Neighbourhood neighbourhood, HEAL.HeuristicLib.Interop.RoarNet.Solution solution)
    {
        var m = random_move((TuringOperations)neighbourhood, solution);
        if (m != null)
            yield return m;
    }

    public double? objective_value(HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => -((Solution)solution).Steps;
    public double? objective_value_increment(HEAL.HeuristicLib.Interop.RoarNet.Move move, HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => -1;

    public HEAL.HeuristicLib.Interop.RoarNet.Move? random_move(Neighbourhood neighbourhood, HEAL.HeuristicLib.Interop.RoarNet.Solution solution)
    {
        Solution tempQualifier = (Solution)solution;
        var read = tempQualifier.Head == tempQualifier.Tape.Count ? 0 : tempQualifier.Tape[tempQualifier.Head];
        return tempQualifier.State < 0 ? null : Transitions[tempQualifier.State][read];
    }

    public IEnumerable<HEAL.HeuristicLib.Interop.RoarNet.Move> random_moves_without_replacement(Neighbourhood neighbourhood, HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => moves(neighbourhood, solution);
    public HEAL.HeuristicLib.Interop.RoarNet.Solution random_solution(Problem problem) => new Solution(0, 0, [], 0);
    public HEAL.HeuristicLib.Interop.RoarNet.Solution revert_move(HEAL.HeuristicLib.Interop.RoarNet.Move move, HEAL.HeuristicLib.Interop.RoarNet.Solution solution) => throw new NotSupportedException();

    public record Move(int State, int Symbol, bool Right) : HEAL.HeuristicLib.Interop.RoarNet.Move;

    public record Solution(int State, int Head, ValueArray<int> Tape, int Steps) : HEAL.HeuristicLib.Interop.RoarNet.Solution
    {
        public Solution Apply(Move move)
        {
            var tape = Tape.AsImmutableArray();
            var updatedTape = Head == Tape.Count ? tape.Add(move.Symbol) : tape.SetItem(Head, move.Symbol);
            return new Solution(move.State, Head + (move.Right ? 1 : -1), updatedTape, Steps + 1);
        }
    }
}

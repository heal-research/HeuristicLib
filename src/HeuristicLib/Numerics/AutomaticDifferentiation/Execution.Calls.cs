using System.Numerics.Tensors;

namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

internal sealed partial class Execution
{
    private readonly CallMemory[] callMemories;

    private void Call(in Instruction instruction, BatchRange batch)
    {
        var call = program.Calls[instruction.PayloadIndex];
        var memory = callMemories[instruction.PayloadIndex];
        for (var i = 0; i < call.Inputs.Count; i++)
            memory.Values[i] = GetInput(call.Inputs[i], memory.Inputs[i], batch);

        var start = instruction.VectorPrimalSlot * batchCapacity;
        memory.Values[call.Inputs.Count] = new RowValues(vectorPrimals, start, batch.Count, call.Shape);
        call.Compute(memory.Values.AsSpan(0, call.Inputs.Count + 1));
    }

    /// <summary>Returns an input as the method needs it, with one element of its type for each place in each row.</summary>
    private RowValues GetInput(ExternalInput input, Array? copy, BatchRange batch)
    {
        ref readonly var instruction = ref program.Instructions[input.Instruction];
        if (copy is null)
        {
            return instruction.Operation == Operation.Variable
                ? RowValues.FromColumn(inputColumns[instruction.PayloadIndex], batch.Offset, batch.Count, input.Shape)
                : new RowValues(vectorPrimals, instruction.VectorPrimalSlot * batchCapacity, batch.Count, input.Shape);
        }

        var values = GetPrimalValues(input.Instruction, batch);
        var result = new RowValues(copy, start: 0, batch.Count, input.Shape);
        for (var i = 0; i < result.ElementCount; i++)
        {
            switch (copy)
            {
                case int[] integers:
                    integers[i] = (int)values[i];
                    break;
                case bool[] flags:
                    flags[i] = IsTrue(values[i]);
                    break;
                case double[] numbers:
                    numbers[i] = values[i];
                    break;
            }
        }

        return result;
    }

    // The forward sweep of the same batch has left the inputs and the result in the memory of the call.
    private void AccumulateCallAdjoints(in Instruction instruction, BatchRange batch)
    {
        var call = program.Calls[instruction.PayloadIndex];
        var memory = callMemories[instruction.PayloadIndex];
        var position = call.Inputs.Count + 1;
        memory.Values[position++] = new RowValues(batchAdjoints, instruction.AdjointSlot * batch.Count, batch.Count, call.Shape);
        for (var i = 0; i < call.Inputs.Count; i++)
        {
            if (memory.Destinations[i] is double[] destination)
                memory.Values[position++] = new RowValues(destination, start: 0, batch.Count, call.Inputs[i].Shape);
        }

        call.Backward(memory.Values);
        for (var i = 0; i < call.Inputs.Count; i++)
        {
            if (memory.Destinations[i] is double[] derivatives && TryGetAdjoints(call.Inputs[i].Instruction, batch.Count, out var adjoints))
                TensorPrimitives.Add(adjoints, derivatives.AsSpan(0, adjoints.Length), adjoints);
        }
    }

    private CallMemory CreateCallMemory(ExternalCall call)
    {
        Array?[] inputs = [.. call.Inputs.Select(input => CreateInputCopy(input))];
        double[]?[] destinations = [.. call.Inputs.Select(input => input.DType == DType.Float64 ? new double[GetLength(input)] : null)];
        return new CallMemory(new RowValues[call.Inputs.Count + 2 + destinations.OfType<double[]>().Count()], inputs, destinations);
    }

    /// <summary>Returns an array for an input that is not yet stored with its type and all its elements.</summary>
    private Array? CreateInputCopy(ExternalInput input)
    {
        return input.DType switch
        {
            DType.Int32 => new int[GetLength(input)],
            DType.Boolean => new bool[GetLength(input)],
            _ => program.Instructions[input.Instruction].DependsOnInput ? null : new double[GetLength(input)]
        };
    }

    private int GetLength(ExternalInput input) => checked(batchCapacity * input.Shape.ElementCount);

    private sealed class CallMemory(RowValues[] values, Array?[] inputs, double[]?[] destinations)
    {
        /// <summary>What the method receives: inputs, result, adjoints of the result and destinations.</summary>
        internal RowValues[] Values { get; } = values;

        /// <summary>The arrays for converted inputs, or <see langword="null"/> for an input that is used where it is.</summary>
        internal Array?[] Inputs { get; } = inputs;

        /// <summary>The arrays for the derivatives, or <see langword="null"/> for an input without one.</summary>
        internal double[]?[] Destinations { get; } = destinations;
    }
}

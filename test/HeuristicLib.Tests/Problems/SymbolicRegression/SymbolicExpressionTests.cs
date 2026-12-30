using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class SymbolicExpressionTests
{
    private static readonly FunctionSymbol SumThree = Symbols.Define("sum3", (a, b, c) => a + b + c);

    [Fact]
    public void OperationNodes_RejectSymbolsWithDifferentArities()
    {
        var child = Variable("x0").Build().Root;

        Should.Throw<ArgumentException>(() => Symbols.Addition.CreateNode(child));
        Should.Throw<ArgumentException>(() => Symbols.SquareRoot.CreateNode(child, child));
        Should.Throw<ArgumentException>(() => SumThree.CreateNode(child, child));
    }

    [Fact]
    public void Node_RequiresPayloadsForPayloadBearingSymbols()
    {
        Should.Throw<ArgumentException>(() => new VariableSymbol(["x0"]).CreateNode("x1"));
    }

    [Fact]
    public void CustomTerminal_StoresAValueAndComputesFromIt()
    {
        var symbol = new OffsetSymbol();

        var node = symbol.CreateNode(new SequenceRandomNumberGenerator());

        node.Symbol.ShouldBeSameAs(symbol);
        node.Arity.ShouldBe(0);
        node.ShouldBeAssignableTo<ExpressionNode<int>>().Value.ShouldBe(1);
        ExpressionTree.FromNode(node).EvaluateSingleRow().ShouldBe(1.0);
    }

    [Fact]
    public void SymbolCreateNode_AcceptsImmutableChildren()
    {
        var left = Variable("x0").Build().Root;
        var right = Variable("x1").Build().Root;
        var children = ImmutableArray.Create(left, right);

        var node = Symbols.Addition.CreateNode(new SequenceRandomNumberGenerator(), children);

        var binary = node;
        binary.GetChild(0).ShouldBeSameAs(left);
        binary.GetChild(1).ShouldBeSameAs(right);
    }

    [Fact]
    public void SymbolCreateNode_StoresAValueOnlyWhereOccurrencesDiffer()
    {
        var random = new SequenceRandomNumberGenerator(0.0);
        var child = Variable("x0").Build().Root;

        Symbols.Variable(["x0"]).CreateNode(random).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x0");
        Symbols.Parameter(1.0).CreateNode(random).ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(1.0);
        Symbols.Parameter(1).CreateNode(random).ShouldBeAssignableTo<ExpressionNode<int>>().Value.ShouldBe(1);
        Symbols.Constant(1.0).CreateNode(random).ShouldNotBeAssignableTo<ExpressionNode<double>>();
        Symbols.Negation.CreateNode(random, child).GetChild(0).ShouldBeSameAs(child);
    }

    [Fact]
    public void NaryNode_AcceptsImmutableChildrenWithoutChangingTheirOrder()
    {
        var children = ImmutableArray.Create(
            Variable("x0").Build().Root,
            Variable("x1").Build().Root,
            Constant(1.0).Build().Root);

        var node = SumThree.CreateNode(children);

        Enumerable.Range(0, node.Arity).Select(node.GetChild).ShouldBe(children);
    }

    [Fact]
    public void Create_CalculatesLengthAndDepth()
    {
        var expression = CreateLinearExpression();

        expression.Length.ShouldBe(5);
        expression.Depth.ShouldBe(3);
    }

    [Fact]
    public void Navigation_UsesNodeArityAndSubtreeMetadata()
    {
        var expression = (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

        expression.Length.ShouldBe(5);
        expression.Depth.ShouldBe(3);
        var root = expression.Root;
        root.Symbol.ShouldBe(Symbols.Addition);
        root.GetChild(1).Symbol.ShouldBe(Symbols.Multiplication);
        expression.TraversePreOrder().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition, new VariableSymbol(["x0"]), Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
    }

    [Fact]
    public void PointIndexes_FollowNaturalRootFirstTreeOrder()
    {
        var expression = (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

        Enumerable.Range(0, expression.Length)
            .Select(index => expression.GetPoint(index).Node.Symbol)
            .ShouldBe([
                Symbols.Addition,
                new VariableSymbol(["x0"]),
                Symbols.Multiplication,
                Symbols.Constant(2.0),
                new VariableSymbol(["x1"])
            ]);
    }

    [Fact]
    public void RootAndChildren_ExposeTheLogicalTree()
    {
        var root = CreateLinearExpression().Root;
        var multiplication = root.GetChild(1);

        root.Length.ShouldBe(5);
        root.Arity.ShouldBe(2);
        var left = root.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value;
        multiplication.Symbol.ShouldBe(Symbols.Multiplication);
        var literal = multiplication.GetChild(0).Symbol;
        var right = multiplication.GetChild(1).ShouldBeAssignableTo<ExpressionNode<string>>().Value;
        left.ShouldBe("x0");
        literal.ShouldBe(Symbols.Constant(2.0));
        right.ShouldBe("x1");
    }

    [Fact]
    public void Root_ReturnsTheWholeExpressionAsASubtree()
    {
        var root = CreateLinearExpression().Root;

        root.Length.ShouldBe(5);
        root.Symbol.ShouldBe(Symbols.Addition);
        root.Arity.ShouldBe(2);
    }

    [Fact]
    public void ExpressionPoint_IdentifiesAnOccurrenceByItsTreeAndParentPath()
    {
        var shared = Variable("x0").Build().Root;
        var expression = ExpressionTree.FromNode(Symbols.Addition.CreateNode(shared, shared));
        var left = expression.RootPoint.Child(0);
        var right = expression.RootPoint.Child(1);

        ReferenceEquals(left.Node, right.Node).ShouldBeTrue();
        left.Tree.ShouldBeSameAs(expression);
        left.Parent.ShouldNotBeNull();
        left.Parent.IsRoot.ShouldBeTrue();
        left.Parent.Tree.ShouldBeSameAs(expression);
        left.Parent.Node.ShouldBeSameAs(expression.Root);
        left.ChildIndex.ShouldBe(0);
        right.ChildIndex.ShouldBe(1);
        left.Depth.ShouldBe(1);
    }

    [Fact]
    public void ExpressionPoint_RebindsItsPathAndRejectsUseWithAnotherTree()
    {
        var expression = CreateLinearExpression();
        var point = expression.RootPoint.Child(1).Child(1);
        var edited = expression.WithConstant(expression.RootPoint.Child(1).Child(0), Symbols.Constant(3.0));
        var rebound = point.Rebind(edited);

        rebound.Tree.ShouldBeSameAs(edited);
        rebound.Node.ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x1");
        Should.Throw<ArgumentException>(() => edited.Replace(point, point));
    }

    [Fact]
    public void Child_NavigatesUnarySubtrees()
    {
        var root = Sqrt(Variable("x0")).Build().Root;

        root.Symbol.ShouldBe(Symbols.SquareRoot);
        root.Arity.ShouldBe(1);
        root.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x0");
    }

    [Fact]
    public void BinaryNode_ExposesLeftAndRightWhilePointsValidateChildIndexes()
    {
        var expression = (Variable("left") - Variable("right")).Build();
        var root = expression.Root;

        root.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("left");
        root.GetChild(1).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("right");
        root.GetChild(0).ShouldBeSameAs(root.GetChild(0));
        root.GetChild(1).ShouldBeSameAs(root.GetChild(1));
        Should.Throw<ArgumentOutOfRangeException>(() => root.GetChild(2));
        Should.Throw<ArgumentOutOfRangeException>(() => Variable("x0").Build().Root.GetChild(0));
        Should.Throw<ArgumentOutOfRangeException>(() => expression.RootPoint.Child(2));
        Should.Throw<ArgumentOutOfRangeException>(() => expression.RootPoint.Child(0).Child(0));
    }

    [Fact]
    public void Traversals_UseTheExpectedOrdersAndSubtreeLengths()
    {
        var expression = CreateLinearExpression();

        expression.TraversePostOrder().Select(node => node.Symbol).ShouldBe([
            new VariableSymbol(["x0"]), Symbols.Constant(2.0), new VariableSymbol(["x1"]), Symbols.Multiplication, Symbols.Addition
        ]);
        expression.TraversePostOrder().Select(node => node.Length).ShouldBe([1, 1, 1, 3, 5]);
        expression.TraversePreOrder().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition, new VariableSymbol(["x0"]), Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
        expression.TraverseBreadthFirst().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition, new VariableSymbol(["x0"]), Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
        expression.Root.GetChild(1).TraversePreOrder().Select(node => node.Symbol).ShouldBe([
            Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
    }

    [Fact]
    public void PointTraversal_ProvidesPointsForImmutableEdits()
    {
        var expression = CreateLinearExpression();
        var point = expression.RootPoint.TraversePostOrder().Last();

        var binary = point.Node;
        point.ReplaceWith(ExpressionTree.FromNode(Symbols.Subtraction.CreateNode(binary.GetChild(0), binary.GetChild(1))))
            .ToInfixString().ShouldBe("(x0 - (2 * x1))");
    }

    [Fact]
    public void TraversePreOrder_VisitsTheRootBeforeItsChildren()
    {
        CreateLinearExpression().TraversePreOrder().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition, new VariableSymbol(["x0"]), Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
    }

    [Fact]
    public void TraverseBreadthFirst_VisitsTheTreeLevelByLevel()
    {
        CreateLinearExpression().TraverseBreadthFirst().Select(node => node.Symbol).ShouldBe([
            Symbols.Addition, new VariableSymbol(["x0"]), Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])
        ]);
    }

    [Fact]
    public void SubtreeTraversal_StaysWithinTheSelectedBranch()
    {
        var branch = CreateLinearExpression().Root.GetChild(1);

        branch.TraversePostOrder().Select(node => node.Symbol).ShouldBe([Symbols.Constant(2.0), new VariableSymbol(["x1"]), Symbols.Multiplication]);
        branch.TraversePreOrder().Select(node => node.Symbol).ShouldBe([Symbols.Multiplication, Symbols.Constant(2.0), new VariableSymbol(["x1"])]);
    }

    [Fact]
    public void Equality_IncludesSymbolConfiguration()
    {
        var narrow = Symbols.Parameter(new UniformDoubleDistribution(-1, 1), perturbation: new ResampleInitialNumericPerturbation());
        var broad = Symbols.Parameter(new UniformDoubleDistribution(-10, 10), perturbation: new ResampleInitialNumericPerturbation());

        Parameter(narrow, 0.5).Build().ShouldNotBe(Parameter(broad, 0.5).Build());
        Parameter(narrow, 0.5).Build().ShouldBe(Parameter(Symbols.Parameter(new UniformDoubleDistribution(-1, 1), perturbation: new ResampleInitialNumericPerturbation()), 0.5).Build());
        Constant(1.0).Build().ShouldNotBe(Parameter(1.0).Build());
    }

    [Fact]
    public void VariableSymbol_ReweightingKeepsTheVariablesAndResamples()
    {
        var original = new VariableSymbol(["x0", "x1"], [1.0, 0.0]);

        var reweighted = original with { SelectionWeights = [0.0, 1.0] };

        ((ExpressionNode<string>)original.CreateNode(new SequenceRandomNumberGenerator())).Value.ShouldBe("x0");
        ((ExpressionNode<string>)reweighted.CreateNode(new SequenceRandomNumberGenerator())).Value.ShouldBe("x1");
        reweighted.Variables.ShouldBe(["x0", "x1"]);
        reweighted.SelectionWeights.ShouldBe([0.0, 1.0]);
        reweighted.ShouldBe(new VariableSymbol(["x0", "x1"], [0.0, 1.0]));

        // Reweighting produces a different symbol by value, so it is a configuration-time facility only.
        reweighted.ShouldNotBe(original);
    }

    [Fact]
    public void VariableSymbol_ReweightingKeepsTheVariableCountFixed()
    {
        var symbol = new VariableSymbol(["x0", "x1"]);

        Should.Throw<ArgumentException>(() => { _ = symbol with { SelectionWeights = [1.0] }; });
        (symbol with { SelectionWeights = [] }).SelectionWeights.ShouldBeEmpty();
    }

    [Fact]
    public void Equality_IsStructuralAndProducesConsistentHashCodes()
    {
        var first = CreateLinearExpression();
        var second = CreateLinearExpression();
        var reordered = (Variable("x0") + Variable("x1") * Constant(2.0)).Build();

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
        first.ShouldNotBe(reordered);
    }

    [Fact]
    public void OperationNode_EqualityDistinguishesTheOperationSymbol()
    {
        var operand = Variable("x0").Build().Root;

        Symbols.Logarithm.CreateNode(operand)
            .ShouldNotBe(Symbols.SquareRoot.CreateNode(operand));
        Symbols.Addition.CreateNode(operand, operand)
            .ShouldNotBe(Symbols.Subtraction.CreateNode(operand, operand));
    }

    [Fact]
    public void TerminalNode_EqualityUsesItsPayload()
    {
        var variableSymbol = new VariableSymbol(["x0", "x1"]);
        variableSymbol.CreateNode("x0")
            .ShouldNotBe(variableSymbol.CreateNode("x1"));

        var constantSymbol = Symbols.Parameter();
        constantSymbol.CreateNode(1.0)
            .ShouldNotBe(constantSymbol.CreateNode(2.0));
    }

    [Fact]
    public void Node_EqualityIgnoresCachedSubtreeMetadata()
    {
        var first = (Variable("x0") + Variable("x1")).Build().Root;
        var second = (Variable("x0") + Variable("x1")).Build().Root;

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
        first.Length.ShouldBe(second.Length);
        first.Depth.ShouldBe(second.Depth);
        ReferenceEquals(first, second).ShouldBeFalse();
    }

    [Fact]
    public void NaryNode_EqualityUsesOrderedChildValues()
    {
        var symbol = SumThree;
        var first = symbol.CreateNode(Variable("x0").Build().Root, Variable("x1").Build().Root, Constant(1.0).Build().Root);
        var second = symbol.CreateNode(Variable("x0").Build().Root, Variable("x1").Build().Root, Constant(1.0).Build().Root);
        var reordered = symbol.CreateNode(Variable("x1").Build().Root, Variable("x0").Build().Root, Constant(1.0).Build().Root);

        first.ShouldBe(second);
        first.GetHashCode().ShouldBe(second.GetHashCode());
        first.ShouldNotBe(reordered);
    }

    [Fact]
    public void PointReplacement_ReplacesSameAritySymbolWithoutMutatingTheOriginal()
    {
        var expression = (Variable("x0") + Variable("x1")).Build();
        var root = expression.Root;

        var edited = expression.RootPoint.ReplaceWith(ExpressionTree.FromNode(Symbols.Subtraction.CreateNode(root.GetChild(0), root.GetChild(1))));

        expression.ToInfixString().ShouldBe("(x0 + x1)");
        edited.ToInfixString().ShouldBe("(x0 - x1)");
        edited.EvaluateSingleRow(("x0", 5.0), ("x1", 2.0)).ShouldBe(3.0);
    }

    [Fact]
    public void PointReplacement_CopiesOnlyTheEditedAncestorPath()
    {
        var expression = CreateLinearExpression();
        var point = expression.RootPoint.Child(1).Child(1);

        var edited = expression.WithVariable(point, new VariableSymbol(["x2"]), "x2");
        var originalRoot = expression.Root;
        var editedRoot = edited.Root;
        var originalMultiplication = originalRoot.GetChild(1);
        var editedMultiplication = editedRoot.GetChild(1);

        ReferenceEquals(expression.Root, edited.Root).ShouldBeFalse();
        ReferenceEquals(originalRoot.GetChild(0), editedRoot.GetChild(0)).ShouldBeTrue();
        ReferenceEquals(originalMultiplication, editedMultiplication).ShouldBeFalse();
        ReferenceEquals(originalMultiplication.GetChild(0), editedMultiplication.GetChild(0)).ShouldBeTrue();
        ReferenceEquals(originalMultiplication.GetChild(1), editedMultiplication.GetChild(1)).ShouldBeFalse();
    }

    [Fact]
    public void PointReplacement_RebuildsUnaryAndBinaryAncestorsWithoutCopyingUnaffectedNodes()
    {
        var expression = Sqrt(Variable("x0") + Variable("x1")).Build();
        var originalUnary = expression.Root;
        var originalBinary = originalUnary.GetChild(0);

        var edited = expression.WithVariable(expression.RootPoint.Child(0).Child(0), new VariableSymbol(["x2"]), "x2");
        var editedUnary = edited.Root;
        var editedBinary = editedUnary.GetChild(0);

        editedUnary.ShouldNotBeSameAs(originalUnary);
        editedBinary.ShouldNotBeSameAs(originalBinary);
        editedBinary.GetChild(1).ShouldBeSameAs(originalBinary.GetChild(1));
        editedBinary.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x2");
    }

    [Fact]
    public void PointReplacement_ReturnsTheOriginalTreeForAnEqualExpression()
    {
        var expression = CreateLinearExpression();

        var edited = expression.RootPoint.ReplaceWith(CreateLinearExpression());

        ReferenceEquals(expression, edited).ShouldBeTrue();
    }

    [Fact]
    public void ReplaceMany_ReplacesSeveralOccurrencesAndSharesUnaffectedBranches()
    {
        var expression = (Variable("x0") + Constant(2.0) * Variable("x1")).Build();
        var constantPoint = expression.RootPoint.Child(1).Child(0);
        var variablePoint = expression.RootPoint.Child(1).Child(1);

        var edited = expression.ReplaceMany([
            (constantPoint, Constant(3.0).Build()),
            (variablePoint, Variable("x2").Build())
        ]);
        var originalRoot = expression.Root;
        var editedRoot = edited.Root;

        edited.ToInfixString().ShouldBe("(x0 + (3 * x2))");
        editedRoot.GetChild(0).ShouldBeSameAs(originalRoot.GetChild(0));
        editedRoot.GetChild(1).ShouldNotBeSameAs(originalRoot.GetChild(1));
        expression.ToInfixString().ShouldBe("(x0 + (2 * x1))");
    }

    [Fact]
    public void ReplaceMany_RebuildsAnNaryNodeOnceAndSharesUnaffectedChildren()
    {
        var expression = SumThree.Call(Variable("x0"), Variable("x1"), Variable("x2")).Build();
        var original = expression.Root;

        var edited = expression.ReplaceMany([
            (expression.RootPoint.Child(0), Variable("x3").Build()),
            (expression.RootPoint.Child(2), Variable("x4").Build())
        ]);
        var replacement = edited.Root;

        replacement.ShouldNotBeSameAs(original);
        replacement.GetChild(1).ShouldBeSameAs(original.GetChild(1));
        replacement.GetChild(0).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x3");
        replacement.GetChild(2).ShouldBeAssignableTo<ExpressionNode<string>>().Value.ShouldBe("x4");
    }

    [Fact]
    public void ReplaceMany_ReturnsTheOriginalTreeWhenEveryReplacementIsEqual()
    {
        var expression = CreateLinearExpression();

        var edited = expression.ReplaceMany([
            (expression.RootPoint.Child(0), expression.RootPoint.Child(0).ToExpression()),
            (expression.RootPoint.Child(1), expression.RootPoint.Child(1).ToExpression())
        ]);

        edited.ShouldBeSameAs(expression);
    }

    [Fact]
    public void ReplaceMany_RejectsForeignDuplicateAndOverlappingPoints()
    {
        var expression = CreateLinearExpression();
        var other = CreateLinearExpression();
        var point = expression.RootPoint.Child(1);
        var replacement = (Constant(3.0) * Variable("x2")).Build();

        Should.Throw<ArgumentException>(() => expression.ReplaceMany([(other.RootPoint, replacement)]));
        Should.Throw<ArgumentException>(() => expression.ReplaceMany([(point, replacement), (point, replacement)]));
        Should.Throw<ArgumentException>(() => expression.ReplaceMany([
            (point, replacement),
            (point.Child(0), Constant(3.0).Build())
        ]));
        Should.Throw<ArgumentException>(() => expression.ReplaceMany([
            (point.Child(0), Constant(3.0).Build()),
            (point, replacement)
        ]));
    }

    [Fact]
    public void WithVariableAndWithConstant_ReplaceOnlyTheSelectedNode()
    {
        var variables = new VariableSymbol(["x0", "x1"]);
        var expression = (Variable("x0", variables) + Variable("x0", variables)).Build();
        var secondVariable = expression.RootPoint.Child(1);
        var editedVariable = expression.WithVariable(secondVariable, variables, "x1");
        var literalExpression = (Constant(1.0) + Constant(1.0)).Build();
        var secondLiteral = literalExpression.RootPoint.Child(1);
        var editedLiteral = literalExpression.WithConstant(secondLiteral, Symbols.Constant(4.0));

        expression.ToInfixString().ShouldBe("(x0 + x0)");
        editedVariable.ToInfixString().ShouldBe("(x0 + x1)");
        literalExpression.ToInfixString().ShouldBe("(1 + 1)");
        editedLiteral.ToInfixString().ShouldBe("(1 + 4)");
    }

    [Fact]
    public void Replace_WithTree_ReplacesOnlyTheSelectedBranch()
    {
        var expression = CreateLinearExpression();
        var edited = expression.Replace(expression.RootPoint.Child(1), Variable("x2").Build());

        expression.ToInfixString().ShouldBe("(x0 + (2 * x1))");
        edited.ToInfixString().ShouldBe("(x0 + x2)");
        edited.EvaluateSingleRow(("x0", 3.0), ("x2", 4.0)).ShouldBe(7.0);
    }

    [Fact]
    public void Replace_WithTree_SharesTheUnaffectedBranchAndTheReplacementTree()
    {
        var expression = CreateLinearExpression();
        var replacement = (Variable("x2") - Constant(1.0)).Build();

        var edited = expression.Replace(expression.RootPoint.Child(1), replacement);
        var originalRoot = expression.Root;
        var editedRoot = edited.Root;

        ReferenceEquals(originalRoot.GetChild(0), editedRoot.GetChild(0)).ShouldBeTrue();
        ReferenceEquals(replacement.Root, editedRoot.GetChild(1)).ShouldBeTrue();
    }

    [Fact]
    public void Create_SupportsSymbolsWithMoreThanTwoChildren()
    {
        var expression = SumThree.Call(Variable("x0"), Variable("x1"), Variable("x2")).Build();

        expression.Length.ShouldBe(4);
        expression.Depth.ShouldBe(2);
        expression.TraversePreOrder()
            .OfType<ExpressionNode<string>>()
            .Select(child => child.Value)
            .ShouldBe(["x0", "x1", "x2"]);
        expression.EvaluateSingleRow(("x0", 1.0), ("x1", 2.0), ("x2", 3.0)).ShouldBe(6.0);
    }

    [Fact]
    public void Evaluate_UsesVariableNamesAndAppliesOperations()
    {
        CreateLinearExpression().EvaluateSingleRow(("x1", 5.0), ("x0", 3.0)).ShouldBe(13.0);
        Sqrt(Log(Variable("x0") / Constant(Math.E))).Build().EvaluateSingleRow(("x0", Math.E * Math.E)).ShouldBe(1.0, tolerance: 1e-12);
    }

    [Fact]
    public void Evaluate_RejectsMissingAndDuplicateVariableBindings()
    {
        var expression = Variable("x0").Build();

        Should.Throw<ArgumentException>(() => expression.Evaluate(new DataFrame([]))).Message.ShouldContain("'x0'");
        Should.Throw<ArgumentException>(() =>
            expression.Evaluate(new DataFrame([Series<double>.FromOwnedArray("x1", [1.0])]))).Message.ShouldContain("'x0'");
        Should.Throw<ArgumentException>(() => expression.EvaluateSingleRow(("x1", 1.0))).Message.ShouldContain("'x0'");
        Should.Throw<ArgumentException>(() => expression.EvaluateSingleRow(("x0", 1.0), ("x0", 2.0)));
    }

    [Fact]
    public void Evaluate_UsesColumnOrderAndCallerProvidedBuffers()
    {
        var data = DataFrame.FromMatrix(["x0", "x1"], new[,] { { 1.0, 3.0 }, { 2.0, 4.0 }, { 3.0, 5.0 } });
        var destination = new[] { double.NaN, double.NaN, double.NaN, 42.0 };
        var compiled = CreateLinearExpression().Compile();
        var workspace = new double[ExpressionInterpreter.GetWorkspaceLength(compiled, data)];

        CreateLinearExpression().Evaluate(data, destination, workspace);

        destination.ShouldBe([7.0, 10.0, 13.0, 42.0]);
    }

    [Fact]
    public void Evaluate_UsesTheDataFrameColumnOrder()
    {
        var data = DataFrame.FromMatrix(["x0", "x1"], new[,] { { 1.0, 3.0 }, { 2.0, 4.0 }, { 3.0, 5.0 } });

        CreateLinearExpression().Evaluate(data).ShouldBe([7.0, 10.0, 13.0]);
    }

    [Fact]
    public void Evaluate_RejectsAnArrayColumnOnlyIfTheExpressionReadsIt()
    {
        var data = new DataFrame([Series.FromRows("spectrum", [[1.0], [2.0]]), new Series<double>("x0", [3.0, 4.0])]);
        var sum = (Variable("spectrum") + Variable("x0")).Build();

        Should.Throw<ArgumentException>(() => sum.Evaluate(data)).Message.ShouldContain("'spectrum'");
        Variable("x0").Build().Evaluate(data).ShouldBe([3.0, 4.0]);
    }

    // The first column fits, so only the check of all columns finds the others.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Evaluate_NamesEveryUnsuitableColumnAndLeavesTheDestinationUnchanged(bool suppliesWorkspace)
    {
        var data = new DataFrame(
        [
            new Series<double>("x0", [3.0, 4.0]),
            new Series<int>("count", [1, 2]),
            Series.FromRows("spectrum", [[1.0], [2.0]])
        ]);
        var compiled = (Variable("x0") + Variable("missing") * Variable("count") + Variable("spectrum")).Build().Compile();
        double[] destination = [7.0, 8.0];

        var error = Should.Throw<ArgumentException>(() =>
        {
            if (suppliesWorkspace)
                compiled.Evaluate(data, destination, new double[100]);
            else
                compiled.Evaluate(data, destination);
        });

        error.ParamName.ShouldBe("data");
        compiled.RequiredInputs.FindMismatches(data).Count.ShouldBe(3);
        compiled.RequiredInputs.FindMismatches(data).ShouldAllBe(mismatch => error.Message.Contains(mismatch));
        destination.ShouldBe([7.0, 8.0]);
    }

    [Fact]
    public void AMissingColumn_IsReportedForTheParameterThatLacksIt()
    {
        var expression = Variable("x0").Build();
        var data = new DataFrame(rowCount: 1);
        var values = new Dictionary<string, double> { ["x1"] = 1.0 };

        ParameterName(() => expression.Evaluate(data)).ShouldBe("data");
        ParameterName(() => expression.EvaluateSingleRow(("x1", 1.0))).ShouldBe("variableValues");
        ParameterName(() => expression.EvaluateSingleRow(values)).ShouldBe("variableValues");
        ParameterName(() => expression.ToRegressor().Predict(data)).ShouldBe("inputs");
        ParameterName(() => expression.ToRegressor().Predict(data, new double[1])).ShouldBe("inputs");

        static string? ParameterName(Action evaluate) => Should.Throw<ArgumentException>(evaluate).ParamName;
    }

    [Fact]
    public void RequiredInputs_ListsEachColumnOnceInTheOrderOfFirstUse()
    {
        var compiled = (Variable("b") * Variable("a") + Variable("b") / Variable("c")).Build().Compile();

        compiled.RequiredInputs.ShouldBe(new DataSchema([new("b"), new("a"), new("c")]));
    }

    [Fact]
    public void RequiredInputs_OfAFormulaWithoutInputs_AreEmpty()
    {
        var compiled = Constant(2.5).Build().Compile();

        compiled.RequiredInputs.ShouldBe(new DataSchema([]));
        compiled.RequiredInputs.Matches(new DataFrame(rowCount: 3)).ShouldBeTrue();
    }

    [Fact]
    public void Evaluate_RepeatsAConstantForEveryRowOfDataWithoutColumns()
    {
        Constant(2.5).Build().Evaluate(new DataFrame(rowCount: 3)).ShouldBe([2.5, 2.5, 2.5]);
    }

    [Fact]
    public void Evaluate_WritesOnlyTheExpressionRowsIntoTheDestination()
    {
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var destination = new[] { double.NaN, double.NaN, 42.0 };

        Variable("x0").Build().Evaluate(data, destination);

        destination.ShouldBe([1.0, 2.0, 42.0]);
    }

    [Fact]
    public void Evaluate_UsesCallerProvidedWorkspace()
    {
        var expression = (Variable("x0") + Constant(2.0)).Build();
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var destination = new[] { double.NaN, double.NaN };
        var workspace = new double[ExpressionInterpreter.GetWorkspaceLength(expression.Compile(), data)];

        expression.Evaluate(data, destination, workspace);

        destination.ShouldBe([3.0, 4.0]);
    }

    [Fact]
    public void Evaluate_TerminalsRequireNoWorkspaceAndRejectInvalidBuffers()
    {
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var terminal = Variable("x0").Build();
        var expression = Variable("x0") + Constant(2.0);
        var compiled = expression.Build().Compile();

        ExpressionInterpreter.GetWorkspaceLength(terminal.Compile(), data).ShouldBe(0);
        terminal.Evaluate(data, new double[2], []);
        Should.Throw<ArgumentException>(() => terminal.Evaluate(data, new double[1]));
        Should.Throw<ArgumentException>(() => expression.Build().Evaluate(data, new double[2], new double[ExpressionInterpreter.GetWorkspaceLength(compiled, data) - 1]));
    }

    [Fact]
    public void Evaluate_TerminalExpressionsDoNotRequireWorkspace()
    {
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var destination = new double[2];

        Variable("x0").Build().Evaluate(data, destination, []);

        destination.ShouldBe([1.0, 2.0]);
    }

    // With both buffers too short the destination is reported first, and a rented workspace is never too short.
    [Fact]
    public void Evaluate_ChecksTheDestinationBeforeTheWorkspace()
    {
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0])]);
        var compiled = (Variable("x0") + Constant(2.0)).Build().Compile();

        Should.Throw<ArgumentException>(() => compiled.Evaluate(data, new double[1])).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentException>(() => compiled.Evaluate(data, new double[1], [])).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentException>(() => compiled.Evaluate(data, new double[2], [])).ParamName.ShouldBe("workspace");
    }

    [Fact]
    public void Evaluate_RejectsDestinationAndWorkspaceBuffersThatAreTooSmall()
    {
        var data = new DataFrame([
            Series<double>.FromOwnedArray(
                "x0",
                Enumerable.Range(0, 4097).Select(value => (double)value).ToArray())
        ]);
        var expression = (Variable("x0") + Constant(2.0)).Build();
        var workspaceLength = ExpressionInterpreter.GetWorkspaceLength(expression.Compile(), data);

        Should.Throw<ArgumentException>(() => expression.Evaluate(data, new double[4096]));
        Should.Throw<ArgumentException>(() => expression.Evaluate(data, new double[4097], new double[workspaceLength - 1]));
    }

    [Fact]
    public void Evaluate_AppliesScalarVectorOperationsInBothOperandOrders()
    {
        var data = new DataFrame([Series<double>.FromOwnedArray("x0", [1.0, 2.0, 3.0])]);

        (Constant(10.0) - Variable("x0")).Build().Evaluate(data).ShouldBe([9.0, 8.0, 7.0]);
        (Constant(12.0) / Variable("x0")).Build().Evaluate(data).ShouldBe([12.0, 6.0, 4.0]);
        (Variable("x0") - Constant(1.0)).Build().Evaluate(data).ShouldBe([0.0, 1.0, 2.0]);
    }

    [Fact]
    public void Evaluate_ProcessesBatchesBeyondTheDefaultBatchSize()
    {
        CreateLinearExpression().Evaluate(CreateLinearData(8193)).ShouldBe(Enumerable.Range(0, 8193).Select(row => 2.0 * row).ToArray());
    }

    [Fact]
    public void Evaluate_ProcessesTheFinalPartialBatchWithoutOverwritingTheBufferTail()
    {
        var data = CreateLinearData(4097);
        var destination = Enumerable.Repeat(-1.0, 4098).ToArray();
        var compiled = CreateLinearExpression().Compile();
        var workspace = new double[ExpressionInterpreter.GetWorkspaceLength(compiled, data)];

        CreateLinearExpression().Evaluate(data, destination, workspace);

        destination[0].ShouldBe(0.0);
        destination[4095].ShouldBe(8190.0);
        destination[4096].ShouldBe(8192.0);
        destination[4097].ShouldBe(-1.0);
    }

    private static ExpressionTree CreateLinearExpression() =>
        (Variable("x0") + Constant(2.0) * Variable("x1")).Build();

    private static DataFrame CreateLinearData(int rowCount) =>
        new([
            Series<double>.FromOwnedArray(
                "x0",
                Enumerable.Range(0, rowCount).Select(row => (double)row).ToArray()),
            Series<double>.FromOwnedArray(
                "x1",
                Enumerable.Range(0, rowCount).Select(row => row * 0.5).ToArray())
        ]);

    private sealed record OffsetSymbol() : Symbol<int>("offset", 0)
    {
        protected override int CreateValue(IRandomNumberGenerator random) => 1;

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => emitter.EmitConstant(node.Value);
    }

    [Fact]
    public void ReplaceMany_RejectsOverlappingPointsEvenIfAReplacementChangesNothing()
    {
        var expression = CreateLinearExpression();
        var point = expression.RootPoint.Child(1);

        Should.Throw<ArgumentException>(() => expression.ReplaceMany([(expression.RootPoint, expression), (point, Constant(7.0).Build())]));
        Should.Throw<ArgumentException>(() => expression.ReplaceMany([(point, Constant(7.0).Build()), (expression.RootPoint, expression)]));
        Should.Throw<ArgumentException>(() => expression.ReplaceMany([(point, point.ToExpression()), (point, Constant(7.0).Build())]));
    }
}

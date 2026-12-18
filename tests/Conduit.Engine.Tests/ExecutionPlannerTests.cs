using Conduit.Core.Workflows;
using Conduit.Engine.Planning;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

public class ExecutionPlannerTests
{
    private readonly ExecutionPlanner _planner = new();

    private static int StageOf(ExecutionPlan plan, string stepId) =>
        plan.Steps.Single(s => s.Step.Id == stepId).Stage;

    private static IReadOnlySet<string> AncestorsOf(ExecutionPlan plan, string stepId) =>
        plan.Steps.Single(s => s.Step.Id == stepId).Ancestors;

    [Fact]
    public void Plan_LinearChain_AssignsOneStagePerLink()
    {
        var workflow = WorkflowBuilder.New().Chain("a", "b", "c").Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(0, StageOf(plan, "a"));
        Assert.Equal(1, StageOf(plan, "b"));
        Assert.Equal(2, StageOf(plan, "c"));
        Assert.Equal(3, plan.StageCount);
    }

    [Fact]
    public void Plan_Diamond_PutsTheParallelBranchesOnTheSameStageAndTheJoinAfterThem()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "c", "d")
            .Edge("a", "b")
            .Edge("a", "c")
            .Edge("b", "d")
            .Edge("c", "d")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(0, StageOf(plan, "a"));
        Assert.Equal(1, StageOf(plan, "b"));
        Assert.Equal(1, StageOf(plan, "c"));
        Assert.Equal(2, StageOf(plan, "d"));
    }

    [Fact]
    public void Plan_StepWithPredecessorsOfDifferentDepth_LandsOnePastTheDeeperOne()
    {
        // a -> b -> c and a -> c. The shallow edge must not pull c up to stage 1.
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "c")
            .Edge("a", "b")
            .Edge("b", "c")
            .Edge("a", "c")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(2, StageOf(plan, "c"));
    }

    [Fact]
    public void Plan_DisconnectedSteps_AllLandAtStageZero()
    {
        var workflow = WorkflowBuilder.New().Steps("a", "b", "c").Build();

        var plan = _planner.Plan(workflow);

        Assert.All(plan.Steps, s => Assert.Equal(0, s.Stage));
        Assert.Equal(1, plan.StageCount);
    }

    [Fact]
    public void Plan_Cycle_ReportsTheCyclicStepsAndLeavesThemOutOfTheOrdering()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "c")
            .Edge("a", "b")
            .Edge("b", "c")
            .Edge("c", "b")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.True(plan.HasCycle);
        Assert.Equal(new[] { "b", "c" }, plan.CyclicStepIds.Order(StringComparer.Ordinal));
        Assert.Equal(new[] { "a" }, plan.Steps.Select(s => s.Step.Id));
    }

    [Fact]
    public void Plan_SelfLoop_IsReportedAsACycle()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Edge("a", "a")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.True(plan.HasCycle);
        Assert.Equal(new[] { "a" }, plan.CyclicStepIds);
        Assert.DoesNotContain(plan.Steps, s => s.Step.Id == "a");
    }

    [Fact]
    public void Plan_AcyclicWorkflow_ReportsNoCycle()
    {
        var workflow = WorkflowBuilder.New().Chain("a", "b").Build();

        var plan = _planner.Plan(workflow);

        Assert.False(plan.HasCycle);
        Assert.Empty(plan.CyclicStepIds);
    }

    [Fact]
    public void Plan_DuplicatedIdenticalEdge_DoesNotInflateIndegreeOrLoseTheTarget()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Edge("a", "b")
            .Edge("a", "b")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.False(plan.HasCycle);
        Assert.Equal(1, StageOf(plan, "b"));
        Assert.Equal(new[] { "a" }, AncestorsOf(plan, "b"));
    }

    [Fact]
    public void Plan_EdgeReferencingAMissingStep_IsIgnoredRatherThanThrowing()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Edge("a", "ghost")
            .Edge("ghost", "b")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.False(plan.HasCycle);
        Assert.Equal(0, StageOf(plan, "a"));
        Assert.Equal(0, StageOf(plan, "b"));
        Assert.Empty(AncestorsOf(plan, "b"));
    }

    [Fact]
    public void Plan_Chain_ReportsTheFullTransitiveAncestorSetNotJustDirectPredecessors()
    {
        var workflow = WorkflowBuilder.New().Chain("a", "b", "c", "d").Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(new[] { "a", "b", "c" }, AncestorsOf(plan, "d").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Plan_Diamond_MergesAncestorsFromBothBranches()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "c", "d")
            .Edge("a", "b")
            .Edge("a", "c")
            .Edge("b", "d")
            .Edge("c", "d")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(new[] { "a", "b", "c" }, AncestorsOf(plan, "d").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Plan_RootStep_HasNoAncestors()
    {
        var workflow = WorkflowBuilder.New().Chain("a", "b").Build();

        var plan = _planner.Plan(workflow);

        Assert.Empty(AncestorsOf(plan, "a"));
    }

    [Fact]
    public void Plan_EmptyWorkflow_PlansCleanlyWithNoStages()
    {
        var workflow = WorkflowBuilder.New().Build();

        var plan = _planner.Plan(workflow);

        Assert.Empty(plan.Steps);
        Assert.Equal(0, plan.StageCount);
        Assert.False(plan.HasCycle);
    }

    [Fact]
    public void Plan_Always_OrdersStepsByStageThenById()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("z", "a", "m")
            .Edge("z", "a")
            .Build();

        var plan = _planner.Plan(workflow);

        Assert.Equal(new[] { "m", "z", "a" }, plan.Steps.Select(s => s.Step.Id));
    }

    [Fact]
    public void Plan_StepWithIncomingEdges_CarriesThemWithTheirConditions()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Edge("a", "b", EdgeCondition.OnFailure)
            .Build();

        var plan = _planner.Plan(workflow);

        var incoming = Assert.Single(plan.Steps.Single(s => s.Step.Id == "b").Incoming);
        Assert.Equal(EdgeCondition.OnFailure, incoming.Condition);
    }

    [Fact]
    public void Plan_NullWorkflow_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _planner.Plan(null!));
    }
}

using Conduit.Core.Tools;
using Conduit.Core.Validation;
using Conduit.Core.Workflows;
using Conduit.Engine;
using Conduit.Engine.Planning;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

public class WorkflowValidatorTests
{
    private readonly WorkflowValidator _validator = new();

    private ValidationResult Validate(WorkflowDefinition workflow) =>
        _validator.Validate(workflow, TestTools.AllTools());

    private static void AssertRaised(ValidationResult result, string code) =>
        Assert.Contains(result.Issues, i => i.Code == code);

    private static void AssertNotRaised(ValidationResult result, string code) =>
        Assert.DoesNotContain(result.Issues, i => i.Code == code);

    private static ValidationIssue IssueWithCode(ValidationResult result, string code) =>
        result.Issues.First(i => i.Code == code);

    [Fact]
    public void Validate_ValidWorkflow_IsValidAndReportsNoErrors()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step("b", TestTools.ReporterId, WorkflowBuilder.Args(
                ("input", new StepOutputBinding("a", "count"))))
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_DuplicateStepId_ReportsCND001()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step("a")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND001");
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("ghost", "b")]
    [InlineData("a", "ghost")]
    public void Validate_EdgeEndpointThatIsNotAStep_ReportsCND002(string from, string to)
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Edge(from, to)
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND002");
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_StepConnectedToItself_ReportsCND003()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Edge("a", "a")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND003");
        Assert.Equal("a", IssueWithCode(result, "CND003").StepId);
    }

    [Fact]
    public void Validate_Cycle_ReportsCND004NamingTheStepsInvolved()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "c")
            .Edge("a", "b")
            .Edge("b", "c")
            .Edge("c", "b")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND004");
        Assert.Contains("b, c", IssueWithCode(result, "CND004").Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_AcyclicWorkflow_DoesNotReportCND004()
    {
        var workflow = WorkflowBuilder.New().Chain("a", "b", "c").Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND004");
    }

    [Fact]
    public void Validate_StepUsingAnUnregisteredTool_ReportsCND005()
    {
        var workflow = WorkflowBuilder.New().Step("a", "no-such-tool").Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND005");
        Assert.Equal("a", IssueWithCode(result, "CND005").StepId);
    }

    [Fact]
    public void Validate_ArgumentNamingAParameterTheToolDoesNotHave_ReportsCND006()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.ScannerId, WorkflowBuilder.Args(
                ("nonsense", new LiteralBinding("x"))))
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND006");
    }

    [Fact]
    public void Validate_PassThroughArgument_IsNotReportedAsAnUnknownParameter()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.ScannerId, WorkflowBuilder.Args(
                (CommandGenerator.PassThroughParameter, new LiteralBinding("--fast"))))
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND006");
    }

    [Fact]
    public void Validate_RequiredParameterLeftUnbound_ReportsCND007()
    {
        var workflow = WorkflowBuilder.New().Step("a", TestTools.StrictId).Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND007");
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_RequiredParameterWithADefaultLeftUnbound_DoesNotReportCND007()
    {
        var workflow = WorkflowBuilder.New().Step("a", TestTools.DefaultedId).Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND007");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_RequiredParameterBoundInAnyCase_DoesNotReportCND007()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.StrictId, WorkflowBuilder.Args(
                ("PATH", new LiteralBinding(@"C:\evidence"))))
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND007");
    }

    [Fact]
    public void Validate_BindingToAStepThatDoesNotExist_ReportsCND008()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.ReporterId, WorkflowBuilder.Args(
                ("input", new StepOutputBinding("ghost", "report"))))
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND008");
    }

    [Fact]
    public void Validate_BindingToAnOutputTheSourceToolDoesNotProduce_ReportsCND008()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step("b", TestTools.ReporterId, WorkflowBuilder.Args(
                ("input", new StepOutputBinding("a", "no-such-output"))))
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND008");
        AssertNotRaised(result, "CND009");
    }

    [Fact]
    public void Validate_BindingToAStepOnAParallelBranch_ReportsCND009()
    {
        // a fans out to b and c. c reads from b, which is real, registered and produces
        // the output - but it is not upstream of c, so the value may not exist yet.
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step("b", TestTools.ReporterId)
            .Step("c", TestTools.ReporterId, WorkflowBuilder.Args(
                ("input", new StepOutputBinding("b", "report"))))
            .Edge("a", "b")
            .Edge("a", "c")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND009");
        AssertNotRaised(result, "CND008");
        Assert.Equal("c", IssueWithCode(result, "CND009").StepId);
    }

    [Fact]
    public void Validate_BindingToATransitiveAncestor_DoesNotReportCND009()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step("b", TestTools.ReporterId)
            .Step("c", TestTools.ReporterId, WorkflowBuilder.Args(
                ("input", new StepOutputBinding("a", "count"))))
            .Edge("a", "b")
            .Edge("b", "c")
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND009");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_LoopItemBindingOnAStepThatDoesNotIterate_ReportsCND010()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.ScannerId, WorkflowBuilder.Args(
                ("path", new LoopItemBinding())))
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND010");
    }

    [Fact]
    public void Validate_LoopItemBindingOnAnIteratingStep_DoesNotReportCND010()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                WorkflowBuilder.Args(("path", new LoopItemBinding())),
                new ForEachSpec { SourceStepId = "a", SourceOutputName = "files" })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND010");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_BindingToAnUndeclaredWorkflowInput_ReportsCND011()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a", TestTools.ScannerId, WorkflowBuilder.Args(
                ("path", new WorkflowInputBinding("casePath"))))
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND011");
    }

    [Fact]
    public void Validate_BindingToADeclaredWorkflowInput_DoesNotReportCND011()
    {
        var workflow = WorkflowBuilder.New()
            .Input("casePath")
            .Step("a", TestTools.ScannerId, WorkflowBuilder.Args(
                ("path", new WorkflowInputBinding("casePath"))))
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND011");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_OrphanStep_ReportsCND012AsAWarningOnly()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b", "orphan")
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        var issue = IssueWithCode(result, "CND012");
        Assert.Equal("orphan", issue.StepId);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_SingleStepWorkflow_DoesNotReportCND012()
    {
        var workflow = WorkflowBuilder.New().Step("a").Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND012");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ToolWithUndocumentedArguments_ReportsCND013AsAWarningOnly()
    {
        var workflow = WorkflowBuilder.New().Step("a", TestTools.UndocumentedId).Build();

        var result = Validate(workflow);

        var issue = IssueWithCode(result, "CND013");
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void Validate_ForEachOverAStepThatDoesNotExist_ReportsCND014()
    {
        var workflow = WorkflowBuilder.New()
            .Step(
                "a",
                TestTools.ScannerId,
                forEach: new ForEachSpec { SourceStepId = "ghost", SourceOutputName = "files" })
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND014");
    }

    [Fact]
    public void Validate_ForEachOverAnOutputTheSourceToolDoesNotProduce_ReportsCND014()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                forEach: new ForEachSpec { SourceStepId = "a", SourceOutputName = "no-such-output" })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND014");
    }

    [Fact]
    public void Validate_ForEachOverAScalarOutput_ReportsCND015()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                forEach: new ForEachSpec { SourceStepId = "a", SourceOutputName = "count" })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND015");
        AssertNotRaised(result, "CND014");
    }

    [Fact]
    public void Validate_ForEachOverACollectionOutput_DoesNotReportCND015()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                forEach: new ForEachSpec { SourceStepId = "a", SourceOutputName = "files" })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND015");
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_ForEachOverAStepOnAParallelBranch_ReportsCND009()
    {
        var workflow = WorkflowBuilder.New()
            .Steps("a", "b")
            .Step(
                "c",
                TestTools.ScannerId,
                forEach: new ForEachSpec { SourceStepId = "b", SourceOutputName = "files" })
            .Edge("a", "b")
            .Edge("a", "c")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND009");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ForEachWithParallelismBelowOne_ReportsCND016(int parallelism)
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                forEach: new ForEachSpec
                {
                    SourceStepId = "a",
                    SourceOutputName = "files",
                    MaxParallelism = parallelism
                })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertRaised(result, "CND016");
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Validate_ForEachWithParallelismOfOne_DoesNotReportCND016()
    {
        var workflow = WorkflowBuilder.New()
            .Step("a")
            .Step(
                "b",
                TestTools.ScannerId,
                forEach: new ForEachSpec
                {
                    SourceStepId = "a",
                    SourceOutputName = "files",
                    MaxParallelism = 1
                })
            .Edge("a", "b")
            .Build();

        var result = Validate(workflow);

        AssertNotRaised(result, "CND016");
    }

    [Fact]
    public void Validate_EmptyWorkflow_IsValid()
    {
        var result = Validate(WorkflowBuilder.New().Build());

        Assert.True(result.IsValid);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Validate_NullTools_Throws()
    {
        var workflow = WorkflowBuilder.New().Step("a").Build();

        Assert.Throws<ArgumentNullException>(
            () => _validator.Validate(workflow, null!));
    }
}

using Conduit.Core.Tools;
using Conduit.Engine;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

public class CommandGeneratorTests
{
    private const string Exe = @"C:\tools\conduit-triage.exe";

    private readonly CommandGenerator _generator = new();

    private static Dictionary<string, string> Values(params (string Name, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);

    [Theory]
    [InlineData(ArgumentStyle.GnuSpaceSeparated, "--out", "--out x")]
    [InlineData(ArgumentStyle.GnuEquals, "--out", "--out=x")]
    [InlineData(ArgumentStyle.WindowsColon, "/out", "/out:x")]
    public void Generate_OptionInEachArgumentStyle_RendersTheToolsConvention(
        ArgumentStyle style,
        string flag,
        string expected)
    {
        var tool = TestTools.Tool("t", TestTools.Option("out", flag)) with { ArgumentStyle = style };

        var command = _generator.Generate(tool, Exe, Values(("out", "x")));

        Assert.Equal(expected, string.Join(' ', command.Arguments));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData("yes")]
    [InlineData("Yes")]
    [InlineData("1")]
    public void Generate_TruthySwitch_EmitsTheBareFlag(string value)
    {
        var tool = TestTools.Tool("t", TestTools.Switch("recursive", "--recursive"));

        var command = _generator.Generate(tool, Exe, Values(("recursive", value)));

        Assert.Equal(new[] { "--recursive" }, command.Arguments);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("0")]
    [InlineData("no")]
    [InlineData("")]
    public void Generate_FalsySwitch_OmitsTheFlag(string value)
    {
        var tool = TestTools.Tool("t", TestTools.Switch("recursive", "--recursive"));

        var command = _generator.Generate(tool, Exe, Values(("recursive", value)));

        Assert.Empty(command.Arguments);
    }

    [Fact]
    public void Generate_SwitchNotSupplied_OmitsTheFlag()
    {
        var tool = TestTools.Tool("t", TestTools.Switch("recursive", "--recursive"));

        var command = _generator.Generate(tool, Exe, Values());

        Assert.Empty(command.Arguments);
    }

    [Fact]
    public void Generate_PositionalsAndOptions_PlacesPositionalsAfterOptionsInPositionOrder()
    {
        var tool = TestTools.Tool(
            "t",
            TestTools.Positional("second", position: 2),
            TestTools.Option("out", "--out"),
            TestTools.Positional("first", position: 1));

        var command = _generator.Generate(
            tool,
            Exe,
            Values(("second", "b"), ("out", "x"), ("first", "a")));

        Assert.Equal(new[] { "--out", "x", "a", "b" }, command.Arguments);
    }

    [Fact]
    public void Generate_ToolWithVerb_EmitsTheVerbFirst()
    {
        var tool = TestTools.Tool("t", TestTools.Option("path", "--path")) with { Verb = "scan" };

        var command = _generator.Generate(tool, Exe, Values(("path", "x")));

        Assert.Equal(new[] { "scan", "--path", "x" }, command.Arguments);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Generate_ToolWithoutVerb_EmitsNoVerb(string verb)
    {
        var tool = TestTools.Tool("t", TestTools.Option("path", "--path")) with { Verb = verb };

        var command = _generator.Generate(tool, Exe, Values(("path", "x")));

        Assert.Equal(new[] { "--path", "x" }, command.Arguments);
    }

    [Fact]
    public void Generate_SeveralOptions_PreservesDeclarationOrderNotSuppliedOrder()
    {
        var tool = TestTools.Tool(
            "t",
            TestTools.Option("alpha", "--alpha"),
            TestTools.Option("beta", "--beta"),
            TestTools.Option("gamma", "--gamma"));

        var command = _generator.Generate(
            tool,
            Exe,
            Values(("gamma", "3"), ("alpha", "1"), ("beta", "2")));

        Assert.Equal(new[] { "--alpha", "1", "--beta", "2", "--gamma", "3" }, command.Arguments);
    }

    [Fact]
    public void Generate_RequiredParameterWithNoValueAndNoDefault_Throws()
    {
        var tool = TestTools.Tool("triage", TestTools.Option("path", "--path", required: true));

        var error = Assert.Throws<InvalidOperationException>(
            () => _generator.Generate(tool, Exe, Values()));

        Assert.Contains("path", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Generate_OptionalParameterWithNoValue_IsOmittedSilently()
    {
        var tool = TestTools.Tool(
            "t",
            TestTools.Option("path", "--path"),
            TestTools.Option("out", "--out"));

        var command = _generator.Generate(tool, Exe, Values(("out", "x")));

        Assert.Equal(new[] { "--out", "x" }, command.Arguments);
    }

    [Fact]
    public void Generate_OptionalParameterWithDefaultAndNoValue_EmitsTheDefault()
    {
        var tool = TestTools.Tool("t", TestTools.Option("out", "--out", defaultValue: "fallback"));

        var command = _generator.Generate(tool, Exe, Values());

        Assert.Equal(new[] { "--out", "fallback" }, command.Arguments);
    }

    [Fact]
    public void Generate_ValueSuppliedForParameterWithDefault_PrefersTheSuppliedValue()
    {
        var tool = TestTools.Tool("t", TestTools.Option("out", "--out", defaultValue: "fallback"));

        var command = _generator.Generate(tool, Exe, Values(("out", "explicit")));

        Assert.Equal(new[] { "--out", "explicit" }, command.Arguments);
    }

    [Fact]
    public void Generate_RequiredParameterWithDefaultAndNoValue_EmitsDefaultInsteadOfThrowing()
    {
        var tool = TestTools.Tool("t", TestTools.Option("out", "--out", required: true, defaultValue: "fallback"));

        var command = _generator.Generate(tool, Exe, Values());

        Assert.Equal(new[] { "--out", "fallback" }, command.Arguments);
    }

    [Theory]
    [InlineData("path")]
    [InlineData("PATH")]
    [InlineData("Path")]
    public void Generate_ValueKeyDifferingOnlyInCase_IsStillMatched(string key)
    {
        var tool = TestTools.Tool("t", TestTools.Option("path", "--path"));

        var command = _generator.Generate(tool, Exe, Values((key, @"C:\evidence")));

        Assert.Equal(new[] { "--path", @"C:\evidence" }, command.Arguments);
    }

    [Fact]
    public void Generate_PassThroughArguments_AreSplitOnWhitespace()
    {
        var tool = TestTools.Tool("t");

        var command = _generator.Generate(
            tool,
            Exe,
            Values((CommandGenerator.PassThroughParameter, "--fast  --threads\t4")));

        Assert.Equal(new[] { "--fast", "--threads", "4" }, command.Arguments);
    }

    [Fact]
    public void Generate_PassThroughArgumentsWithQuotedRun_KeepsTheRunAsOneArgument()
    {
        var tool = TestTools.Tool("t");

        var command = _generator.Generate(
            tool,
            Exe,
            Values((CommandGenerator.PassThroughParameter, "--extra \"C:\\two words\\file.txt\" --fast")));

        Assert.Equal(new[] { "--extra", @"C:\two words\file.txt", "--fast" }, command.Arguments);
    }

    [Fact]
    public void Generate_PassThroughArguments_AreAppendedAfterEverythingElse()
    {
        var tool = TestTools.Tool(
            "t",
            TestTools.Option("out", "--out"),
            TestTools.Positional("target", position: 1)) with { Verb = "scan" };

        var command = _generator.Generate(
            tool,
            Exe,
            Values(("out", "x"), ("target", "t1"), (CommandGenerator.PassThroughParameter, "--raw 7")));

        Assert.Equal(new[] { "scan", "--out", "x", "t1", "--raw", "7" }, command.Arguments);
    }

    [Fact]
    public void Generate_BlankPassThroughArguments_AddNothing()
    {
        var tool = TestTools.Tool("t");

        var command = _generator.Generate(
            tool,
            Exe,
            Values((CommandGenerator.PassThroughParameter, "   ")));

        Assert.Empty(command.Arguments);
    }

    [Fact]
    public void Generate_UndeclaredValueThatIsNotThePassThrough_IsIgnored()
    {
        var tool = TestTools.Tool("t", TestTools.Option("out", "--out"));

        var command = _generator.Generate(tool, Exe, Values(("out", "x"), ("unknown", "y")));

        Assert.Equal(new[] { "--out", "x" }, command.Arguments);
    }

    [Fact]
    public void Generate_Always_UsesTheExecutablePathItWasGivenRatherThanTheDefinitions()
    {
        var tool = TestTools.Tool("t");

        var command = _generator.Generate(tool, Exe, Values());

        Assert.Equal(Exe, command.Executable);
    }
}

using Conduit.Core.Runs;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

/// <summary>
/// Exercises the Windows quoting rules in <see cref="CommandLine.ToDisplayString"/>.
/// Expected strings are derived by hand from the C runtime's argv rules: a run of 2n
/// backslashes before a quote collapses to n backslashes and toggles quoting, a run of
/// 2n+1 collapses to n plus a literal quote, and backslashes not followed by a quote are
/// literal. The round-trip theory at the end re-parses the rendered string to prove the
/// vector survives.
/// </summary>
public class CommandLineTests
{
    private const string Exe = "tool.exe";

    private static CommandLine Command(params string[] arguments) =>
        new() { Executable = Exe, Arguments = arguments };

    [Fact]
    public void ToDisplayString_ArgumentWithoutSpecialCharacters_IsNotQuoted()
    {
        var command = Command("--path", @"C:\evidence\case01.e01");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe --path C:\evidence\case01.e01", rendered);
    }

    [Fact]
    public void ToDisplayString_ArgumentContainingSpace_IsWrappedInQuotes()
    {
        var command = Command(@"C:\two words\image.e01");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""C:\two words\image.e01""", rendered);
    }

    [Theory]
    [InlineData("\t")]
    [InlineData("\n")]
    [InlineData("\v")]
    public void ToDisplayString_ArgumentContainingOtherSeparators_IsWrappedInQuotes(string separator)
    {
        var command = Command("a" + separator + "b");

        var rendered = command.ToDisplayString();

        Assert.Equal("tool.exe \"a" + separator + "b\"", rendered);
    }

    [Fact]
    public void ToDisplayString_ArgumentContainingQuote_BackslashEscapesIt()
    {
        var command = Command(@"say ""hi""");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""say \""hi\""""", rendered);
    }

    [Fact]
    public void ToDisplayString_ArgumentWhoseOnlySpecialCharacterIsAQuote_IsQuotedAndEscaped()
    {
        var command = Command(@"a""b");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""a\""b""", rendered);
    }

    [Fact]
    public void ToDisplayString_QuotedArgumentEndingInBackslash_DoublesTheTrailingBackslash()
    {
        var command = Command(@"C:\two words\");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""C:\two words\\""", rendered);
    }

    [Fact]
    public void ToDisplayString_QuotedArgumentEndingInSeveralBackslashes_DoublesThemAll()
    {
        var command = Command(@"two words\\\");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""two words\\\\\\""", rendered);
    }

    [Fact]
    public void ToDisplayString_BackslashesBeforeAnEmbeddedQuote_AreDoubledAndTheQuoteEscaped()
    {
        var command = Command(@"a b\""c");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe ""a b\\\""c""", rendered);
    }

    [Fact]
    public void ToDisplayString_UnquotedArgumentEndingInBackslash_IsLeftExactlyAsItIs()
    {
        // No separator and no quote, so the argument needs no quoting at all. The CRT only
        // gives a backslash special meaning immediately before a quote, so the trailing
        // backslash here is already literal and must not be doubled.
        var command = Command(@"C:\evidence\");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe C:\evidence\", rendered);
    }

    [Fact]
    public void ToDisplayString_EmptyArgument_RendersAsAnEmptyQuotedString()
    {
        var command = Command("");

        var rendered = command.ToDisplayString();

        Assert.Equal(@"tool.exe """"", rendered);
    }

    [Fact]
    public void ToDisplayString_ExecutableContainingSpace_IsQuotedToo()
    {
        var command = new CommandLine
        {
            Executable = @"C:\Program Files\Conduit\triage.exe",
            Arguments = ["--fast"]
        };

        var rendered = command.ToDisplayString();

        Assert.Equal(@"""C:\Program Files\Conduit\triage.exe"" --fast", rendered);
    }

    [Fact]
    public void ToDisplayString_NoArguments_RendersTheExecutableAlone()
    {
        var command = new CommandLine { Executable = Exe, Arguments = [] };

        var rendered = command.ToDisplayString();

        Assert.Equal("tool.exe", rendered);
    }

    [Fact]
    public void ToString_Always_MatchesToDisplayString()
    {
        var command = Command(@"C:\two words\", @"a""b", "");

        Assert.Equal(command.ToDisplayString(), command.ToString());
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("two words")]
    [InlineData(@"C:\evidence\")]
    [InlineData(@"C:\two words\")]
    [InlineData(@"say ""hi""")]
    [InlineData(@"a""b")]
    [InlineData("")]
    [InlineData("trailing\\\\")]
    [InlineData("tab\there")]
    [InlineData(@"--path=C:\Program Files\x")]
    [InlineData(@"\\server\share\two words\")]
    public void ToDisplayString_AnyArgument_SurvivesReparsingWithTheCrtRules(string argument)
    {
        var command = Command("--first", argument, "--last");

        var reparsed = WindowsCommandLineParser.Parse(command.ToDisplayString());

        Assert.Equal(new[] { Exe, "--first", argument, "--last" }, reparsed);
    }
}

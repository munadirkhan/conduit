using Conduit.Core.Tools;
using Conduit.Engine;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

public class OutputExtractorTests
{
    private static readonly Func<string, string?> NoParameters = _ => null;
    private static readonly Func<string, string?> NoFiles = _ => null;

    private readonly OutputExtractor _extractor = new();

    private IReadOnlyList<string> Extract(ToolOutput output, string stdout = "") =>
        _extractor.Extract(output, stdout, NoParameters, NoFiles);

    [Fact]
    public void Extract_StdoutText_TrimsAndReturnsASingleValue()
    {
        var output = TestTools.Output("summary", source: OutputSource.StdoutText);

        var values = Extract(output, "  12 files carved \r\n");

        Assert.Equal(new[] { "12 files carved" }, values);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \r\n ")]
    public void Extract_StdoutTextWithNothingOnStdout_ReturnsEmpty(string stdout)
    {
        var output = TestTools.Output("summary", source: OutputSource.StdoutText);

        var values = Extract(output, stdout);

        Assert.Empty(values);
    }

    [Fact]
    public void ExtractJson_DottedPathIntoANestedObject_ReturnsTheLeafValue()
    {
        const string json = """{"result":{"case":{"id":"CASE-42"}}}""";

        var values = _extractor.ExtractJson(json, "result.case.id");

        Assert.Equal(new[] { "CASE-42" }, values);
    }

    [Fact]
    public void ExtractJson_PathCrossingAnArray_ProjectsTheRemainderOverEveryElement()
    {
        const string json = """{"files":[{"path":"a"},{"path":"b"}]}""";

        var values = _extractor.ExtractJson(json, "files.path");

        Assert.Equal(new[] { "a", "b" }, values);
    }

    [Fact]
    public void ExtractJson_NestedArrays_AreFlattened()
    {
        const string json =
            """{"groups":[{"files":[{"path":"a"},{"path":"b"}]},{"files":[{"path":"c"}]}]}""";

        var values = _extractor.ExtractJson(json, "groups.files.path");

        Assert.Equal(new[] { "a", "b", "c" }, values);
    }

    [Fact]
    public void ExtractJson_ArrayElementMissingTheProjectedMember_ContributesNothing()
    {
        const string json = """{"files":[{"path":"a"},{"other":"b"},{"path":"c"}]}""";

        var values = _extractor.ExtractJson(json, "files.path");

        Assert.Equal(new[] { "a", "c" }, values);
    }

    [Fact]
    public void ExtractJson_RootLevelArray_IsProjectedDirectly()
    {
        const string json = """[{"path":"a"},{"path":"b"}]""";

        var values = _extractor.ExtractJson(json, "path");

        Assert.Equal(new[] { "a", "b" }, values);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("result.missing")]
    [InlineData("result.case.id.deeper")]
    public void ExtractJson_PathThatDoesNotExist_ReturnsEmptyRatherThanThrowing(string path)
    {
        const string json = """{"result":{"case":{"id":"CASE-42"}}}""";

        var values = _extractor.ExtractJson(json, path);

        Assert.Empty(values);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"unterminated\": ")]
    [InlineData("{,}")]
    public void ExtractJson_MalformedJson_ReturnsEmptyRatherThanThrowing(string json)
    {
        var values = _extractor.ExtractJson(json, "anything");

        Assert.Empty(values);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ExtractJson_BlankDocument_ReturnsEmpty(string json)
    {
        var values = _extractor.ExtractJson(json, "anything");

        Assert.Empty(values);
    }

    [Fact]
    public void ExtractJson_MixedScalarTypes_StringifiesThemAndDropsNull()
    {
        const string json = """{"values":[1,2.5,true,false,null,"x"]}""";

        var values = _extractor.ExtractJson(json, "values");

        Assert.Equal(new[] { "1", "2.5", "true", "false", "x" }, values);
    }

    [Fact]
    public void ExtractJson_EmptyPath_StringifiesTheRootItself()
    {
        var values = _extractor.ExtractJson("\"hello\"", "");

        Assert.Equal(new[] { "hello" }, values);
    }

    [Fact]
    public void Extract_StdoutJson_ReadsThePathOutOfStdout()
    {
        var output = TestTools.Output("files", OutputType.Collection, OutputSource.StdoutJson, "files.path");

        var values = Extract(output, """{"files":[{"path":"a"},{"path":"b"}]}""");

        Assert.Equal(new[] { "a", "b" }, values);
    }

    [Fact]
    public void Extract_ParameterEcho_ReadsFromTheSuppliedLookup()
    {
        var output = TestTools.Output("outDir", source: OutputSource.ParameterEcho, path: "out");

        var values = _extractor.Extract(
            output,
            stdout: "",
            parameterLookup: name => name == "out" ? @"C:\results" : null,
            fileReader: NoFiles);

        Assert.Equal(new[] { @"C:\results" }, values);
    }

    [Fact]
    public void Extract_ParameterEchoForAnUnsuppliedParameter_ReturnsEmpty()
    {
        var output = TestTools.Output("outDir", source: OutputSource.ParameterEcho, path: "out");

        var values = Extract(output);

        Assert.Empty(values);
    }

    [Fact]
    public void Extract_JsonFile_ReadsThroughTheSuppliedFileReader()
    {
        var output = TestTools.Output(
            "hits",
            OutputType.Collection,
            OutputSource.JsonFile,
            path: "files.path",
            fileParameter: "manifest");
        var readPaths = new List<string>();

        var values = _extractor.Extract(
            output,
            stdout: "ignored",
            parameterLookup: name => name == "manifest" ? @"C:\run\manifest.json" : null,
            fileReader: path =>
            {
                readPaths.Add(path);
                return """{"files":[{"path":"a"},{"path":"b"}]}""";
            });

        Assert.Equal(new[] { "a", "b" }, values);
        Assert.Equal(new[] { @"C:\run\manifest.json" }, readPaths);
    }

    [Fact]
    public void Extract_JsonFileWhoseParameterIsAbsent_ReturnsEmptyWithoutReadingAnything()
    {
        var output = TestTools.Output(
            "hits",
            OutputType.Collection,
            OutputSource.JsonFile,
            path: "files.path",
            fileParameter: "manifest");
        var reads = 0;

        var values = _extractor.Extract(
            output,
            stdout: "",
            parameterLookup: NoParameters,
            fileReader: _ =>
            {
                reads++;
                return null;
            });

        Assert.Empty(values);
        Assert.Equal(0, reads);
    }

    [Fact]
    public void Extract_JsonFileThatReadsBackEmpty_ReturnsEmpty()
    {
        var output = TestTools.Output(
            "hits",
            OutputType.Collection,
            OutputSource.JsonFile,
            path: "files.path",
            fileParameter: "manifest");

        var values = _extractor.Extract(
            output,
            stdout: "",
            parameterLookup: _ => @"C:\run\manifest.json",
            fileReader: _ => null);

        Assert.Empty(values);
    }

    [Fact]
    public void Extract_NullOutput_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => _extractor.Extract(null!, "", NoParameters, NoFiles));
    }
}

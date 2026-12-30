public class PlannerTests
{
    internal static Inputs Site() => ArchiveReader.Read(Fixtures.Sample("Dictionary"), Fixtures.Sample("ContentTypes"));
    internal static Inputs Data(string info, string extra = "", params string[] aliases) => ArchiveReader.Read(
        Fixtures.Zip(aliases.Select((a,i) => ($"{i}.config", $"<Dictionary Alias='{a}'><Translations><Translation Language='en-US'>A &amp; B</Translation></Translations></Dictionary>")).ToArray()),
        Fixtures.Zip(("test.config", $"<ContentType><Info>{info}</Info>{extra}</ContentType>")));

    [Fact]
    public void HeaderControls()
    {
        var plan = MigrationPlanner.Analyze(Site(), new());
        Assert.True(plan.CanExport, string.Join(";", plan.Issues));
        var rows = plan.Changes.Where(c => c.File == "headercontrols.config").ToList();
        Assert.Equal(3, rows.Count(c => c.NewValue == "#tabs_content_tab"));
        Assert.Contains(rows, c => c.NewValue == "{#properties_subtitle_desc}");
        Assert.DoesNotContain(rows, c => c.OldValue == "#ContentTab");
        Assert.DoesNotContain(plan.Changes, c => c.File == "article.config");
    }

    [Fact]
    public void AreasAndNative()
    {
        var data = Data("<Name>#A</Name><Description>#contentTypes_old</Description>",
            "<GenericProperties><GenericProperty><MandatoryMessage>#A</MandatoryMessage><ValidationRegExpMessage>#A</ValidationRegExpMessage></GenericProperty></GenericProperties>", "A");
        var plan = MigrationPlanner.Analyze(data, new());
        Assert.True(plan.Incremental);
        Assert.Equal(2, plan.Changes.Count(x => x.NewValue == "{#properties_a}"));
        Assert.Contains(plan.Changes, x => x.NewValue == "#contentTypes_a");
        Assert.Equal(2, plan.KeyCount);
    }

    [Fact]
    public void RejectsAmbiguity()
    {
        Assert.False(MigrationPlanner.Analyze(Data("<Name>#A B</Name><Description>#A-B</Description>", "", "A B", "A-B"), new()).CanExport);
        Assert.False(MigrationPlanner.Analyze(Data("<Name>#!!!</Name>", "", "!!!"), new()).CanExport);
        Assert.False(MigrationPlanner.Analyze(Data("", "<GenericProperties><GenericProperty><Tab Alias='x'>#A</Tab></GenericProperty></GenericProperties>", "A"), new()).CanExport);
    }

    [Fact]
    public void MissingValuesRequireDecision()
    {
        var data = Data("<Name>#A</Name>", "", "A");
        var options = new MigrationOptions(Cultures: ["en-US", "en-GB"]);
        Assert.False(MigrationPlanner.Analyze(data, options).CanExport);
        Assert.Empty(MigrationPlanner.Analyze(data, options with { SkipMissing = true }).Changes);
        var fallback = MigrationPlanner.Analyze(data, options with { Fallback = "en-US" });
        Assert.Equal("A & B", Assert.Single(fallback.Changes).Values["en-GB"]);
        Assert.Empty(MigrationPlanner.Analyze(data, new(Files: [])).Changes);
    }
}

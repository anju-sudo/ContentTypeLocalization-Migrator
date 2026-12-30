public class ReviewTests
{
    [Theory]
    [InlineData("literal")]
    [InlineData("#tabs_native")]
    public void TabDependency(string label)
    {
        var inputs = PlannerTests.Data("", $"<Tabs><Tab><Caption>#A</Caption><Alias>#id</Alias><Type>Tab</Type></Tab></Tabs><GenericProperties><GenericProperty><Tab Alias='#id'>{label}</Tab></GenericProperty></GenericProperties>", "A");
        Assert.False(MigrationPlanner.Analyze(inputs, new()).CanExport);
    }

    [Fact]
    public void SelectedFallbackOnly() => Assert.False(MigrationPlanner.Analyze(PlannerTests.Data("<Name>#A</Name>", "", "A"),
        new(Cultures: ["en-GB"], Fallback:"en-US")).CanExport);

    [Fact]
    public void SkipBeforeReservation()
    {
        var inputs = ArchiveReader.Read(Fixtures.Zip(("a.config", "<Dictionary Alias='A-B'/>"),
            ("b.config", "<Dictionary Alias='A B'><Translations><Translation Language='da'>Hej</Translation></Translations></Dictionary>")),
            Fixtures.Zip(("x.config", "<ContentType><Info><Name>#A-B</Name><Description>#A B</Description></Info></ContentType>")));
        var plan = MigrationPlanner.Analyze(inputs, new(SkipMissing:true));
        Assert.True(plan.CanExport);
        Assert.Equal("A B", Assert.Single(plan.Changes).Alias);
    }

    [Fact]
    public void ReuseTranslations()
    {
        var properties = string.Concat(Enumerable.Repeat("<GenericProperty><Name>#A</Name></GenericProperty>", 1000));
        var plan = MigrationPlanner.Analyze(PlannerTests.Data("", $"<GenericProperties>{properties}</GenericProperties>", "A"), new());
        Assert.Equal(1000, plan.Changes.Count);
        Assert.Same(plan.Changes[0].Values, plan.Changes[^1].Values);
    }

    [Fact]
    public void BoundsExpansion()
    {
        var cultures = Enumerable.Range(1, 129).Select(x => $"en-{x:000}").ToArray();
        Assert.False(MigrationPlanner.Analyze(PlannerTests.Data("<Name>#A</Name>", "", "A"), new(Cultures:cultures, SkipMissing:true)).CanExport);
    }

    [Fact]
    public void OtherConflicts()
    {
        var inputs = PlannerTests.Data("<Name>#Ab\u4e00</Name><Description>#Ab\u4e01</Description>", "", "Ab\u4e00", "Ab\u4e01");
        Assert.False(MigrationPlanner.Analyze(inputs, new()).CanExport);
        var selected = PlannerTests.Data("<Name>#A</Name>", "", "A");
        Assert.False(MigrationPlanner.Analyze(selected, new(Cultures:["en-US","en-GB"], CultureMap:new(){{"en-US","en"},{"en-GB","en"}},Fallback:"en-US")).CanExport);
        Assert.Throws<InvalidOperationException>(() => MigrationExporter.Export(inputs, MigrationPlanner.Analyze(selected, new())));
    }
}

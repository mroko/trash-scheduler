using TrashScheduler.Core;

namespace TrashScheduler.Core.Tests;

public class ScheduleJsonTests
{
    [Fact]
    public void Reads_the_published_format()
    {
        var data = Sample.Data;

        Assert.Equal(7, data.Areas.Count);
        Assert.Equal(Housing.Multi, data.Areas[^1].Housing);
        Assert.Equal([WasteType.Green, WasteType.Ashes], data.Collections["1"][new DateOnly(2026, 12, 29)]);
        Assert.Equal(2, data.Coverage["1"].Count);
    }

    [Fact]
    public void Writing_and_reading_changes_nothing()
    {
        var written = ScheduleJson.Write(Sample.Data);

        Assert.Equal(written, ScheduleJson.Write(ScheduleJson.Read(written)));
        Assert.Contains("\"Żwirowa\"", written);
        Assert.Contains("\"2026-12-29\"", written);
        Assert.Contains("\"24B1\"", written);
        Assert.Contains("\"validTo\": null", written);
    }

    [Fact]
    public void A_newer_format_is_reported_even_if_the_rest_is_unreadable() =>
        Assert.Throws<NewerSchemaException>(() => ScheduleJson.Read("""{ "schemaVersion": 2, "areas": "changed" }"""));

    [Theory]
    [InlineData("")]
    [InlineData("<html>404</html>")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{ "schemaVersion": "1" }""")]
    [InlineData("""{ "schemaVersion": 1 }""")]
    [InlineData("""{ "schemaVersion": 0 }""")]
    public void Garbage_is_rejected(string json) =>
        Assert.Throws<InvalidScheduleException>(() => ScheduleJson.Read(json));

    [Theory]
    [InlineData("\"green\", \"ashes\"", "\"green\", \"radioactive\"")]
    [InlineData("\"green\", \"ashes\"", "\"green\", \"green\"")]
    [InlineData("\"green\", \"ashes\"", "")]
    [InlineData("2026-12-29", "2027-01-05")]
    [InlineData("\"collections\": { \"1\"", "\"collections\": { \"9\"")]
    [InlineData("\"area\": \"4\"", "\"area\": \"9\"")]
    [InlineData("\"58d\"", "\"d58\"")]
    [InlineData("\"name\": \"Potokowa\"", "\"name\": \"Pucka\"")]
    [InlineData("\"name\": \"Potokowa\"", "\"name\": null")]
    [InlineData("\"to\": \"2026-03-31\"", "\"to\": \"2025-03-31\"")]
    public void Contradictory_data_is_rejected(string original, string replacement)
    {
        Assert.Contains(original, Sample.Json);

        Assert.Throws<InvalidScheduleException>(() => ScheduleJson.Read(Sample.Json.Replace(original, replacement)));
    }
}

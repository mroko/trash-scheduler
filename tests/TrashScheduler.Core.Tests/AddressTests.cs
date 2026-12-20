using TrashScheduler.Core;
using static TrashScheduler.Core.Tests.Sample;

namespace TrashScheduler.Core.Tests;

public class AddressTests
{
    [Theory]
    [InlineData("24", "24")]
    [InlineData(" 24 ", "24")]
    [InlineData("24a", "24A")]
    [InlineData("24/C", "24C")]
    [InlineData("24 b", "24B")]
    [InlineData("24-d", "24D")]
    [InlineData("24B1", "24B1")]
    [InlineData("24/3", "24")]
    [InlineData("24a/3", "24A")]
    public void House_numbers_are_understood(string text, string expected)
    {
        Assert.True(HouseNumber.TryParse(text, out var number));
        Assert.Equal(expected, number.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("24-26")]
    [InlineData("24 abc")]
    [InlineData("99999")]
    public void Other_texts_are_not_house_numbers(string? text) => Assert.False(HouseNumber.TryParse(text, out _));

    [Fact]
    public void House_numbers_are_ordered_by_number_then_letter()
    {
        string[] expected = ["9", "10", "10A", "24", "24A", "24B", "24B1", "24B2", "24B10", "24C", "58", "58A", "58D", "59"];

        Assert.Equal(expected, expected.Reverse().Select(HouseNumber.Parse).Order().Select(n => n.ToString()));
    }

    [Theory]
    [InlineData("Pucka", "1", "6")]
    [InlineData("Pucka", "5", "6")]
    [InlineData("Pucka", "7", "2")]
    [InlineData("Pucka", "61", "2")]
    [InlineData("Pucka", "63", null)]
    [InlineData("Pucka", "10", "6")]
    [InlineData("Pucka", "10a", "5")]
    [InlineData("Pucka", "58", "5")]
    [InlineData("Pucka", "58b", null)]
    [InlineData("Pucka", "58d", "3")]
    [InlineData("Pucka", "98", "3")]
    [InlineData("Pucka", "100", null)]
    [InlineData("pucka", "58", "5")]
    [InlineData("Aleja Lipowa", "9a", "3")]
    [InlineData("Aleja Lipowa", "11", "4")]
    [InlineData("Aleja Lipowa", "19", "4")]
    [InlineData("Aleja Lipowa", "21", "3")]
    [InlineData("Aleja Lipowa", "24", "5")]
    [InlineData("Aleja Lipowa", "24a", null)]
    [InlineData("Aleja Lipowa", "24b1", "4")]
    [InlineData("Potokowa", "3", null)]
    [InlineData("Żwirowa", "3", "1")]
    [InlineData("Żwirowa", null, "1")]
    [InlineData("Pucka", null, null)]
    [InlineData("Nieznana", "1", null)]
    public void Addresses_lead_to_the_published_area(string street, string? number, string? area) =>
        Assert.Equal(area, AddressLookup.FindArea(Data, street, number is null ? null : HouseNumber.Parse(number), Day("2026-12-20")));

    [Fact]
    public void An_address_in_two_areas_gives_no_result()
    {
        var street = new Street("Potokowa",
        [
            new StreetAssignment { Area = "1", ValidFrom = Day("2026-01-01") },
            new StreetAssignment { Area = "2", ValidFrom = Day("2026-01-01") },
        ]);

        Assert.Null(AddressLookup.FindArea(DataWith(new() { ["1"] = [], ["2"] = [] }, streets: street), "Potokowa", null, Day("2026-06-01")));
    }

    [Fact]
    public void A_street_moving_to_another_area_follows_the_new_schedule()
    {
        var street = new Street("Polna",
        [
            new StreetAssignment { Area = "1", ValidFrom = Day("2026-01-01"), ValidTo = Day("2027-12-31") },
            new StreetAssignment { Area = "2", ValidFrom = Day("2028-01-01") },
        ]);
        var data = DataWith(new()
        {
            ["1"] = [("2027-12-31", [WasteType.Paper]), ("2028-01-01", [WasteType.Paper])],
            ["2"] = [("2027-12-31", [WasteType.Glass]), ("2028-01-01", [WasteType.Glass])],
        }, streets: street);

        var byAddress = new CollectionCalendar(data, new AreaSelection("1", "Polna", HouseNumber.Parse("4")));
        var byHand = new CollectionCalendar(data, new AreaSelection("1"));

        Assert.Equal([WasteType.Paper], byAddress.On(Day("2027-12-31"))!.Types);
        Assert.Equal([WasteType.Glass], byAddress.On(Day("2028-01-01"))!.Types);
        Assert.Equal([WasteType.Paper], byHand.On(Day("2028-01-01"))!.Types);
    }

    [Fact]
    public void An_address_that_stops_matching_keeps_the_last_known_area_and_asks_for_attention()
    {
        var data = DataWith(new() { ["1"] = [("2026-12-21", [WasteType.Glass])] });
        var lost = new AreaSelection("1", "Zniknięta", HouseNumber.Parse("4"));

        Assert.NotNull(new CollectionCalendar(data, lost).On(Day("2026-12-21")));
        Assert.True(lost.NeedsAttention(data, Day("2026-12-20")));
        Assert.False(new AreaSelection("1").NeedsAttention(data, Day("2026-12-20")));
        Assert.False(new AreaSelection("5", "Pucka", HouseNumber.Parse("58")).NeedsAttention(Data, Day("2026-12-20")));
    }
}

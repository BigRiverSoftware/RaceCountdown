namespace EventFeedBuilder.Tests;

public class RoundNamesTests
{
    [Theory]
    [InlineData("2026 ITM Taupō Super 440", "ITM", "Taupō Super 440")]
    [InlineData("2026 Bathurst 1000", null, "Bathurst 1000")]
    [InlineData("2026 AirTouch 500 at The Bend", "AirTouch", "500 at The Bend")]
    [InlineData("2026 bp Adelaide Grand Final", "BP", "Adelaide Grand Final")]                         // case-insensitive
    [InlineData("2026 Sandown 500 presented by Penrite", "Penrite", "Sandown 500 presented by Penrite")] // only a leading sponsor is removed
    [InlineData("2026 ITM", "ITM", "ITM")]                                                              // empty result: title without year
    [InlineData("Melbourne SuperSprint", null, "Melbourne SuperSprint")]                                // no year
    [InlineData("2026 Bosch Power Tools Perth Super 440", "Bosch Power Tools - Event Logo", "Perth Super 440")]
    [InlineData("2026 DUNLOP Sydney 500", "Dunlop ", "Sydney 500")]
    [InlineData("2026 Bathurst 1000", "White", "Bathurst 1000")]
    [InlineData("2026 Penrite Oil Sandown 500", "Penrite Event Logo", "Oil Sandown 500")]
    [InlineData("2026 Bathurst 1000", "Bat", "Bathurst 1000")]                                         // whole words only
    public void Derive(string title, string? sponsor, string expected) =>
        Assert.Equal(expected, RoundNames.Derive(title, sponsor));

    [Theory]
    [InlineData("2026-taupo", "taupo")]
    [InlineData("2027-bathurst-1000", "bathurst-1000")]
    [InlineData("melbourne", "melbourne")]
    public void SlugKey(string slug, string expected) => Assert.Equal(expected, RoundNames.SlugKey(slug));
}

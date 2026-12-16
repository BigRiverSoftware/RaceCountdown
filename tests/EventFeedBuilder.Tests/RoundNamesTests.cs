namespace EventFeedBuilder.Tests;

public class RoundNamesTests
{
    [Theory]
    [InlineData("2026 ITM Taupō Super 440", "ITM Taupō Super 440")]                 // the sponsor is kept
    [InlineData("2026 Bathurst 1000", "Bathurst 1000")]
    [InlineData("2026 AirTouch 500 at The Bend", "AirTouch 500 at The Bend")]
    [InlineData("2026 DUNLOP Sydney 500", "DUNLOP Sydney 500")]                     // the source's casing is kept
    [InlineData("2026 Sandown 500 presented by Penrite", "Sandown 500 presented by Penrite")]
    [InlineData(" 2026 bp Adelaide Grand Final ", "bp Adelaide Grand Final")]       // surrounding whitespace
    [InlineData("Melbourne SuperSprint", "Melbourne SuperSprint")]                  // no year
    [InlineData("2026 1000 km", "1000 km")]                                         // only one leading year is removed
    [InlineData("2026", "2026")]                                                    // nothing after the year
    public void Derive(string title, string expected) => Assert.Equal(expected, RoundNames.Derive(title));

    [Theory]
    [InlineData("2026-taupo", "taupo")]
    [InlineData("2027-bathurst-1000", "bathurst-1000")]
    [InlineData("melbourne", "melbourne")]
    public void SlugKey(string slug, string expected) => Assert.Equal(expected, RoundNames.SlugKey(slug));
}

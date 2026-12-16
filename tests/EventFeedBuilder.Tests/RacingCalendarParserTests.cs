namespace EventFeedBuilder.Tests;

public class RacingCalendarParserTests
{
    private static string Fixture(string name) => Fixtures.Read(Path.Combine("racingcalendar", name));

    private static string Row(string dates, string slug = "sandown-raceway", string circuit = "Sandown Raceway", string country = "Australia", string eventName = "Penrite Sandown 500") => $"""
        <table class="rc-table margin-centre">
        <tr>
        <td class='rc-table-date-td'><span class='no-wrap'>{dates}</span></td><td class='rc-table-flag-td'><img src='/images/flags/12.png' alt='Flag of {country}' class='rc-table-flag vertical-middle'>
            </td>
            <td><a class='link' href='/circuit/{slug}' class='hover-box-link' data-id='1' data-type='circuit'>{circuit}</a><div class='hoverbox'><img src='/images/preloader.gif'></div>, {country}<br>
            <span class='eventname'>
                {eventName}
            </span>
        </td><td></td>
        </tr>
        </table>
        """;

    [Fact]
    public void Reads_every_2027_round_in_order()
    {
        var rounds = RacingCalendarParser.ParseSeason(Fixture("season-2027.html"), 2027);

        Assert.Equal(14, rounds.Count);
        Assert.Equal(
            new SeasonRound("sydney-motorsport-park", "Sydney Motorsport Park", "Australia", "Dunlop Sydney Super 440", new DateOnly(2027, 2, 26), new DateOnly(2027, 2, 28)),
            rounds[0]);
        var bathurst = Assert.Single(rounds, r => r.CircuitSlug == "mount-panorama-motor-racing-circuit-bathurst");
        Assert.Contains("Bathurst 1000", bathurst.EventName);
        Assert.Equal((new DateOnly(2027, 10, 7), new DateOnly(2027, 10, 10)), (bathurst.StartDate, bathurst.EndDate));
        Assert.Equal("adelaide-street-circuit", rounds[^1].CircuitSlug);
        Assert.Equal(rounds.OrderBy(r => r.StartDate), rounds);
    }

    [Fact]
    public void A_season_with_no_rounds_yet_is_empty()
    {
        Assert.Empty(RacingCalendarParser.ParseSeason(Fixture("season-2028.html"), 2028));
    }

    [Theory]
    [InlineData("31 Jul–2 Aug", 2026, 7, 31, 2026, 8, 2)]
    [InlineData("5 Mar", 2026, 3, 5, 2026, 3, 5)]
    [InlineData("30 Dec–2 Jan", 2026, 12, 30, 2027, 1, 2)]
    [InlineData("8-11 Oct", 2026, 10, 8, 2026, 10, 11)]
    public void Reads_each_date_range_form(string dates, int y1, int m1, int d1, int y2, int m2, int d2)
    {
        var round = Assert.Single(RacingCalendarParser.ParseSeason(Row(dates), 2026));

        Assert.Equal((new DateOnly(y1, m1, d1), new DateOnly(y2, m2, d2)), (round.StartDate, round.EndDate));
    }

    [Fact]
    public void Decodes_html_entities_in_names()
    {
        var round = Assert.Single(RacingCalendarParser.ParseSeason(Row("1–3 May", circuit: "Lakeside &amp; Park", eventName: "Smith&#039;s 300"), 2026));

        Assert.Equal(("Lakeside & Park", "Smith's 300"), (round.CircuitName, round.EventName));
    }

    [Fact]
    public void Collapses_line_breaks_and_control_characters_in_scraped_text()
    {
        // The site is community-edited; a line break could otherwise start a workflow command in the job log.
        var round = Assert.Single(RacingCalendarParser.ParseSeason(Row("1–3 May", circuit: "Sandown\r\n::warning::x", eventName: "Sandown\n::add-mask::\u0007500"), 2026));

        Assert.Equal(("Sandown ::warning::x", "Sandown ::add-mask:: 500"), (round.CircuitName, round.EventName));
    }

    [Theory]
    [InlineData("sandown\n::warning::x")]
    [InlineData("sandown-raceway\n")]
    [InlineData("Sandown-Raceway")]
    [InlineData("../sandown")]
    public void Rejects_a_circuit_slug_that_is_not_plain_lowercase_words(string slug)
    {
        Assert.Throws<FormatException>(() => RacingCalendarParser.ParseSeason(Row("1–3 May", slug: slug), 2026));
    }

    [Fact]
    public void Quotes_unreadable_dates_on_one_line()
    {
        var ex = Assert.Throws<FormatException>(() => RacingCalendarParser.ParseSeason(Row("1 May\n::error::x"), 2026));

        Assert.DoesNotContain('\n', ex.Message);
    }

    [Theory]
    [InlineData("TBA")]
    [InlineData("31 Foo")]
    [InlineData("30–31 Feb")]
    public void Rejects_dates_it_cannot_read(string dates)
    {
        Assert.Throws<FormatException>(() => RacingCalendarParser.ParseSeason(Row(dates), 2026));
    }

    [Fact]
    public void Rejects_a_page_with_neither_rounds_nor_the_empty_season_message()
    {
        Assert.Throws<FormatException>(() => RacingCalendarParser.ParseSeason("<html><body>Something else</body></html>", 2027));
    }

    [Fact]
    public void Rejects_a_round_whose_layout_it_does_not_recognise()
    {
        var html = Row("1–3 May").Replace("class='eventname'", "class='title'");

        Assert.Throws<FormatException>(() => RacingCalendarParser.ParseSeason(html, 2026));
    }

    [Fact]
    public void Reads_an_australian_circuit()
    {
        var circuit = RacingCalendarParser.ParseCircuit(Fixture("circuit-hidden-valley-raceway.html"));

        Assert.Equal(new CircuitInfo("Darwin, Northern Territory", "Australia", -12.4459926, 130.9090949), circuit);
    }

    [Fact]
    public void Reads_a_new_zealand_circuit()
    {
        var circuit = RacingCalendarParser.ParseCircuit(Fixture("circuit-taupo-international-motorsport-park.html"));

        Assert.Equal(new CircuitInfo("Taupo, Waikato", "New Zealand", -38.66152, 176.149442), circuit);
    }

    [Fact]
    public void Rejects_a_circuit_page_without_coordinates()
    {
        var html = Fixture("circuit-hidden-valley-raceway.html").Replace("Latitude", "Height");

        Assert.Throws<FormatException>(() => RacingCalendarParser.ParseCircuit(html));
    }
}

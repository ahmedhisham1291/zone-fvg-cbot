namespace ZoneFvg.Core.Tests;

/// <summary>
/// Hand-written Forex Factory weekly exports for tests that need a week the owner's real sample
/// does not hold (EXE-036). The text has the structure of the real export
/// (<c>TestData/News/forexfactory-thisweek.json</c>): a JSON array of objects with the string
/// fields title, country, date (ISO 8601 with the New York offset), impact, forecast and previous.
/// No network and no clock: every event is given by the test.
/// </summary>
public static class ForexFactoryDocument
{
    /// <summary>One event of a document: the title, the currency code, the date as the export writes it and the impact.</summary>
    public sealed record Line(string Title, string Country, string Date, string Impact);

    /// <summary>A high-impact event.</summary>
    public static Line High(string title, string country, string date)
    {
        return new Line(title, country, date, "High");
    }

    /// <summary>A low-impact event.</summary>
    public static Line Low(string title, string country, string date)
    {
        return new Line(title, country, date, "Low");
    }

    /// <summary>The document with the events in the given order.</summary>
    public static string Of(params Line[] events)
    {
        return "[\n" + string.Join(",\n", events.Select(Text)) + "\n]";
    }

    private static string Text(Line line)
    {
        return "  {\n    \"title\": \"" + line.Title + "\",\n    \"country\": \"" + line.Country + "\",\n    \"date\": \"" + line.Date
            + "\",\n    \"impact\": \"" + line.Impact + "\",\n    \"forecast\": \"\",\n    \"previous\": \"\"\n  }";
    }
}

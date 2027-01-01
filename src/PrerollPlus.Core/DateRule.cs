using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrerollPlus.Core;

/// <summary>A day of any year, written as "12-24".</summary>
[JsonConverter(typeof(Converter))]
public readonly record struct MonthDay(int Month, int Day)
{
    /// <summary>The day in the given year; 29 February is the 28th in a short year.</summary>
    public DateOnly In(int year) => new(year, Month, Math.Min(Day, DateTime.DaysInMonth(year, Month)));

    private sealed class Converter : JsonConverter<MonthDay>
    {
        public override MonthDay Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;

            // Any leap year, so that 02-29 is accepted.
            return DateOnly.TryParseExact($"2000-{text}", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                ? new(day.Month, day.Day)
                : throw new JsonException("A day is written as month and day, for example \"12-24\".");
        }

        public override void Write(Utf8JsonWriter writer, MonthDay value, JsonSerializerOptions options) =>
            writer.WriteStringValue($"{value.Month:00}-{value.Day:00}");
    }
}

/// <summary>A period from the first to the last day, both included.</summary>
public readonly record struct Period(DateOnly From, DateOnly To)
{
    public bool Includes(DateOnly day) => day >= From && day <= To;
}

/// <summary>Days that return every year: either from and to, or relative to Easter.</summary>
public sealed record DateRule : IJsonOnDeserialized
{
    private const int MaxEasterDays = 60;

    public MonthDay? From { get; init; }

    public MonthDay? To { get; init; }

    /// <summary>First and last day relative to Easter Sunday, for example -14 and 1.</summary>
    public IReadOnlyList<int>? Easter { get; init; }

    public static DateRule Yearly(MonthDay from, MonthDay to) => new() { From = from, To = to };

    public static DateRule AroundEaster(int first, int last) => new() { Easter = [first, last] };

    public static DateOnly EasterSunday(int year)
    {
        // Gregorian computus
        int a = year % 19, b = year / 100, c = year % 100;
        int d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = ((19 * a) + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4, l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        int m = (a + (11 * h) + (22 * l)) / 451, n = h + l - (7 * m) + 114;
        return new DateOnly(year, n / 31, (n % 31) + 1);
    }

    /// <summary>The periods that touch the year, in full. Across New Year there are two.</summary>
    public IEnumerable<Period> PeriodsIn(int year)
    {
        if (Easter is [var first, var last])
        {
            var sunday = EasterSunday(year);
            return [new(sunday.AddDays(first), sunday.AddDays(last))];
        }

        var from = From!.Value;
        var to = To!.Value;
        return (from.Month, from.Day).CompareTo((to.Month, to.Day)) <= 0
            ? [new(from.In(year), to.In(year))]
            : [new(from.In(year - 1), to.In(year)), new(from.In(year), to.In(year + 1))];
    }

    public bool Includes(DateOnly day) => PeriodsIn(day.Year).Any(p => p.Includes(day));

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (Easter is null ? From is null || To is null : From is not null || To is not null)
        {
            throw new JsonException("Dates need either \"from\" and \"to\", or \"easter\".");
        }

        if (Easter is not null && (Easter is not [var first, var last] || first > last || first < -MaxEasterDays || last > MaxEasterDays))
        {
            throw new JsonException($"\"easter\" needs the first and the last day relative to Easter Sunday, from -{MaxEasterDays} to {MaxEasterDays}, for example [-14, 1].");
        }
    }
}

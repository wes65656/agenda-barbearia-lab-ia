using System.Globalization;

namespace AgendaBarbearia.Agenda.Application;

public static class AgendaLocalTime
{
    private const string LocalFormat = "yyyy-MM-dd'T'HH:mm";

    internal static bool TryParse(string? value, out DateTime localTime) =>
        DateTime.TryParseExact(value, LocalFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out localTime);

    public static string Format(DateTime localTime) =>
        localTime.ToString(LocalFormat, CultureInfo.InvariantCulture);
}

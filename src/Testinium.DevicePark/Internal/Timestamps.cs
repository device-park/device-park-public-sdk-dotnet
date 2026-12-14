using System;
using System.Globalization;

namespace Testinium.DevicePark.Internal;

internal static class Timestamps
{
    internal static string Iso8601(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);

    internal static string Iso8601(DateTime value) =>
        Iso8601(new DateTimeOffset(value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime()));
}

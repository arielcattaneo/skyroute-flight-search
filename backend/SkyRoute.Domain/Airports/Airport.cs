namespace SkyRoute.Domain.Airports;

/// <summary>
/// An airport that flights depart from or arrive at, with the country that
/// decides whether a route is domestic and the time zone that local times are
/// shown in.
/// </summary>
public sealed class Airport
{
    /// <summary>Creates an airport and resolves its time zone.</summary>
    /// <param name="code">IATA code, three uppercase letters, for example "EZE".</param>
    /// <param name="name">Name of the airport.</param>
    /// <param name="city">City the airport serves.</param>
    /// <param name="countryCode">ISO 3166-1 alpha-2 country code, for example "AR".</param>
    /// <param name="countryName">Country name, for display.</param>
    /// <param name="timeZoneId">IANA time zone id, for example "America/Argentina/Buenos_Aires".</param>
    /// <param name="latitude">Latitude in decimal degrees, north positive.</param>
    /// <param name="longitude">Longitude in decimal degrees, east positive.</param>
    /// <exception cref="TimeZoneNotFoundException">The operating system does not know the time zone.</exception>
    public Airport(
        string code,
        string name,
        string city,
        string countryCode,
        string countryName,
        string timeZoneId,
        double latitude,
        double longitude)
    {
        if (code.Length != 3 || !code.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException("An airport code is three uppercase letters.", nameof(code));
        }

        if (countryCode.Length != 2 || !countryCode.All(char.IsAsciiLetterUpper))
        {
            throw new ArgumentException("A country code is two uppercase letters.", nameof(countryCode));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(Math.Abs(latitude), 90, nameof(latitude));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Math.Abs(longitude), 180, nameof(longitude));

        Code = code;
        Name = name;
        City = city;
        CountryCode = countryCode;
        CountryName = countryName;
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>IATA code, for example "EZE".</summary>
    public string Code { get; }

    /// <summary>Name of the airport.</summary>
    public string Name { get; }

    /// <summary>City the airport serves.</summary>
    public string City { get; }

    /// <summary>ISO 3166-1 alpha-2 country code, for example "AR".</summary>
    public string CountryCode { get; }

    /// <summary>Country name, for display.</summary>
    public string CountryName { get; }

    /// <summary>
    /// The airport's time zone. An IANA zone rather than a fixed UTC offset,
    /// because several airports change offset with daylight saving time.
    /// </summary>
    public TimeZoneInfo TimeZone { get; }

    /// <summary>Latitude in decimal degrees, north positive.</summary>
    public double Latitude { get; }

    /// <summary>Longitude in decimal degrees, east positive.</summary>
    public double Longitude { get; }

    /// <summary>The same instant, expressed with this airport's UTC offset at that instant.</summary>
    public DateTimeOffset ToLocalTime(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, TimeZone);

    /// <summary>The calendar date at this airport at the given instant.</summary>
    public DateOnly LocalDate(DateTimeOffset instant) => DateOnly.FromDateTime(ToLocalTime(instant).DateTime);

    /// <summary>
    /// The instant at which the clocks at this airport show <paramref name="date"/>
    /// and <paramref name="time"/>, with this airport's UTC offset.
    /// </summary>
    /// <remarks>
    /// Daylight saving time makes some local times special. A time the clocks
    /// skip when they move forward is read with the offset in force just before
    /// the jump, so it lands the same number of minutes after it (02:30 becomes
    /// 03:30). A time the clocks show twice when they move back resolves to the
    /// first of the two instants.
    /// </remarks>
    public DateTimeOffset AtLocalTime(DateOnly date, TimeOnly time)
    {
        var clock = date.ToDateTime(time, DateTimeKind.Unspecified);

        TimeSpan offset;
        if (TimeZone.IsInvalidTime(clock))
        {
            // The day before is certainly before the jump.
            offset = TimeZone.GetUtcOffset(clock.AddDays(-1));
        }
        else if (TimeZone.IsAmbiguousTime(clock))
        {
            // The larger offset gives the earlier instant.
            offset = TimeZone.GetAmbiguousTimeOffsets(clock).Max();
        }
        else
        {
            offset = TimeZone.GetUtcOffset(clock);
        }

        return ToLocalTime(new DateTimeOffset(clock, offset));
    }

    /// <inheritdoc />
    public override string ToString() => Code;
}

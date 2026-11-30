using Materials;

namespace Acoustics;

/// <summary>
/// The air sound travels through, as the speed of sound and what the air takes from each band by
/// the meter.
/// </summary>
/// <remarks>
/// <para>
/// The absorption is the pure-tone formula of ISO 9613-1, with the relaxation of oxygen and of
/// nitrogen, evaluated at the octave band's center. The speed is 20.05 times the square root of the
/// temperature in kelvin. The defaults are 20 degrees, 50 % humidity and one atmosphere.
/// </para>
/// <para>
/// The formula is held to the printed table of Harris (NASA CR-647, 1967) in the tests, where
/// the two agree within a ratio of 0.7 to 1.3 at 2, 4 and 8 kHz, which is the spread of the
/// measurements the table was fitted to.
/// </para>
/// </remarks>
public sealed class Air
{
    private const double ReferenceTemperature = 293.15;
    private const double TriplePoint = 273.16;
    private const double ReferencePressure = 101.325;
    private readonly float[] _decibelsPerMeter = new float[BandValues.Count];

    /// <summary>The air at a temperature, relative humidity and pressure.</summary>
    /// <param name="temperature">The temperature in degrees Celsius, above -50 and below
    /// 60.</param>
    /// <param name="humidity">The relative humidity in percent, above 0 and at most 100.</param>
    /// <param name="pressure">The pressure in kilopascals, above 0.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is outside its range.</exception>
    public Air(float temperature = 20f, float humidity = 50f, float pressure = 101.325f)
    {
        if (!(temperature > -50f && temperature < 60f))
            throw new ArgumentOutOfRangeException(
                nameof(temperature), temperature,
                "The temperature must lie between -50 and 60 degrees.");
        if (!(humidity > 0f && humidity <= 100f))
            throw new ArgumentOutOfRangeException(
                nameof(humidity), humidity,
                "The humidity must lie above 0 and at most 100 percent.");
        if (!(pressure > 0f && float.IsFinite(pressure)))
            throw new ArgumentOutOfRangeException(
                nameof(pressure), pressure, "The pressure must be above 0 kilopascals.");

        Temperature = temperature;
        Humidity = humidity;
        Pressure = pressure;
        SpeedOfSound = 20.05f * MathF.Sqrt(temperature + 273.15f);
        for (var band = 0; band < _decibelsPerMeter.Length; band++)
            _decibelsPerMeter[band] = (float)AbsorptionAt(BandValues.Frequencies[band]);
    }

    /// <summary>The temperature in degrees Celsius.</summary>
    public float Temperature { get; }

    /// <summary>The relative humidity in percent.</summary>
    public float Humidity { get; }

    /// <summary>The pressure in kilopascals.</summary>
    public float Pressure { get; }

    /// <summary>The speed of sound in meters a second.</summary>
    public float SpeedOfSound { get; }

    /// <summary>The absorption of each octave band in decibels a meter.</summary>
    public BandValues Absorption => new(_decibelsPerMeter);

    /// <summary>The absorption of a pure tone in decibels a meter.</summary>
    /// <param name="frequency">The frequency in hertz.</param>
    public double AbsorptionAt(double frequency)
    {
        var t = Temperature + 273.15;
        var p = Pressure / ReferencePressure;
        var saturation = Math.Pow(10.0, -6.8346 * Math.Pow(TriplePoint / t, 1.261) + 4.6151);
        var h = Humidity * saturation / p;
        var oxygen = p * (24.0 + 4.04e4 * h * (0.02 + h) / (0.391 + h));
        var cube = Math.Pow(t / ReferenceTemperature, -1.0 / 3.0);
        var nitrogen = p * Math.Pow(t / ReferenceTemperature, -0.5)
            * (9.0 + 280.0 * h * Math.Exp(-4.170 * (cube - 1.0)));
        var f2 = frequency * frequency;
        var classical = 1.84e-11 / p * Math.Sqrt(t / ReferenceTemperature);
        var relaxation = Math.Pow(t / ReferenceTemperature, -2.5)
            * (0.01275 * Math.Exp(-2239.1 / t) / (oxygen + f2 / oxygen)
               + 0.1068 * Math.Exp(-3352.0 / t) / (nitrogen + f2 / nitrogen));
        return 8.686 * f2 * (classical + relaxation);
    }

    /// <summary>The amplitude factor by band over a distance, 1 at none and less beyond.</summary>
    /// <param name="distance">The distance in meters.</param>
    public BandValues Attenuation(float distance)
    {
        var factor = new float[BandValues.Count];
        for (var band = 0; band < factor.Length; band++)
            factor[band] = MathF.Pow(10f, -_decibelsPerMeter[band] * MathF.Max(0f, distance) / 20f);
        return new BandValues(factor);
    }
}

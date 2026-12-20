namespace Ascenso.Plataforma.Domain.Calendario.Servicios;

/// <summary>
/// Resuelve la fecha local institucional en zona horaria America/Caracas (UTC-4, sin horario de verano).
/// </summary>
public static class RelojCalendarioInstitucional
{
    private static readonly TimeZoneInfo _zonaCaracas = ResolverZonaHorariaCaracas();

    public static DateOnly ObtenerFechaLocalCaracas(DateTimeOffset instanteUtc)
    {
        var instanteNormalizado = instanteUtc.ToUniversalTime();
        var local = TimeZoneInfo.ConvertTime(instanteNormalizado, _zonaCaracas);
        return DateOnly.FromDateTime(local.DateTime);
    }

    private static TimeZoneInfo ResolverZonaHorariaCaracas()
    {
        string[] identificadores = ["America/Caracas", "Venezuela Standard Time"];

        foreach (var id in identificadores)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            "America/Caracas",
            TimeSpan.FromHours(-4),
            "Venezuela Standard Time",
            "Venezuela Standard Time");
    }
}

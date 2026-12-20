using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Configuración del proceso periódico nativo que vence subsanaciones documentales expiradas.
/// </summary>
public sealed class OpcionesSubsanacionDocumentos
{
    public const string Seccion = "SubsanacionDocumentos";

    public bool JobHabilitado { get; init; } = true;

    public int IntervaloSegundos { get; init; } = 300;

    public static OpcionesSubsanacionDocumentos Leer(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var seccion = configuration.GetSection(Seccion);
        var habilitado = !bool.TryParse(seccion["JobHabilitado"], out var parsed) || parsed;
        var intervalo = int.TryParse(seccion["IntervaloSegundos"], out var segs) && segs >= 5
            ? segs
            : 300;

        return new OpcionesSubsanacionDocumentos
        {
            JobHabilitado = habilitado,
            IntervaloSegundos = intervalo
        };
    }
}

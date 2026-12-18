using Ascenso.Plataforma.Domain.Mensajeria.Agregados;

namespace Ascenso.Plataforma.Application.Mensajeria.Opciones;

/// <summary>
/// Parámetros operativos del módulo de mensajería de consultas (RF-32).
/// </summary>
public sealed class OpcionesMensajeriaConsultas
{
    public const string SeccionConfiguracion = "MensajeriaConsultas";
    public const int LongitudMinimaPermitida = 100;
    public const int LongitudMaximaPermitida = 4000;

    public int LongitudMaximaMensaje { get; init; } = Consulta.LongitudMaximaMensajePorDefecto;

    public int LimiteMensajesPorDefecto { get; init; } = 100;

    public int LimiteMaximoMensajes { get; init; } = 200;

    public void Validar()
    {
        if (LongitudMaximaMensaje is < LongitudMinimaPermitida or > LongitudMaximaPermitida)
        {
            throw new ArgumentOutOfRangeException(
                nameof(LongitudMaximaMensaje),
                $"La longitud máxima del mensaje debe estar entre {LongitudMinimaPermitida} y {LongitudMaximaPermitida} caracteres.");
        }

        if (LimiteMensajesPorDefecto <= 0 || LimiteMaximoMensajes < LimiteMensajesPorDefecto)
        {
            throw new ArgumentOutOfRangeException(
                nameof(LimiteMensajesPorDefecto),
                "Los límites de paginación de mensajes no son válidos.");
        }
    }
}

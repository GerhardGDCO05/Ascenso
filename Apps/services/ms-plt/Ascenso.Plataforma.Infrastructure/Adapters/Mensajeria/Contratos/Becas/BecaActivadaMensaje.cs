using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>
/// Nombres exactos de cola, exchange RabbitMQ y URN de <c>MS-BEC</c> para asignación automática de rol <c>BECARIO</c>.
/// </summary>
public static class RutasMensajeriaEventosBecasIdentidad
{
    public const string ColaAsignacionRolBecario = "ms-plt.asignacion-rol-becario";
    public const string ExchangeBecaActivada = "Ascenso.Becas:BecaActivada";
    public const string UrnBecaActivada =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:BecaActivada]]";
}

/// <summary>Copia local retrocompatible de <c>EventoIntegracion&lt;BecaActivada&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaEventosBecasIdentidad.UrnBecaActivada)]
public sealed record class BecaActivadaMensaje : SobreEventoBecas<BecaActivadaPayload>;

/// <summary>
/// Payload de <c>BecaActivada</c>; <c>postulanteEstudianteId</c> es opcional para compatibilidad con mensajes previos.
/// </summary>
public sealed record BecaActivadaPayload(
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("ofertaId")] Guid OfertaId,
    [property: JsonPropertyName("postulacionId")] Guid PostulacionId,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("estadoBeca")] string EstadoBeca,
    [property: JsonPropertyName("postulanteEstudianteId")] Guid? PostulanteEstudianteId = null);

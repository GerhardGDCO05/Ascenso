using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>
/// Cola, intercambios y URNs de <c>MS-BEC</c> que alimentan las notificaciones de hitos del becario
/// (RF-29 / HU-29A) y la apertura y cierre de sus plazos vigilados (RF-30 / HU-30A).
/// </summary>
public static class RutasMensajeriaHitosBecario
{
    public const string ColaHitosBecario = "ms-plt.hitos-becario";

    public const string ExchangeHechoHistorialBecario = "Ascenso.Becas:HechoHistorialBecario";
    public const string ExchangeOfertaBecaEmitida = "Ascenso.Becas:OfertaBecaEmitida";
    public const string ExchangeDesembolsoConfirmado = "Ascenso.Becas:DesembolsoConfirmadoConOTP";
    public const string ExchangeDesembolsoFallido = "Ascenso.Becas:DesembolsoFallido";
    public const string ExchangeRenovacionBecaSolicitada = "Ascenso.Becas:RenovacionBecaSolicitada";

    private const string Prefijo = "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:";

    public const string UrnHechoHistorialBecario = Prefijo + "HechoHistorialBecario]]";
    public const string UrnOfertaBecaEmitida = Prefijo + "OfertaBecaEmitida]]";
    public const string UrnDesembolsoConfirmado = Prefijo + "DesembolsoConfirmadoConOTP]]";
    public const string UrnDesembolsoFallido = Prefijo + "DesembolsoFallido]]";
    public const string UrnRenovacionBecaSolicitada = Prefijo + "RenovacionBecaSolicitada]]";

    public static readonly IReadOnlyList<string> Exchanges =
    [
        ExchangeHechoHistorialBecario,
        ExchangeOfertaBecaEmitida,
        ExchangeDesembolsoConfirmado,
        ExchangeDesembolsoFallido,
        ExchangeRenovacionBecaSolicitada
    ];
}

/// <summary>Copia local de <c>EventoIntegracion&lt;HechoHistorialBecario&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaHitosBecario.UrnHechoHistorialBecario)]
public sealed record class HechoHistorialBecarioMensaje : SobreEventoBecas<HechoHistorialBecarioPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;OfertaBecaEmitida&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaHitosBecario.UrnOfertaBecaEmitida)]
public sealed record class OfertaBecaEmitidaMensaje : SobreEventoBecas<OfertaBecaEmitidaPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;DesembolsoConfirmadoConOTP&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaHitosBecario.UrnDesembolsoConfirmado)]
public sealed record class DesembolsoConfirmadoMensaje : SobreEventoBecas<DesembolsoPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;DesembolsoFallido&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaHitosBecario.UrnDesembolsoFallido)]
public sealed record class DesembolsoFallidoMensaje : SobreEventoBecas<DesembolsoPayload>;

/// <summary>Copia local de <c>EventoIntegracion&lt;RenovacionBecaSolicitada&gt;</c> publicado por <c>MS-BEC</c>.</summary>
[MessageUrn(RutasMensajeriaHitosBecario.UrnRenovacionBecaSolicitada)]
public sealed record class RenovacionBecaSolicitadaMensaje : SobreEventoBecas<RenovacionBecaSolicitadaPayload>;

/// <summary>Campos de <c>HechoHistorialBecario</c> que usa MS-PLT; el resto del contrato se ignora.</summary>
public sealed record HechoHistorialBecarioPayload(
    [property: JsonPropertyName("postulanteEstudianteId")] Guid PostulanteEstudianteId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("tipoEntidad")] string TipoEntidad,
    [property: JsonPropertyName("entidadReferenciaId")] Guid EntidadReferenciaId,
    [property: JsonPropertyName("estadoAnterior")] string? EstadoAnterior,
    [property: JsonPropertyName("estadoNuevo")] string EstadoNuevo);

public sealed record OfertaBecaEmitidaPayload(
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("ofertaId")] Guid OfertaId,
    [property: JsonPropertyName("postulacionId")] Guid PostulacionId,
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("fechaVencimientoAceptacion")] DateTimeOffset FechaVencimientoAceptacion);

public sealed record DesembolsoPayload(
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("calendarioId")] Guid CalendarioId,
    [property: JsonPropertyName("desembolsoId")] Guid DesembolsoId);

public sealed record RenovacionBecaSolicitadaPayload(
    [property: JsonPropertyName("solicitudRenovacionId")] Guid SolicitudRenovacionId,
    [property: JsonPropertyName("becaId")] Guid BecaId);

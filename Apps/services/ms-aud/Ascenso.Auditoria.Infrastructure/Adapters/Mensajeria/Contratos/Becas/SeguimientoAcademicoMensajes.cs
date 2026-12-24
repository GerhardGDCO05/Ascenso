using System.Text.Json.Serialization;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria.Contratos.Becas;

/// <summary>Copia local de <c>EventoIntegracion&lt;ReporteAcademicoEntregado&gt;</c> de MS-BEC.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class ReporteAcademicoEntregadoMensaje : SobrePausaBeca<ReporteAcademicoEntregadoPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ReporteAcademicoEntregado]]";
}

/// <summary>Copia local de <c>EventoIntegracion&lt;EvaluacionPermanenciaRegistrada&gt;</c> de MS-BEC.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class EvaluacionPermanenciaRegistradaMensaje : SobrePausaBeca<EvaluacionPermanenciaRegistradaPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:EvaluacionPermanenciaRegistrada]]";
}

/// <summary>Copia local de <c>EventoIntegracion&lt;ConsecuenciaPermanenciaAplicada&gt;</c> de MS-BEC.</summary>
[MessageUrn(TipoMensaje)]
public sealed record class ConsecuenciaPermanenciaAplicadaMensaje : SobrePausaBeca<ConsecuenciaPermanenciaAplicadaPayload>
{
    public const string TipoMensaje =
        "Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ConsecuenciaPermanenciaAplicada]]";
}

/// <summary>Entrega del reporte del periodo, sin datos académicos personales.</summary>
public sealed record ReporteAcademicoEntregadoPayload(
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("periodoAcademicoId")] Guid PeriodoAcademicoId,
    [property: JsonPropertyName("fechaLimitePeriodo")] DateOnly FechaLimitePeriodo,
    [property: JsonPropertyName("entregaTardia")] bool EntregaTardia);

/// <summary>Resultado de permanencia sin calificaciones ni identidad personal.</summary>
public sealed record EvaluacionPermanenciaRegistradaPayload(
    [property: JsonPropertyName("evaluacionPermanenciaId")] Guid EvaluacionPermanenciaId,
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("cumpleCondiciones")] bool CumpleCondiciones,
    [property: JsonPropertyName("consecuenciaRecomendada")] string? ConsecuenciaRecomendada);

/// <summary>Consecuencia ejecutada sobre una evaluación confirmada.</summary>
public sealed record ConsecuenciaPermanenciaAplicadaPayload(
    [property: JsonPropertyName("evaluacionPermanenciaId")] Guid EvaluacionPermanenciaId,
    [property: JsonPropertyName("reporteAcademicoId")] Guid ReporteAcademicoId,
    [property: JsonPropertyName("becaId")] Guid BecaId,
    [property: JsonPropertyName("consecuenciaAplicada")] string ConsecuenciaAplicada);

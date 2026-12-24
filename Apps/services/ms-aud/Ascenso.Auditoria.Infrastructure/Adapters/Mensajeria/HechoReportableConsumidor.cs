using Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Reportes.Enums;
using Ascenso.Contratos.Auditoria;
using MassTransit;

namespace Ascenso.Auditoria.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Proyecta cada <see cref="HechoReportable"/> en la reportería institucional (RF-34).
/// El <c>eventId</c> del sobre evita contar dos veces un hecho reenviado.
/// </summary>
public sealed class HechoReportableConsumidor : IConsumer<EventoIntegracion<HechoReportable>>
{
    private readonly RegistrarHechoReporteCommandHandler _handler;

    public HechoReportableConsumidor(RegistrarHechoReporteCommandHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<HechoReportable>> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var evento = context.Message;
        var hecho = evento.Payload
            ?? throw new HechoReporteInvalidoException("payload", "es obligatorio");

        if (!CodigoTipoHechoReporte.TryDesdeCodigo(hecho.TipoHecho, out var tipo))
        {
            throw new HechoReporteInvalidoException("tipoHecho", $"'{hecho.TipoHecho}' no es un tipo de hecho válido");
        }

        await _handler.HandleAsync(
            new RegistrarHechoReporteCommand(
                evento.EventId,
                evento.CorrelationId,
                evento.Producer,
                tipo,
                evento.OccurredAt,
                hecho.ProgramaBecaId,
                hecho.PeriodoAcademicoId,
                hecho.UniversidadAliadaId,
                hecho.CarreraId,
                hecho.PostulanteEstudianteId,
                hecho.BecaId,
                hecho.Monto,
                hecho.Moneda,
                hecho.DonanteId,
                hecho.RangoIngresoFamiliar,
                hecho.PromedioAcademico),
            context.CancellationToken);
    }
}

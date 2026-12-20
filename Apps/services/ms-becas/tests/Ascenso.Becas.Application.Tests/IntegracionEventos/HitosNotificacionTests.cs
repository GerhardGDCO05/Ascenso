using System.Text.Json;
using Ascenso.Becas.Application.IntegracionEventos;
using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Pausas.Eventos;
using Ascenso.Becas.Domain.Renovacion.Eventos;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;

namespace Ascenso.Becas.Application.Tests.IntegracionEventos;

public sealed class HitosNotificacionTests
{
    private static readonly JsonSerializerOptions _opcionesJson =
        new(JsonSerializerDefaults.Web);

    [Fact]
    public void CadaHitoLlevaIdentidadCorrelacionYAccionControlada()
    {
        var beca = Guid.CreateVersion7();
        var recurso = Guid.CreateVersion7();
        var programa = Guid.CreateVersion7();
        var periodo = Guid.CreateVersion7();
        var correlacion = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var limite = new DateOnly(2026, 12, 20);

        (IDomainEvent Evento, string Accion)[] hitos =
        [
            (new OfertaBecaEmitidaEvento(beca, recurso, recurso, programa,
                periodo, fecha.AddDays(15), correlacion, fecha), "RESPONDER_OFERTA"),
            (new BecaActivadaEvento(beca, recurso, recurso, programa,
                periodo, correlacion, fecha), "NINGUNA"),
            (new CompromisoBecarioCargadoEvento(beca, recurso, 1,
                correlacion, fecha), "ESPERAR_REVISION"),
            (new CompromisoBecarioAprobadoEvento(beca, recurso,
                correlacion, fecha), "NINGUNA"),
            (new CompromisoBecarioRechazadoEvento(beca, recurso,
                correlacion, fecha), "CORREGIR_COMPROMISO"),
            (new DesembolsoConfirmadoConOtpEvento(beca, recurso, recurso,
                correlacion, fecha), "NINGUNA"),
            (new DesembolsosBecaSuspendidosEvento(beca, recurso, programa,
                periodo, 100m, correlacion, fecha),
                "CONSULTAR_REQUISITOS_REANUDACION"),
            (new DesembolsosBecaReanudadosEvento(beca, recurso, programa,
                periodo, 100m, correlacion, fecha), "NINGUNA"),
            (new ReporteAcademicoEntregadoEvento(recurso, beca, periodo,
                limite, false, correlacion, fecha), "NINGUNA"),
            (new RenovacionBecaSolicitadaEvento(recurso, beca, periodo,
                recurso, correlacion, fecha), "ESPERAR_EVALUACION"),
            (new RenovacionBecaAprobadaEvento(recurso, beca, recurso,
                beca, periodo, recurso, correlacion, fecha), "NINGUNA"),
            (new BecaActivadaNuevoPeriodoEvento(recurso, beca, beca,
                periodo, correlacion, fecha),
                "REVISAR_CONDICIONES_NUEVO_PERIODO"),
            (new PausaBecaSolicitadaEvento(recurso, beca, TipoPausa.Pausa, 1,
                limite, limite.AddMonths(1), correlacion, fecha),
                "ESPERAR_EVALUACION"),
            (new PausaBecaAprobadaEvento(recurso, beca, recurso,
                limite, correlacion, fecha),
                "CUMPLIR_REQUISITOS_REACTIVACION"),
            (new BecaReactivadaTrasPausaEvento(recurso, beca, recurso,
                recurso, recurso, correlacion, fecha), "NINGUNA")
        ];

        foreach (var (evento, accion) in hitos)
        {
            var mensaje = MapeadorEventosIntegracion.Mapear(evento);
            var json = JsonSerializer.Serialize(mensaje, _opcionesJson);
            var reintento = JsonSerializer.Serialize(
                MapeadorEventosIntegracion.Mapear(evento), _opcionesJson);
            using var documento = JsonDocument.Parse(json);
            var sobre = documento.RootElement;

            Assert.Equal(json, reintento);
            Assert.Equal(evento.EventId, sobre.GetProperty("eventId").GetGuid());
            Assert.Equal(correlacion, sobre.GetProperty("correlationId").GetGuid());
            Assert.Equal(accion, sobre.GetProperty("accionEsperada").GetString());
            Assert.Equal("ms-bec", sobre.GetProperty("producer").GetString());
            Assert.DoesNotContain("correo", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("cuentaBancaria", json,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}

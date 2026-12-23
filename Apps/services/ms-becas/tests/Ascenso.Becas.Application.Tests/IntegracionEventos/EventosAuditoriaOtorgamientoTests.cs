using System.Text.Json;
using Ascenso.Becas.Application.Comun;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Comandos.AceptarOfertaBeca;
using Ascenso.Becas.Application.Otorgamiento.Comandos.AnularOfertaBeca;
using Ascenso.Becas.Application.Otorgamiento.Comandos.EmitirOfertaBeca;
using Ascenso.Becas.Application.Otorgamiento.Comandos.ExpirarOfertaBeca;
using Ascenso.Becas.Application.Otorgamiento.Comandos.RechazarOfertaBeca;
using Ascenso.Becas.Application.Tests.Otorgamiento;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Contratos.Auditoria;
using FluentAssertions;

namespace Ascenso.Becas.Application.Tests.IntegracionEventos;

public sealed class EventosAuditoriaOtorgamientoTests
{
    [Fact]
    public async Task Emision_DebePublicarDecisionAuditableOtorgamientoYConservarHistorial()
    {
        var escenario = new EscenarioOtorgamiento();
        escenario.Contexto.RolAutor = "COORDINADOR_PROGRAMA";
        escenario.Contexto.NombreAutor = "Ana Coordinadora";

        var resultado = await escenario.CrearEmitir().HandleAsync(
            new EmitirOfertaBecaCommand(escenario.PostulacionId));

        escenario.Outbox.Confirmados.Should().Contain(e => e is HistorialEstadoBecaRegistradoEvento);
        var decision = escenario.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<DecisionAuditable>>()
            .Should().ContainSingle().Subject;

        decision.Producer.Should().Be("ms-bec");
        decision.AggregateId.Should().Be(resultado.BecaId);
        decision.Payload.TipoAccion.Should().Be("OTORGAMIENTO");
        decision.Payload.EntidadAfectada.Should().Be("OfertaBeca");
        decision.Payload.IdEntidadAfectada.Should().Be(resultado.OfertaId);
        decision.Payload.EstadoAnterior.Should().BeNull();
        decision.Payload.EstadoNuevo.Should().Be("OTORGADA");
        decision.Payload.RolAutor.Should().Be("COORDINADOR_PROGRAMA");
        decision.Payload.NombreAutor.Should().Be("Ana Coordinadora");
        decision.Payload.MotivoJustificado.Should().NotBeNullOrWhiteSpace();
        decision.Payload.BecaId.Should().Be(resultado.BecaId);
        decision.Payload.ProgramaBecaId.Should().Be(escenario.ProgramaBecaId);
        decision.Payload.PostulanteEstudianteId.Should().Be(escenario.EstudianteId);
        decision.Payload.OperacionCriticaConOtp.Should().BeFalse();

        var json = JsonSerializer.Serialize(decision);
        json.Should().Contain("\"tipoAccion\":\"OTORGAMIENTO\"");
        json.Should().Contain("\"producer\":\"ms-bec\"");
    }

    [Fact]
    public async Task Aceptacion_DebePublicarDecisionActivacionYHechoReportableBecaActivada()
    {
        var escenario = new EscenarioOtorgamiento();
        escenario.Contexto.RolAutor = "POSTULANTE";
        escenario.Contexto.NombreAutor = "Luis Postulante";
        var beca = DatosAplicacion.CrearBecaConOferta(
            escenario.PostulacionId,
            escenario.ProgramaBecaId,
            escenario.PeriodoAcademicoId,
            escenario.EstudianteId);
        escenario.Repositorio.Becas.Add(beca);

        await escenario.CrearAceptar().HandleAsync(
            new AceptarOfertaBecaCommand(beca.Oferta!.Id));

        var decision = escenario.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<DecisionAuditable>>()
            .Should().ContainSingle().Subject;
        decision.Payload.TipoAccion.Should().Be("ACTIVACION");
        decision.Payload.EntidadAfectada.Should().Be("Beca");
        decision.Payload.IdEntidadAfectada.Should().Be(beca.Id);
        decision.Payload.EstadoAnterior.Should().Be("OTORGADA");
        decision.Payload.EstadoNuevo.Should().Be("ACTIVA");
        decision.Payload.RolAutor.Should().Be("POSTULANTE");
        decision.Payload.NombreAutor.Should().Be("Luis Postulante");

        var reportable = escenario.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<HechoReportable>>()
            .Should().ContainSingle().Subject;
        reportable.Producer.Should().Be("ms-bec");
        reportable.AggregateId.Should().Be(beca.Id);
        reportable.Payload.TipoHecho.Should().Be("BECA_ACTIVADA");
        reportable.Payload.ProgramaBecaId.Should().Be(escenario.ProgramaBecaId);
        reportable.Payload.PeriodoAcademicoId.Should().Be(escenario.PeriodoAcademicoId);
        reportable.Payload.BecaId.Should().Be(beca.Id);
        reportable.Payload.PostulanteEstudianteId.Should().Be(escenario.EstudianteId);
    }

    [Fact]
    public async Task RechazoYAnulacion_DebenPublicarDecisionAuditableCierreOferta()
    {
        var escenarioRechazo = new EscenarioOtorgamiento();
        var becaRechazo = DatosAplicacion.CrearBecaConOferta(
            escenarioRechazo.PostulacionId,
            escenarioRechazo.ProgramaBecaId,
            escenarioRechazo.PeriodoAcademicoId,
            escenarioRechazo.EstudianteId);
        escenarioRechazo.Repositorio.Becas.Add(becaRechazo);

        await escenarioRechazo.CrearRechazar().HandleAsync(
            new RechazarOfertaBecaCommand(becaRechazo.Oferta!.Id, "Acepté otra oportunidad"));

        var decisionRechazo = escenarioRechazo.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<DecisionAuditable>>()
            .Should().ContainSingle().Subject;
        decisionRechazo.Payload.TipoAccion.Should().Be("CIERRE_OFERTA");
        decisionRechazo.Payload.EstadoAnterior.Should().Be("OTORGADA");
        decisionRechazo.Payload.EstadoNuevo.Should().Be("REVOCADA");
        decisionRechazo.Payload.MotivoJustificado.Should().Be("Acepté otra oportunidad");

        var escenarioAnulacion = new EscenarioOtorgamiento();
        var becaAnulacion = DatosAplicacion.CrearBecaConOferta(
            escenarioAnulacion.PostulacionId,
            escenarioAnulacion.ProgramaBecaId,
            escenarioAnulacion.PeriodoAcademicoId,
            escenarioAnulacion.EstudianteId);
        escenarioAnulacion.Repositorio.Becas.Add(becaAnulacion);

        await escenarioAnulacion.CrearAnular().HandleAsync(
            new AnularOfertaBecaCommand(becaAnulacion.Oferta!.Id, "Error administrativo verificado en comité"));

        var decisionAnulacion = escenarioAnulacion.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<DecisionAuditable>>()
            .Should().ContainSingle().Subject;
        decisionAnulacion.Payload.TipoAccion.Should().Be("CIERRE_OFERTA");
        decisionAnulacion.Payload.MotivoJustificado.Should().Be("Error administrativo verificado en comité");
    }

    [Fact]
    public async Task ExpiracionSinHttpContext_DebePublicarCierreOfertaConIdentidadDeSistema()
    {
        var escenario = new EscenarioOtorgamiento();
        escenario.Contexto.UsuarioId = null;
        escenario.Contexto.RolAutor = null;
        escenario.Contexto.NombreAutor = null;

        var beca = DatosAplicacion.CrearBecaConOferta(
            escenario.PostulacionId,
            escenario.ProgramaBecaId,
            escenario.PeriodoAcademicoId,
            escenario.EstudianteId);
        escenario.Repositorio.Becas.Add(beca);
        escenario.Reloj.UtcNow = DatosAplicacion.FechaBase.AddDays(16);

        var expirada = await escenario.CrearExpirar().HandleAsync(
            new ExpirarOfertaBecaCommand(beca.Oferta!.Id));

        expirada.Should().BeTrue();
        var decision = escenario.Outbox.MensajesConfirmados
            .OfType<EventoIntegracion<DecisionAuditable>>()
            .Should().ContainSingle().Subject;

        decision.Payload.TipoAccion.Should().Be("CIERRE_OFERTA");
        decision.Payload.UsuarioAutorId.Should().Be(IdentidadSistema.UsuarioId);
        decision.Payload.RolAutor.Should().Be("SISTEMA");
        decision.Payload.NombreAutor.Should().Be("Sistema MS-BEC");
        decision.Payload.MotivoJustificado.Should().NotBeNullOrWhiteSpace();
        decision.Payload.EstadoAnterior.Should().Be("OTORGADA");
        decision.Payload.EstadoNuevo.Should().Be("REVOCADA");
    }

    [Fact]
    public async Task ConfirmarReservaExpirada_DebePropagar409SinPersistirBeca()
    {
        var escenario = new EscenarioOtorgamiento();
        escenario.Programas.ErrorConfirmar = new ReservaPresupuestoRechazadaException(
            "TRANSICION_ESTADO_RESERVA_INVALIDA",
            "La reserva expiró antes de confirmarse.",
            409);

        var accion = () => escenario.CrearEmitir().HandleAsync(
            new EmitirOfertaBecaCommand(escenario.PostulacionId));

        var excepcion = await accion.Should().ThrowAsync<ReservaPresupuestoRechazadaException>();
        excepcion.Which.Codigo.Should().Be("TRANSICION_ESTADO_RESERVA_INVALIDA");
        excepcion.Which.EstadoHttp.Should().Be(409);
        escenario.Repositorio.Becas.Should().BeEmpty();
        escenario.Outbox.Confirmados.Should().BeEmpty();
    }
}

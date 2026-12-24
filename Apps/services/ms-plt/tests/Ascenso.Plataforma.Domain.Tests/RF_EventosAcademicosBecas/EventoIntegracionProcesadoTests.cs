using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.RF_EventosAcademicosBecas;

// Idempotencia de negocio: entidad inmutable EventoIntegracionProcesado y clave de correlación.
public sealed class EventoIntegracionProcesadoTests
{
    // Idempotencia: Crear normaliza tipoEvento y clave de correlación y expone EventId = Id.
    [Fact]
    public void Crear_ConDatosValidos_ConstruyeEntidadInmutableNormalizada()
    {
        // Arrange
        var clave = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(
            EventosAcademicosMother.CorrelationIdDefecto,
            EventosAcademicosMother.BecaIdDefecto);

        // Act
        var evento = EventoIntegracionProcesado.Crear(
            EventosAcademicosMother.EventIdDefecto,
            " ConsecuenciaPermanenciaAplicada ",
            EventosAcademicosMother.CorrelationIdDefecto,
            EventosAcademicosMother.BecaIdDefecto,
            $" {clave} ",
            EventosAcademicosMother.FechaBaseUtc);

        // Assert
        evento.Id.Should().Be(EventosAcademicosMother.EventIdDefecto);
        evento.EventId.Should().Be(EventosAcademicosMother.EventIdDefecto);
        evento.TipoEvento.Should().Be("ConsecuenciaPermanenciaAplicada");
        evento.CorrelacionId.Should().Be(EventosAcademicosMother.CorrelationIdDefecto);
        evento.BecaId.Should().Be(EventosAcademicosMother.BecaIdDefecto);
        evento.ClaveDeduplicacionCorrelacion.Should().Be(clave);
        evento.UsuarioAutorId.Should().Be(UsuarioSistema.Id);
        evento.FechaCreacion.Should().Be(EventosAcademicosMother.FechaBaseUtc);
    }

    // Idempotencia: ConstruirClaveDeduplicacionCicloVidaBeca genera el formato canónico determinista.
    [Fact]
    public void ConstruirClaveDeduplicacionCicloVidaBeca_ConIdsValidos_RetornaClaveCanonica()
    {
        // Arrange
        var correlationId = Guid.Parse("01950000-0000-7000-8000-000000000011");
        var becaId = Guid.Parse("01950000-0000-7000-8000-000000000022");

        // Act
        var clave = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(correlationId, becaId);

        // Assert
        clave.Should().Be("CONSECUENCIA_CICLO_VIDA:01950000000070008000000000000011:01950000000070008000000000000022");
    }

    // Idempotencia: ConstruirClaveDeduplicacionCicloVidaBeca rechaza correlationId o becaId vacíos.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ConstruirClaveDeduplicacionCicloVidaBeca_ConIdVacio_LanzaNotificacionComiteInvalidaException(
        bool correlacionVacia,
        bool becaVacia)
    {
        // Arrange & Act
        var accion = () => EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(
            correlacionVacia ? Guid.Empty : EventosAcademicosMother.CorrelationIdDefecto,
            becaVacia ? Guid.Empty : EventosAcademicosMother.BecaIdDefecto);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // Idempotencia: Crear valida todos los campos obligatorios y límites de longitud.
    [Theory]
    [InlineData(true, "ReporteAcademicoEntregado", false, false, false, false)]
    [InlineData(false, "   ", false, false, false, false)]
    [InlineData(false, "ReporteAcademicoEntregado", true, false, false, false)]
    [InlineData(false, "ReporteAcademicoEntregado", false, true, false, false)]
    [InlineData(false, "ReporteAcademicoEntregado", false, false, true, false)]
    [InlineData(false, "ReporteAcademicoEntregado", false, false, false, true)]
    public void Crear_ConDatosInvalidos_LanzaNotificacionComiteInvalidaException(
        bool eventIdVacio,
        string tipoEvento,
        bool correlacionVacia,
        bool becaIdVacio,
        bool claveExcedida,
        bool fechaVacia)
    {
        // Arrange
        var tipoFinal = tipoEvento;
        var clave = claveExcedida ? new string('K', EventoIntegracionProcesado.LongitudMaximaClaveCorrelacion + 1) : null;

        // Act
        var accion = () => EventoIntegracionProcesado.Crear(
            eventIdVacio ? Guid.Empty : EventosAcademicosMother.EventIdDefecto,
            tipoFinal,
            correlacionVacia ? Guid.Empty : EventosAcademicosMother.CorrelationIdDefecto,
            becaIdVacio ? Guid.Empty : EventosAcademicosMother.BecaIdDefecto,
            clave,
            fechaVacia ? default : EventosAcademicosMother.FechaBaseUtc);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }

    // Idempotencia: Crear rechaza tipoEvento que excede la longitud máxima de 80 caracteres.
    [Fact]
    public void Crear_ConTipoEventoExcedido_LanzaNotificacionComiteInvalidaException()
    {
        // Arrange
        var tipoLargo = new string('E', EventoIntegracionProcesado.LongitudMaximaTipoEvento + 1);

        // Act
        var accion = () => EventoIntegracionProcesado.Crear(
            EventosAcademicosMother.EventIdDefecto,
            tipoLargo,
            EventosAcademicosMother.CorrelationIdDefecto,
            null,
            null,
            EventosAcademicosMother.FechaBaseUtc);

        // Assert
        accion.Should().Throw<NotificacionComiteInvalidaException>();
    }
}

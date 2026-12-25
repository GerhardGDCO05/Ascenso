using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Indicadores.Entidades;
using FluentAssertions;

namespace Ascenso.Auditoria.Domain.Tests.RF40_IndicadoresDireccion;

// RF-40 (HU 40.1 / C8): Deduplicación de postulaciones e inbox idempotente EventoProcesadoIndicador.
public sealed class EstadoPostulacionYEventoProcesadoTests
{
    private static readonly DateTimeOffset _fechaBase = IndicadoresDireccionMother.FechaBase;

    // HU 40.1 (RF-40): Cuando llega aggregateId se usa como clave; cuando falta, se genera un UUID determinista.
    [Fact]
    public void ResolverClavePostulacion_ConYSinAggregateId_EsDeterminista()
    {
        // Arrange
        var aggregateId = Guid.NewGuid();
        var programaId = new Guid("11111111-1111-1111-1111-111111111111");
        var periodoId = new Guid("22222222-2222-2222-2222-222222222222");
        var postulanteId = new Guid("33333333-3333-3333-3333-333333333333");
        var otroPostulanteId = new Guid("44444444-4444-4444-4444-444444444444");

        // Act
        var conAggregate = EstadoPostulacionIndicador.ResolverClavePostulacion(aggregateId, programaId, periodoId, postulanteId);
        var determinista1 = EstadoPostulacionIndicador.ResolverClavePostulacion(Guid.Empty, programaId, periodoId, postulanteId);
        var determinista2 = EstadoPostulacionIndicador.ResolverClavePostulacion(Guid.Empty, programaId, periodoId, postulanteId);
        var deterministaOtro = EstadoPostulacionIndicador.ResolverClavePostulacion(Guid.Empty, programaId, periodoId, otroPostulanteId);

        // Assert
        conAggregate.Should().Be(aggregateId);
        determinista1.Should().NotBe(Guid.Empty);
        determinista1.Should().Be(determinista2);
        determinista1.Should().NotBe(deterministaOtro);
    }

    // HU 40.1 (RF-40): Transiciones entre estados activos y de salida del ciclo ajustan Activa y retornan el delta correcto.
    [Fact]
    public void ActualizarEstado_EntreEstadosActivosYSalidaDelCiclo_RetornaDeltaExactoYRespetaOrdenTemporal()
    {
        // Arrange
        var postulacion = IndicadoresDireccionMother.PostulacionRecibida(fechaEventoUtc: _fechaBase);

        // Act
        var enEvaluacion = postulacion.ActualizarEstado(EstadoPostulacionIndicador.EstadoEnEvaluacion, _fechaBase.AddMinutes(5));
        var retirada = postulacion.ActualizarEstado(EstadoPostulacionIndicador.EstadoRetirada, _fechaBase.AddMinutes(10));
        var obsoleto = postulacion.ActualizarEstado(EstadoPostulacionIndicador.EstadoEnVerificacion, _fechaBase.AddMinutes(7));
        var rechazadaRepetida = postulacion.ActualizarEstado(EstadoPostulacionIndicador.EstadoRechazada, _fechaBase.AddMinutes(15));

        // Assert
        enEvaluacion.Should().Be(0);
        retirada.Should().Be(-1);
        obsoleto.Should().Be(0);
        rechazadaRepetida.Should().Be(0);
        postulacion.Activa.Should().BeFalse();
        postulacion.EstadoActual.Should().Be(EstadoPostulacionIndicador.EstadoRechazada);
    }

    // HU 40.1 (RF-40): Un estado desconocido de postulación lanza IndicadorDireccionInvalidoException.
    [Fact]
    public void ActualizarEstado_ConEstadoDesconocido_LanzaIndicadorDireccionInvalidoException()
    {
        // Arrange
        var postulacion = IndicadoresDireccionMother.PostulacionRecibida();
        var accion = () => postulacion.ActualizarEstado("ESTADO_INEXISTENTE", _fechaBase.AddMinutes(1));

        // Act / Assert
        accion.Should()
            .Throw<IndicadorDireccionInvalidoException>()
            .Which.Campo.Should().Be("estadoNuevo");
    }

    // HU 40.1 (RF-40 / C8): EventoProcesadoIndicador normaliza tipoEvento a mayúsculas y conserva la marca temporal UTC.
    [Fact]
    public void CrearEventoProcesado_ConDatosValidos_NormalizaTipoEventoAMayusculas()
    {
        // Arrange
        var eventoId = Guid.NewGuid();

        // Act
        var evento = EventoProcesadoIndicador.Crear(eventoId, " desembolso_confirmado ", _fechaBase);

        // Assert
        evento.EventoOrigenId.Should().Be(eventoId);
        evento.TipoEvento.Should().Be("DESEMBOLSO_CONFIRMADO");
        evento.FechaProcesamientoUtc.Should().Be(_fechaBase);
    }

    // HU 40.1 (RF-40 / C8): EventoProcesadoIndicador rechaza un eventoOrigenId vacío.
    [Fact]
    public void CrearEventoProcesado_ConEventoOrigenVacio_LanzaIndicadorDireccionInvalidoException()
    {
        // Arrange
        var accion = () => EventoProcesadoIndicador.Crear(Guid.Empty, "POSTULACION_RECIBIDA", _fechaBase);

        // Act / Assert
        accion.Should()
            .Throw<IndicadorDireccionInvalidoException>()
            .Which.Campo.Should().Be("eventoOrigenId");
    }
}

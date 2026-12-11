using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF08_Evaluaciones;

// RF-08 (HU 8.1 / HU 8.2): Objeto de valor VentanaRevisionConvocatoria — derivación de estado y reglas de apertura/cierre.
public sealed class VentanaRevisionConvocatoriaTests
{
    private static readonly DateTimeOffset _inicioUtc = EvaluacionMother.InicioVentanaPorDefecto;
    private static readonly DateTimeOffset _cierreUtc = EvaluacionMother.CierreVentanaPorDefecto;

    private static DateTimeOffset ResolverPuntoTemporal(int puntoTemporal) => puntoTemporal switch
    {
        -1 => _inicioUtc.AddTicks(-1),
        0 => _inicioUtc,
        1 => _inicioUtc.AddDays(5),
        2 => _cierreUtc,
        3 => _cierreUtc.AddTicks(1),
        _ => throw new ArgumentOutOfRangeException(nameof(puntoTemporal))
    };

    // HU 8.1 (RF-08 / DEC-02): Construir ventana con offsets regionales normaliza inicio y cierre a UTC.
    [Fact]
    public void Crear_ConFechasConOffsetRegional_NormalizaFechasAUtc()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var inicioCaracas = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.FromHours(-4));
        var cierreMadrid = new DateTimeOffset(2026, 11, 30, 5, 59, 59, TimeSpan.FromHours(2));

        // Act
        var ventana = new VentanaRevisionConvocatoria(
            convocatoriaId,
            EstadoConvocatoriaExterna.Publicada,
            inicioCaracas,
            cierreMadrid);

        // Assert
        ventana.Should().BeAssignableTo<ValueObject>();
        ventana.ConvocatoriaId.Should().Be(convocatoriaId);
        ventana.EstadoConvocatoria.Should().Be(EstadoConvocatoriaExterna.Publicada);
        ventana.FechaInicioEvaluacion.Should().Be(_inicioUtc);
        ventana.FechaCierreEvaluacion.Should().Be(_cierreUtc);
        ventana.FechaInicioEvaluacion.Offset.Should().Be(TimeSpan.Zero);
        ventana.FechaCierreEvaluacion.Offset.Should().Be(TimeSpan.Zero);
    }

    // HU 8.1 (RF-08): Dos ventanas con mismos instantes expresados en distintos husos horarios son iguales por valor.
    [Fact]
    public void IgualdadPorValor_ConMismosInstantesEnDistintosOffsets_SonIguales()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var inicioCaracas = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.FromHours(-4));
        var cierreCaracas = new DateTimeOffset(2026, 11, 29, 23, 59, 59, TimeSpan.FromHours(-4));

        var primera = new VentanaRevisionConvocatoria(
            convocatoriaId,
            EstadoConvocatoriaExterna.Cerrada,
            _inicioUtc,
            _cierreUtc);
        var segunda = new VentanaRevisionConvocatoria(
            convocatoriaId,
            EstadoConvocatoriaExterna.Cerrada,
            inicioCaracas,
            cierreCaracas);

        // Act & Assert
        primera.Should().Be(segunda);
        (primera == segunda).Should().BeTrue();
    }

    // HU 8.1 (RF-08): Convocatoria vacía, estado indefinido o fechas faltantes/invertidas son rechazados al construir.
    [Fact]
    public void Crear_ConConvocatoriaIdVacio_LanzaArgumentException()
    {
        // Arrange & Act
        var accion = () => new VentanaRevisionConvocatoria(
            Guid.Empty,
            EstadoConvocatoriaExterna.Publicada,
            _inicioUtc,
            _cierreUtc);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 (RF-08): Un estado externo fuera del enum definido es rechazado al construir la ventana.
    [Fact]
    public void Crear_ConEstadoIndefinido_LanzaArgumentException()
    {
        // Arrange & Act
        var accion = () => new VentanaRevisionConvocatoria(
            UuidV7.Nuevo(),
            (EstadoConvocatoriaExterna)999,
            _inicioUtc,
            _cierreUtc);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 (RF-08): Fechas de inicio o cierre en valor por defecto son rechazadas al construir la ventana.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Crear_ConFechaPorDefecto_LanzaArgumentException(bool inicioPorDefecto, bool cierrePorDefecto)
    {
        // Arrange
        var inicio = inicioPorDefecto ? default : _inicioUtc;
        var cierre = cierrePorDefecto ? default : _cierreUtc;

        // Act
        var accion = () => new VentanaRevisionConvocatoria(
            UuidV7.Nuevo(),
            EstadoConvocatoriaExterna.Publicada,
            inicio,
            cierre);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 (RF-08): La fecha de cierre debe ser estrictamente posterior al inicio en UTC.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Crear_ConCierreIgualOAnteriorAlInicio_LanzaArgumentException(int desplazamientoSegundos)
    {
        // Arrange
        var cierreInvalido = _inicioUtc.AddSeconds(desplazamientoSegundos).ToOffset(TimeSpan.FromHours(-4));

        // Act
        var accion = () => new VentanaRevisionConvocatoria(
            UuidV7.Nuevo(),
            EstadoConvocatoriaExterna.Publicada,
            _inicioUtc,
            cierreInvalido);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 (RF-08): Evaluar la ventana con instante por defecto lanza ArgumentException.
    [Fact]
    public void ObtenerEstadoPeriodoRevision_ConAhoraPorDefecto_LanzaArgumentException()
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision();

        // Act
        var accion = () => ventana.ObtenerEstadoPeriodoRevision(default);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 8.1 / HU 8.2 (RF-08): Matriz de derivación de EstadoPeriodoRevision según estado externo y punto temporal.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Borrador, -1, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 0, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 1, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 2, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 3, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, -1, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 0, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 1, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 2, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 3, EstadoPeriodoRevision.Cerrado)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, -1, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 0, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 1, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 2, EstadoPeriodoRevision.Abierto)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 3, EstadoPeriodoRevision.Cerrado)]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, -1, EstadoPeriodoRevision.Cancelado)]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, 0, EstadoPeriodoRevision.Cancelado)]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, 1, EstadoPeriodoRevision.Cancelado)]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, 2, EstadoPeriodoRevision.Cancelado)]
    [InlineData(EstadoConvocatoriaExterna.Cancelada, 3, EstadoPeriodoRevision.Cancelado)]
    public void ObtenerEstadoPeriodoRevision_SegunEstadoExternoYInstante_RetornaEstadoEsperado(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int puntoTemporal,
        EstadoPeriodoRevision estadoEsperado)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);
        var ahora = ResolverPuntoTemporal(puntoTemporal);

        // Act
        var estado = ventana.ObtenerEstadoPeriodoRevision(ahora);

        // Assert
        estado.Should().Be(estadoEsperado);
    }

    // HU 8.1 (RF-08 / DEC-02): Los límites de inicio y cierre se evalúan normalizando el offset regional a UTC.
    [Theory]
    [InlineData(-1, EstadoPeriodoRevision.NoIniciado)]
    [InlineData(0, EstadoPeriodoRevision.Abierto)]
    [InlineData(2, EstadoPeriodoRevision.Abierto)]
    [InlineData(3, EstadoPeriodoRevision.Cerrado)]
    public void ObtenerEstadoPeriodoRevision_ConAhoraEnOffsetCaracas_EvaluaLimitesEnUtc(
        int puntoTemporal,
        EstadoPeriodoRevision esperado)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: EstadoConvocatoriaExterna.Cerrada);
        var ahoraCaracas = ResolverPuntoTemporal(puntoTemporal).ToOffset(TimeSpan.FromHours(-4));

        // Act
        var estado = ventana.ObtenerEstadoPeriodoRevision(ahoraCaracas);

        // Assert
        estado.Should().Be(esperado);
    }

    // HU 8.1 (RF-08): Evaluar está permitido en todo el periodo abierto incluyendo inicio y cierre exactos.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 0)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 1)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 2)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 0)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 1)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 2)]
    public void AsegurarPeriodoAbiertoParaEvaluacion_CuandoPeriodoEstaAbierto_NoLanzaExcepcion(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int puntoTemporal)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);

        // Act
        var accion = () => ventana.AsegurarPeriodoAbiertoParaEvaluacion(ResolverPuntoTemporal(puntoTemporal));

        // Assert
        accion.Should().NotThrow();
    }

    // HU 8.1 (RF-08): Evaluar antes del inicio o con convocatoria en borrador lanza PERIODO_REVISION_NO_INICIADO (409).
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Borrador, -1)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 1)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 3)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, -1)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, -1)]
    public void AsegurarPeriodoAbiertoParaEvaluacion_AntesDelInicioOEnBorrador_LanzaPeriodoRevisionNoIniciado(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int puntoTemporal)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);

        // Act
        var accion = () => ventana.AsegurarPeriodoAbiertoParaEvaluacion(ResolverPuntoTemporal(puntoTemporal));

        // Assert
        accion.Should().Throw<PeriodoRevisionNoIniciadoException>()
            .Which.Should().Match<PeriodoRevisionNoIniciadoException>(ex =>
                ex.Codigo == PeriodoRevisionNoIniciadoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08): Evaluar un tick después del cierre lanza PERIODO_REVISION_CERRADO (409).
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada)]
    public void AsegurarPeriodoAbiertoParaEvaluacion_UnTickDespuesDelCierre_LanzaPeriodoRevisionCerrado(
        EstadoConvocatoriaExterna estadoConvocatoria)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);

        // Act
        var accion = () => ventana.AsegurarPeriodoAbiertoParaEvaluacion(_cierreUtc.AddTicks(1));

        // Assert
        accion.Should().Throw<PeriodoRevisionCerradoException>()
            .Which.Should().Match<PeriodoRevisionCerradoException>(ex =>
                ex.Codigo == PeriodoRevisionCerradoException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.1 (RF-08): Evaluar en convocatoria cancelada lanza CONVOCATORIA_CANCELADA (409) en cualquier instante.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AsegurarPeriodoAbiertoParaEvaluacion_ConConvocatoriaCancelada_LanzaConvocatoriaCancelada(
        int puntoTemporal)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: EstadoConvocatoriaExterna.Cancelada);

        // Act
        var accion = () => ventana.AsegurarPeriodoAbiertoParaEvaluacion(ResolverPuntoTemporal(puntoTemporal));

        // Assert
        accion.Should().Throw<ConvocatoriaCanceladaException>()
            .Which.Should().Match<ConvocatoriaCanceladaException>(ex =>
                ex.Codigo == ConvocatoriaCanceladaException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.2 (RF-08 / RN-POS-08): Consultar coevaluadores en convocatoria cancelada lanza CONVOCATORIA_CANCELADA (409).
    [Fact]
    public void AsegurarPeriodoCerradoParaVisibilidadCoevaluadores_ConConvocatoriaCancelada_LanzaConvocatoriaCancelada()
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: EstadoConvocatoriaExterna.Cancelada);

        // Act
        var accion = () => ventana.AsegurarPeriodoCerradoParaVisibilidadCoevaluadores(_cierreUtc.AddTicks(1));

        // Assert
        accion.Should().Throw<ConvocatoriaCanceladaException>()
            .Which.Should().Match<ConvocatoriaCanceladaException>(ex =>
                ex.Codigo == ConvocatoriaCanceladaException.CodigoError && ex.EstadoHttp == 409);
    }

    // HU 8.2 (RF-08 / RN-POS-08): Consultar coevaluadores se habilita exactamente un tick después del cierre.
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Publicada)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada)]
    public void AsegurarPeriodoCerradoParaVisibilidadCoevaluadores_DespuesDelCierre_NoLanzaExcepcion(
        EstadoConvocatoriaExterna estadoConvocatoria)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);

        // Act
        var accion = () => ventana.AsegurarPeriodoCerradoParaVisibilidadCoevaluadores(_cierreUtc.AddTicks(1));

        // Assert
        accion.Should().NotThrow();
    }

    // HU 8.2 (RF-08 / RN-POS-08): Consultar coevaluadores antes del cierre o en borrador lanza PERIODO_REVISION_ABIERTO (409).
    [Theory]
    [InlineData(EstadoConvocatoriaExterna.Borrador, -1)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 1)]
    [InlineData(EstadoConvocatoriaExterna.Borrador, 3)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, -1)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 0)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 1)]
    [InlineData(EstadoConvocatoriaExterna.Publicada, 2)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, -1)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 0)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 1)]
    [InlineData(EstadoConvocatoriaExterna.Cerrada, 2)]
    public void AsegurarPeriodoCerradoParaVisibilidadCoevaluadores_AntesDelCierreOEnBorrador_LanzaPeriodoRevisionAbierto(
        EstadoConvocatoriaExterna estadoConvocatoria,
        int puntoTemporal)
    {
        // Arrange
        var ventana = EvaluacionMother.VentanaRevision(estado: estadoConvocatoria);

        // Act
        var accion = () => ventana.AsegurarPeriodoCerradoParaVisibilidadCoevaluadores(ResolverPuntoTemporal(puntoTemporal));

        // Assert
        accion.Should().Throw<PeriodoRevisionAbiertoException>()
            .Which.Should().Match<PeriodoRevisionAbiertoException>(ex =>
                ex.Codigo == PeriodoRevisionAbiertoException.CodigoError && ex.EstadoHttp == 409);
    }
}

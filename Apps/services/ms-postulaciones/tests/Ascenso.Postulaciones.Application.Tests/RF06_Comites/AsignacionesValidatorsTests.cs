using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerAsignacionesPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerCargaEvaluadoresComite;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerMisAsignaciones;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.2 y HU 6.3): Validadores FluentValidation de asignaciones y excepciones de evaluador único con códigos contractuales.
public sealed class AsignacionesValidatorsTests
{
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

    private static AsignarEvaluadoresPostulacionCommandValidator CrearValidadorAsignar() => new();

    private static AutorizarExcepcionEvaluadorUnicoCommandValidator CrearValidadorAutorizarExcepcion() => new();

    private static ObtenerAsignacionesPostulacionQueryValidator CrearValidadorPorPostulacion() => new();

    private static ObtenerCargaEvaluadoresComiteQueryValidator CrearValidadorCarga() => new();

    private static ObtenerExcepcionEvaluadorUnicoQueryValidator CrearValidadorObtenerExcepcion() => new();

    private static ObtenerMisAsignacionesQueryValidator CrearValidadorMisAsignaciones() => new();

    // HU 6.2 y HU 6.3 (RF-06): AsignarEvaluadoresPostulacionCommandValidator acepta modo manual o modo automático (desde 1 evaluador).
    [Fact]
    public void ValidarAsignarEvaluadores_ConModoManualOAutomaticoValido_EsValido()
    {
        // Arrange
        var sut = CrearValidadorAsignar();
        var manual = new AsignarEvaluadoresPostulacionCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            _fechaLimite,
            UsuariosEvaluadoresIds: [UuidV7.Nuevo(), UuidV7.Nuevo()]);
        var automatico = new AsignarEvaluadoresPostulacionCommand(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            _fechaLimite,
            CantidadEvaluadores: 1);

        // Act
        var resManual = sut.Validate(manual);
        var resAutomatico = sut.Validate(automatico);

        // Assert
        resManual.IsValid.Should().BeTrue();
        resAutomatico.IsValid.Should().BeTrue();
    }

    // HU 6.2 (RF-06): AsignarEvaluadoresPostulacionCommandValidator rechaza IDs vacíos, fecha límite vacía, modo ambiguo/ausente, Guid.Empty en lista o cantidad < 1 con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarAsignarEvaluadores_ConDatosInvalidosOModoAmbiguo_FallaConValidacionFallida()
    {
        // Arrange
        var sut = CrearValidadorAsignar();
        var sinModo = new AsignarEvaluadoresPostulacionCommand(Guid.Empty, Guid.Empty, default);
        var ambosModos = new AsignarEvaluadoresPostulacionCommand(
            UuidV7.Nuevo(), UuidV7.Nuevo(), _fechaLimite, [UuidV7.Nuevo()], 2);
        var evaluadorVacio = new AsignarEvaluadoresPostulacionCommand(
            UuidV7.Nuevo(), UuidV7.Nuevo(), _fechaLimite, [Guid.Empty]);
        var cantidadCero = new AsignarEvaluadoresPostulacionCommand(
            UuidV7.Nuevo(), UuidV7.Nuevo(), _fechaLimite, CantidadEvaluadores: 0);

        // Act
        var resSinModo = sut.Validate(sinModo);
        var resAmbosModos = sut.Validate(ambosModos);
        var resEvaluadorVacio = sut.Validate(evaluadorVacio);
        var resCantidadCero = sut.Validate(cantidadCero);

        // Assert
        resSinModo.IsValid.Should().BeFalse();
        resSinModo.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        resAmbosModos.IsValid.Should().BeFalse();
        resAmbosModos.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        resEvaluadorVacio.IsValid.Should().BeFalse();
        resEvaluadorVacio.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        resCantidadCero.IsValid.Should().BeFalse();
        resCantidadCero.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.3 (RF-06): AutorizarExcepcionEvaluadorUnicoCommandValidator acepta justificación en los límites [10, 1000].
    [Theory]
    [InlineData(AutorizacionExcepcionEvaluadorUnico.LongitudMinimaJustificacion)]
    [InlineData(AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion)]
    public void ValidarAutorizarExcepcion_ConJustificacionEnLimites_EsValido(int longitud)
    {
        // Arrange
        var sut = CrearValidadorAutorizarExcepcion();
        var comando = new AutorizarExcepcionEvaluadorUnicoCommand(UuidV7.Nuevo(), new string('J', longitud));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.3 (RF-06): PostulacionId vacío produce VALIDACION_FALLIDA mientras que justificación inválida preserva JUSTIFICACION_REQUERIDA.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789")]
    public void ValidarAutorizarExcepcion_ConJustificacionInvalida_PreservaCodigoJustificacionRequerida(
        string justificacionInvalida)
    {
        // Arrange
        var sut = CrearValidadorAutorizarExcepcion();
        var comando = new AutorizarExcepcionEvaluadorUnicoCommand(UuidV7.Nuevo(), justificacionInvalida);

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(error =>
            error.PropertyName == nameof(AutorizarExcepcionEvaluadorUnicoCommand.Justificacion)
            && error.ErrorCode == JustificacionExcepcionInvalidaException.CodigoError);
    }

    // HU 6.3 (RF-06): PostulacionId vacío produce VALIDACION_FALLIDA y justificación de 1001 caracteres produce JUSTIFICACION_REQUERIDA.
    [Fact]
    public void ValidarAutorizarExcepcion_ConPostulacionVaciaYJustificacionExcedida_RetornaCodigosContractualesExactos()
    {
        // Arrange
        var sut = CrearValidadorAutorizarExcepcion();
        var comando = new AutorizarExcepcionEvaluadorUnicoCommand(
            Guid.Empty,
            new string('J', AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion + 1));

        // Act
        var resultado = sut.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(error =>
            error.PropertyName == nameof(AutorizarExcepcionEvaluadorUnicoCommand.PostulacionId)
            && error.ErrorCode == "VALIDACION_FALLIDA");
        resultado.Errors.Should().Contain(error =>
            error.PropertyName == nameof(AutorizarExcepcionEvaluadorUnicoCommand.Justificacion)
            && error.ErrorCode == JustificacionExcepcionInvalidaException.CodigoError);
    }

    // HU 6.2 y HU 6.3 (RF-06): Los validadores de consultas por ID rechazan Guid.Empty con VALIDACION_FALLIDA.
    [Fact]
    public void ValidarConsultasPorIdentificador_ConGuidVacio_FallaConValidacionFallida()
    {
        // Arrange
        var valPostulacion = CrearValidadorPorPostulacion();
        var valCarga = CrearValidadorCarga();
        var valExcepcion = CrearValidadorObtenerExcepcion();

        // Act
        var resPostulacion = valPostulacion.Validate(new ObtenerAsignacionesPostulacionQuery(Guid.Empty));
        var resCarga = valCarga.Validate(new ObtenerCargaEvaluadoresComiteQuery(Guid.Empty));
        var resExcepcion = valExcepcion.Validate(new ObtenerExcepcionEvaluadorUnicoQuery(Guid.Empty));

        // Assert
        resPostulacion.IsValid.Should().BeFalse();
        resPostulacion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        resCarga.IsValid.Should().BeFalse();
        resCarga.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        resExcepcion.IsValid.Should().BeFalse();
        resExcepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }

    // HU 6.2 (RF-06): ObtenerMisAsignacionesQueryValidator acepta estados del catálogo (y nulo/vacío) junto con paginación válida [1, 100].
    [Theory]
    [InlineData(null, 1, 1)]
    [InlineData("   ", 1, 20)]
    [InlineData("PENDIENTE", 2, 100)]
    [InlineData("EN_PROGRESO", 1, 50)]
    [InlineData("COMPLETADA", 1, 20)]
    [InlineData("REASIGNADA_POR_CONFLICTO", 1, 20)]
    public void ValidarMisAsignaciones_ConParametrosValidos_EsValido(string? estado, int pagina, int tamano)
    {
        // Arrange
        var sut = CrearValidadorMisAsignaciones();
        var query = new ObtenerMisAsignacionesQuery(estado, pagina, tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    // HU 6.2 (RF-06): ObtenerMisAsignacionesQueryValidator rechaza página < 1, tamaño fuera de [1, 100] y estado fuera de catálogo con VALIDACION_FALLIDA.
    [Theory]
    [InlineData(null, 0, 20)]
    [InlineData(null, -1, 20)]
    [InlineData(null, 1, 0)]
    [InlineData(null, 1, 101)]
    [InlineData("NO_EXISTE", 1, 20)]
    public void ValidarMisAsignaciones_ConParametrosInvalidos_FallaConValidacionFallida(
        string? estado,
        int pagina,
        int tamano)
    {
        // Arrange
        var sut = CrearValidadorMisAsignaciones();
        var query = new ObtenerMisAsignacionesQuery(estado, pagina, tamano);

        // Act
        var resultado = sut.Validate(query);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
    }
}

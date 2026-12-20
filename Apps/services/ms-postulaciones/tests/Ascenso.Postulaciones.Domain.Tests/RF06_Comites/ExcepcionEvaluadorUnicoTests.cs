using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF06_Comites;

// RF-06 (HU 6.3): Entidad inmutable AutorizacionExcepcionEvaluadorUnico y servicio ServicioExcepcionEvaluadorUnico (RN-POS-04).
public sealed class ExcepcionEvaluadorUnicoTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 25, 16, 0, 0, TimeSpan.Zero);
    private const string JustificacionValida = "Único especialista acreditado disponible en el comité para esta área.";

    // HU 6.3 (RF-06 / RN-POS-04): Crear una autorización válida normaliza la justificación y registra UUIDv7, autor y correlación.
    [Fact]
    public void Crear_ConJustificacionValidaYEspaciosLaterales_RegistraAutorizacionInmutable()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();
        var correlacionId = UuidV7.Nuevo();

        // Act
        var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            $"  {JustificacionValida}  ",
            _ahora,
            autorizadorId,
            correlacionId);

        // Assert
        UuidV7.EsVersion7(autorizacion.Id).Should().BeTrue();
        autorizacion.PostulacionId.Should().Be(postulacionId);
        autorizacion.Justificacion.Should().Be(JustificacionValida);
        autorizacion.FechaCreacion.Should().Be(_ahora);
        autorizacion.UsuarioAutorId.Should().Be(autorizadorId);
        autorizacion.CorrelacionId.Should().Be(correlacionId);
    }

    // HU 6.3 (RF-06 / RN-POS-04): La justificación admite los límites exactos de 10 y 1000 caracteres tras recortar espacios.
    [Theory]
    [InlineData(AutorizacionExcepcionEvaluadorUnico.LongitudMinimaJustificacion)]
    [InlineData(AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion)]
    public void Crear_ConJustificacionEnLongitudLimite_CreaAutorizacion(int longitud)
    {
        // Arrange
        var justificacionLimite = new string('J', longitud);

        // Act
        var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
            UuidV7.Nuevo(),
            $"  {justificacionLimite}  ",
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        autorizacion.Justificacion.Should().Be(justificacionLimite);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Justificación vacía, solo espacios, menor a 10 o mayor a 1000 caracteres lanza JUSTIFICACION_REQUERIDA.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    public void Crear_ConJustificacionVaciaOCorta_LanzaJustificacionExcepcionInvalida(string justificacionInvalida)
    {
        // Arrange & Act
        var accion = () => AutorizacionExcepcionEvaluadorUnico.Crear(
            UuidV7.Nuevo(),
            justificacionInvalida,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<JustificacionExcepcionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(JustificacionExcepcionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Una justificación de 1001 caracteres lanza JUSTIFICACION_REQUERIDA.
    [Fact]
    public void Crear_ConJustificacionMayorA1000Caracteres_LanzaJustificacionExcepcionInvalida()
    {
        // Arrange
        var justificacionLarga = new string('J', AutorizacionExcepcionEvaluadorUnico.LongitudMaximaJustificacion + 1);

        // Act
        var accion = () => AutorizacionExcepcionEvaluadorUnico.Crear(
            UuidV7.Nuevo(),
            justificacionLarga,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<JustificacionExcepcionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(JustificacionExcepcionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(400);
    }

    // HU 6.3 (RF-06): Crear con postulacionId vacío lanza ASIGNACION_INVALIDA; fecha default, autor vacío o correlación vacía lanzan ArgumentException.
    [Fact]
    public void Crear_ConPostulacionVacia_LanzaAsignacionInvalida()
    {
        // Arrange & Act
        var accion = () => AutorizacionExcepcionEvaluadorUnico.Crear(
            Guid.Empty,
            JustificacionValida,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<AsignacionEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.3 (RF-06): Crear con fecha default, autor vacío o correlación vacía lanza ArgumentException.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Crear_ConParametrosDeAuditoriaInvalidos_LanzaArgumentException(
        bool fechaDefault,
        bool autorVacio,
        bool correlacionVacia)
    {
        // Arrange & Act
        var accion = () => AutorizacionExcepcionEvaluadorUnico.Crear(
            UuidV7.Nuevo(),
            JustificacionValida,
            fechaDefault ? default : _ahora,
            autorVacio ? Guid.Empty : UuidV7.Nuevo(),
            correlacionVacia ? Guid.Empty : UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 6.3 (RF-06 / RN-POS-04): Autorizar con 0 o 1 asignación vigente (ignorando REASIGNADA_POR_CONFLICTO) crea la excepción.
    [Fact]
    public void Autorizar_ConUnaVigenteYUnaReasignadaPorConflicto_CreaExcepcion()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();
        var correlacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var vigente = AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId);
        var reasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, eval2, postulacionId);

        // Act
        var autorizacion = ServicioExcepcionEvaluadorUnico.Autorizar(
            postulacionId,
            JustificacionValida,
            [vigente, reasignada],
            yaAutorizada: false,
            _ahora,
            autorizadorId,
            correlacionId);

        // Assert
        autorizacion.PostulacionId.Should().Be(postulacionId);
        autorizacion.Justificacion.Should().Be(JustificacionValida);
        autorizacion.UsuarioAutorId.Should().Be(autorizadorId);
    }

    // HU 6.3 (RF-06 / Precedencia): Si ya existe excepción autorizada, prevalece EXCEPCION_YA_AUTORIZADA (409) incluso con 2 vigentes.
    [Fact]
    public void Autorizar_CuandoYaExisteExcepcionInclusoConDosVigentes_PriorizaExcepcionYaAutorizada()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId),
            AsignacionEvaluacionMother.Pendiente(comite, eval2, postulacionId)
        };

        // Act
        var accion = () => ServicioExcepcionEvaluadorUnico.Autorizar(
            postulacionId,
            JustificacionValida,
            vigentes,
            yaAutorizada: true,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ExcepcionEvaluadorUnicoYaAutorizadaException>().Which;
        excepcion.Codigo.Should().Be(ExcepcionEvaluadorUnicoYaAutorizadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Si la postulación ya tiene 2 o más asignaciones vigentes, rechaza con EXCEPCION_NO_APLICABLE (422).
    [Fact]
    public void Autorizar_ConDosAsignacionesVigentes_LanzaExcepcionNoAplicable()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId),
            AsignacionEvaluacionMother.EnProgreso(comite, eval2, postulacionId)
        };

        // Act
        var accion = () => ServicioExcepcionEvaluadorUnico.Autorizar(
            postulacionId,
            JustificacionValida,
            vigentes,
            yaAutorizada: false,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ExcepcionEvaluadorUnicoNoAplicableException>().Which;
        excepcion.Codigo.Should().Be(ExcepcionEvaluadorUnicoNoAplicableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.3 (RF-06): Asignaciones vigentes pertenecientes a otra postulación son rechazadas con ASIGNACION_INVALIDA (422).
    [Fact]
    public void Autorizar_ConVigentesDeOtraPostulacion_LanzaAsignacionInvalida()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var otraPostulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        var vigenteOtraPostulacion = AsignacionEvaluacionMother.Pendiente(comite, eval1, otraPostulacionId);

        // Act
        var accion = () => ServicioExcepcionEvaluadorUnico.Autorizar(
            postulacionId,
            JustificacionValida,
            [vigenteOtraPostulacion],
            yaAutorizada: false,
            _ahora,
            UuidV7.Nuevo(),
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<AsignacionEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }
}

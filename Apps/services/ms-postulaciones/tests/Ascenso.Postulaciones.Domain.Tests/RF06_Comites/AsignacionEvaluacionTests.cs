using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF06_Comites;

// RF-06 (HU 6.2 y cruce RF-39): Agregado raíz AsignacionEvaluacion — creación, máquina de estados y confidencialidad RN-PLT-02.
public sealed class AsignacionEvaluacionTests
{
    private static readonly DateTimeOffset _fechaAsignacion = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaTransicion = new(2026, 11, 22, 14, 0, 0, TimeSpan.Zero);

    // HU 6.2 (RF-06 / RN-POS-04): Una asignación válida nace en PENDIENTE con UUIDv7, convocatoria del comité y fecha límite en UTC.
    [Fact]
    public void Crear_ConMiembroActivoYFechaLimiteFutura_NacePendienteConFechasEnUtc()
    {
        // Arrange
        var evaluadorExternoId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorExternoId]);
        var miembroExterno = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorExternoId);
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaLimiteConOffset = new DateTimeOffset(2026, 12, 10, 19, 59, 59, TimeSpan.FromHours(-4));
        var fechaLimiteUtcEsperada = new DateTimeOffset(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);

        // Act
        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembroExterno.Id,
            postulacionId,
            _fechaAsignacion,
            fechaLimiteConOffset,
            coordinadorId);

        // Assert
        UuidV7.EsVersion7(asignacion.Id).Should().BeTrue();
        asignacion.ComiteEvaluadorId.Should().Be(comite.Id);
        asignacion.ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        asignacion.PostulacionId.Should().Be(postulacionId);
        asignacion.MiembroComiteId.Should().Be(miembroExterno.Id);
        asignacion.UsuarioEvaluadorId.Should().Be(evaluadorExternoId);
        asignacion.FechaAsignacion.Should().Be(_fechaAsignacion);
        asignacion.FechaLimiteEvaluacion.Should().Be(fechaLimiteUtcEsperada);
        asignacion.FechaLimiteEvaluacion.Offset.Should().Be(TimeSpan.Zero);
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        asignacion.Version.Should().Be(1);
    }

    // HU 6.2 (RF-06): Crear una asignación con comité nulo, fecha por defecto o usuario asignador vacío lanza excepción de argumento.
    [Fact]
    public void Crear_ConComiteNulo_LanzaArgumentNullException()
    {
        // Arrange & Act
        var accion = () => AsignacionEvaluacion.Crear(
            null!,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            _fechaAsignacion,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentNullException>();
    }

    // HU 6.2 (RF-06): Crear una asignación con fecha de asignación default o usuario vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Crear_ConFechaAsignacionOUsuarioAsignaInvalido_LanzaArgumentException(
        bool fechaDefault,
        bool usuarioVacio)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var miembro = comite.Miembros.First();

        // Act
        var accion = () => AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            fechaDefault ? default : _fechaAsignacion,
            _fechaLimite,
            usuarioVacio ? Guid.Empty : UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 6.2 (RF-06): No se puede crear una asignación sobre un comité inactivo (422 COMITE_INACTIVO).
    [Fact]
    public void Crear_EnComiteInactivo_LanzaComiteInactivo()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.Inactivo();
        var miembro = comite.Miembros.First();

        // Act
        var accion = () => AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaAsignacion,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteInactivoException>().Which;
        excepcion.Codigo.Should().Be(ComiteInactivoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.2 (RF-06): Crear una asignación con postulación vacía o fecha límite no futura lanza ASIGNACION_INVALIDA.
    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 0)]
    [InlineData(false, -1)]
    public void Crear_ConPostulacionVaciaOFechaLimiteNoFutura_LanzaAsignacionInvalida(
        bool postulacionVacia,
        int minutosOffsetLimite)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var miembro = comite.Miembros.First();
        var postulacionId = postulacionVacia ? Guid.Empty : UuidV7.Nuevo();
        var fechaLimite = _fechaAsignacion.AddMinutes(minutosOffsetLimite);

        // Act
        var accion = () => AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionId,
            _fechaAsignacion,
            fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<AsignacionEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.2 (RF-06): Crear una asignación con fecha límite por defecto lanza ASIGNACION_INVALIDA.
    [Fact]
    public void Crear_ConFechaLimitePorDefecto_LanzaAsignacionInvalida()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var miembro = comite.Miembros.First();

        // Act
        var accion = () => AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaAsignacion,
            default,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<AsignacionEvaluacionInvalidaException>().Which;
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.2 (RF-06): No se puede asignar a un identificador inexistente ni a un miembro desvinculado del comité.
    [Fact]
    public void Crear_ConMiembroInexistenteODesvinculado_LanzaEvaluadorNoMiembroActivo()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        comite.DesvincularMiembro(miembro.Id, _fechaAsignacion, UuidV7.Nuevo());

        // Act
        var accionDesvinculado = () => AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            UuidV7.Nuevo(),
            _fechaAsignacion,
            _fechaLimite,
            UuidV7.Nuevo());
        var accionInexistente = () => AsignacionEvaluacion.Crear(
            comite,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            _fechaAsignacion,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var exDesvinculado = accionDesvinculado.Should().Throw<EvaluadorNoMiembroActivoException>().Which;
        exDesvinculado.Codigo.Should().Be(EvaluadorNoMiembroActivoException.CodigoError);
        exDesvinculado.EstadoHttp.Should().Be(422);

        accionInexistente.Should().Throw<EvaluadorNoMiembroActivoException>();
    }

    // HU 6.2 (RF-06): Iniciar evaluación desde PENDIENTE transiciona a EN_PROGRESO y en segunda llamada es idempotente.
    [Fact]
    public void IniciarEvaluacion_DesdePendienteYEnProgreso_TransicionaYEsIdempotente()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacion = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId);

        // Act
        var primerInicio = asignacion.IniciarEvaluacion(_fechaTransicion, evaluadorId);
        var versionTrasInicio = asignacion.Version;
        var segundoInicio = asignacion.IniciarEvaluacion(_fechaTransicion.AddMinutes(10), evaluadorId);

        // Assert
        primerInicio.Should().BeTrue();
        segundoInicio.Should().BeFalse();
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        asignacion.Version.Should().Be(versionTrasInicio);
    }

    // HU 6.2 (RF-06): Iniciar evaluación sobre una asignación completada lanza EVALUACION_YA_ENVIADA.
    [Fact]
    public void IniciarEvaluacion_DesdeCompletada_LanzaEvaluacionYaEnviada()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacion = AsignacionEvaluacionMother.Completada(comite, evaluadorId);

        // Act
        var accion = () => asignacion.IniciarEvaluacion(_fechaTransicion, evaluadorId);

        // Assert
        var excepcion = accion.Should().Throw<EvaluacionYaEnviadaException>().Which;
        excepcion.Codigo.Should().Be(EvaluacionYaEnviadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 6.2 (RF-06 / RF-39): Completar evaluación exige estado EN_PROGRESO; desde PENDIENTE falla con ASIGNACION_NO_EVALUABLE.
    [Fact]
    public void CompletarEvaluacion_DesdeEnProgreso_TransicionaACompletadaYRechazaDesdePendienteOCompletada()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var pendiente = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId);
        var enProgreso = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorId);

        // Act
        var completarPendiente = () => pendiente.CompletarEvaluacion(_fechaTransicion, evaluadorId);
        enProgreso.CompletarEvaluacion(_fechaTransicion, evaluadorId);
        var completarOtraVez = () => enProgreso.CompletarEvaluacion(_fechaTransicion.AddMinutes(5), evaluadorId);

        // Assert
        var exPendiente = completarPendiente.Should().Throw<AsignacionNoEvaluableException>().Which;
        exPendiente.Codigo.Should().Be(AsignacionNoEvaluableException.CodigoError);
        exPendiente.EstadoHttp.Should().Be(409);

        enProgreso.Estado.Should().Be(EstadoAsignacionEvaluacion.Completada);
        completarOtraVez.Should().Throw<EvaluacionYaEnviadaException>();
    }

    // HU 6.2 (RF-06 / RN-POS-06): Cualquier asignación vigente (PENDIENTE, EN_PROGRESO o COMPLETADA) puede pasar a REASIGNADA_POR_CONFLICTO.
    [Theory]
    [InlineData(EstadoAsignacionEvaluacion.Pendiente)]
    [InlineData(EstadoAsignacionEvaluacion.EnProgreso)]
    [InlineData(EstadoAsignacionEvaluacion.Completada)]
    public void ReasignarPorConflicto_DesdeCualquierEstadoVigente_TransicionaATerminal(
        EstadoAsignacionEvaluacion estadoInicial)
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacion = estadoInicial switch
        {
            EstadoAsignacionEvaluacion.Pendiente => AsignacionEvaluacionMother.Pendiente(comite, evaluadorId),
            EstadoAsignacionEvaluacion.EnProgreso => AsignacionEvaluacionMother.EnProgreso(comite, evaluadorId),
            _ => AsignacionEvaluacionMother.Completada(comite, evaluadorId)
        };
        var versionInicial = asignacion.Version;

        // Act
        asignacion.ReasignarPorConflicto(_fechaTransicion, evaluadorId);

        // Assert
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        asignacion.Version.Should().Be(versionInicial + 1);
    }

    // HU 6.2 (RF-06 / RN-POS-06): REASIGNADA_POR_CONFLICTO es terminal y rechaza iniciar, completar o reasignar nuevamente.
    [Fact]
    public void Transiciones_DesdeReasignadaPorConflicto_RechazanConAsignacionNoEvaluable()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacion = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, evaluadorId);

        // Act
        var iniciar = () => asignacion.IniciarEvaluacion(_fechaTransicion, evaluadorId);
        var completar = () => asignacion.CompletarEvaluacion(_fechaTransicion, evaluadorId);
        var reasignar = () => asignacion.ReasignarPorConflicto(_fechaTransicion, evaluadorId);

        // Assert
        iniciar.Should().Throw<AsignacionNoEvaluableException>();
        completar.Should().Throw<AsignacionNoEvaluableException>();
        reasignar.Should().Throw<AsignacionNoEvaluableException>();
        asignacion.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
    }

    // HU 6.2 (RF-06 / RN-PLT-02): Un usuario distinto del evaluador asignado no puede iniciar, completar ni reasignar por conflicto.
    [Fact]
    public void Transiciones_ConUsuarioDistintoAlEvaluadorAsignado_LanzanEvaluacionConfidencialSinMutar()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var otroUsuarioId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacionEnProgreso = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorId);
        var versionInicial = asignacionEnProgreso.Version;

        // Act
        var iniciar = () => asignacionEnProgreso.IniciarEvaluacion(_fechaTransicion, otroUsuarioId);
        var completar = () => asignacionEnProgreso.CompletarEvaluacion(_fechaTransicion, otroUsuarioId);
        var reasignar = () => asignacionEnProgreso.ReasignarPorConflicto(_fechaTransicion, otroUsuarioId);

        // Assert
        var exIniciar = iniciar.Should().Throw<EvaluacionConfidencialException>().Which;
        exIniciar.Codigo.Should().Be(EvaluacionConfidencialException.CodigoError);
        exIniciar.EstadoHttp.Should().Be(403);

        completar.Should().Throw<EvaluacionConfidencialException>();
        reasignar.Should().Throw<EvaluacionConfidencialException>();
        asignacionEnProgreso.Estado.Should().Be(EstadoAsignacionEvaluacion.EnProgreso);
        asignacionEnProgreso.Version.Should().Be(versionInicial);
    }

    // HU 6.2 (RF-06): Transiciones con fecha por defecto o usuario vacío lanzan ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Transiciones_ConParametrosInvalidos_LanzanArgumentException(bool fechaDefault, bool usuarioVacio)
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacion = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId);
        var fecha = fechaDefault ? default : _fechaTransicion;
        var usuario = usuarioVacio ? Guid.Empty : evaluadorId;

        // Act
        var accion = () => asignacion.IniciarEvaluacion(fecha, usuario);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }
}

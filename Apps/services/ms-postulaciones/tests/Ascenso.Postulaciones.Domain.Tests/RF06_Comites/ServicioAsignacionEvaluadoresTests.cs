using Ascenso.Postulaciones.Domain.Asignaciones.Servicios;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF06_Comites;

// RF-06 (HU 6.2, HU 6.3 y cruce RF-39): Servicio de dominio ServicioAsignacionEvaluadores — asignación manual, balanceo, excepciones, conflictos y reemplazo.
public sealed class ServicioAsignacionEvaluadoresTests
{
    private static readonly DateTimeOffset _ahora = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimite = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<Guid, int> _cargaVacia = new Dictionary<Guid, int>();

    // HU 6.2 (RF-06 / RN-POS-04): Asignación manual a dos evaluadores activos (interno y externo) crea dos asignaciones PENDIENTE.
    [Fact]
    public void Asignar_ModoManualConDosEvaluadoresActivos_CreaDosAsignacionesPendientes()
    {
        // Arrange
        var evaluador1 = UuidV7.Nuevo();
        var evaluador2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluador1,
            evaluadoresAdicionalesIds: [evaluador2]);

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [evaluador1, evaluador2],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        resultado.Should().HaveCount(2);
        resultado.Select(a => a.UsuarioEvaluadorId).Should().Equal(evaluador1, evaluador2);
        resultado.Should().OnlyContain(a =>
            a.Estado == EstadoAsignacionEvaluacion.Pendiente
            && a.ComiteEvaluadorId == comite.Id
            && a.ConvocatoriaId == comite.ConvocatoriaId
            && a.PostulacionId == postulacionId);
    }

    // HU 6.2 (RF-06 / RN-POS-04): Sin excepción, menos de dos evaluadores distintos (o el mismo repetido) falla con EVALUACIONES_INSUFICIENTES.
    [Fact]
    public void Asignar_ModoManualConMismoEvaluadorRepetidoSinExcepcion_LanzaEvaluadoresInsuficientes()
    {
        // Arrange
        var evaluador1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluador1);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            [evaluador1, evaluador1],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<EvaluadoresInsuficientesException>().Which;
        excepcion.Codigo.Should().Be(EvaluadoresInsuficientesException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Con excepción de evaluador único (minimo = 1), permite asignar 1 solo evaluador en modo manual.
    [Fact]
    public void Asignar_ModoManualConUnEvaluadorYExcepcionAutorizada_CreaUnaAsignacion()
    {
        // Arrange
        var evaluadorUnico = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorUnico);

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            [evaluadorUnico],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            minimoEvaluadores: ServicioAsignacionEvaluadores.MinimoEvaluadoresConExcepcion);

        // Assert
        resultado.Should().ContainSingle();
        resultado[0].UsuarioEvaluadorId.Should().Be(evaluadorUnico);
        resultado[0].Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
    }

    // HU 6.2 (RF-06): Se permite agregar un tercer evaluador adicional a una postulación que ya tiene dos vigentes del mismo comité.
    [Fact]
    public void Asignar_EvaluadorAdicionalSobrePostulacionConDosVigentes_CreaSoloLaNuevaAsignacion()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var eval3 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2, eval3]);
        var vigentes = new[]
        {
            AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId),
            AsignacionEvaluacionMother.EnProgreso(comite, eval2, postulacionId)
        };

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [eval3],
            cantidad: null,
            vigentes,
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        resultado.Should().ContainSingle();
        resultado[0].UsuarioEvaluadorId.Should().Be(eval3);
    }

    // HU 6.2 (RF-06): Un usuario que no es miembro activo (o fue desvinculado) es rechazado con EVALUADOR_NO_MIEMBRO_ACTIVO.
    [Fact]
    public void Asignar_ModoManualConUsuarioNoMiembroActivo_LanzaEvaluadorNoMiembroActivo()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            [eval1, UuidV7.Nuevo()],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<EvaluadorNoMiembroActivoException>().Which;
        excepcion.Codigo.Should().Be(EvaluadorNoMiembroActivoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.2 (RF-06): Incluir un evaluador que ya tiene asignación vigente en la postulación falla con ASIGNACION_DUPLICADA (409).
    [Fact]
    public void Asignar_ModoManualConEvaluadorYaVigente_LanzaAsignacionDuplicada()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var vigente = AsignacionEvaluacionMother.Pendiente(comite, eval1, postulacionId);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [eval1, eval2],
            cantidad: null,
            [vigente],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<AsignacionDuplicadaException>().Which;
        excepcion.Codigo.Should().Be(AsignacionDuplicadaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 6.2 (RF-06): Una asignación previa REASIGNADA_POR_CONFLICTO no cuenta como vigente y no bloquea si no está en excluidos.
    [Fact]
    public void Asignar_CuandoExisteAsignacionReasignadaPorConflictoSinExclusion_IgnoraReasignadaComoVigente()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var reasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, eval1, postulacionId);

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [eval1, eval2],
            cantidad: null,
            [reasignada],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        resultado.Should().HaveCount(2);
        resultado.Select(a => a.UsuarioEvaluadorId).Should().Equal(eval1, eval2);
    }

    // HU 6.2 (RF-06 / RF-39 / RN-POS-04): En selección manual, incluir un evaluador con conflicto declarado rechaza con 422.
    [Fact]
    public void Asignar_ModoManualConEvaluadorEnConflictoInteres_LanzaEvaluadorConConflictoInteres()
    {
        // Arrange
        var evaluadorConConflicto = UuidV7.Nuevo();
        var evaluadorElegible = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evaluadorConConflicto,
            evaluadoresAdicionalesIds: [evaluadorElegible]);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            [evaluadorConConflicto, evaluadorElegible],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            usuariosExcluidos: [evaluadorConConflicto]);

        // Assert
        var excepcion = accion.Should().Throw<EvaluadorConConflictoInteresException>().Which;
        excepcion.Codigo.Should().Be(EvaluadorConConflictoInteresException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.2 (RF-06 / RF-39): En selección automática, selecciona por menor carga, desempata de forma determinista y omite conflictos.
    [Fact]
    public void Asignar_ModoAutomaticoConCargasYConflicto_SeleccionaMenorCargaOmitiendoConflicto()
    {
        // Arrange
        var evalConConflicto = UuidV7.Nuevo();
        var evalCarga3 = UuidV7.Nuevo();
        var evalCarga1 = UuidV7.Nuevo();
        var evalCarga0 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalConConflicto,
            evaluadoresAdicionalesIds: [evalCarga3, evalCarga1, evalCarga0]);
        var miembroCarga3 = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCarga3);
        var miembroCarga1 = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCarga1);
        var cargas = new Dictionary<Guid, int>
        {
            [miembroCarga3.Id] = 3,
            [miembroCarga1.Id] = 1
        };

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            cargas,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            usuariosExcluidos: [evalConConflicto]);

        // Assert
        resultado.Should().HaveCount(2);
        resultado.Select(a => a.UsuarioEvaluadorId).Should().Equal(evalCarga0, evalCarga1);
    }

    // HU 6.2 (RF-06 / RF-39): En selección automática, si tras descartar conflictos no alcanzan los elegibles, lanza EVALUACIONES_INSUFICIENTES.
    [Fact]
    public void Asignar_ModoAutomaticoSinSuficientesElegiblesTrasDescartarConflictos_LanzaEvaluadoresInsuficientes()
    {
        // Arrange
        var evalConConflicto = UuidV7.Nuevo();
        var evalElegible = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalConConflicto,
            evaluadoresAdicionalesIds: [evalElegible]);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            usuariosExcluidos: [evalConConflicto]);

        // Assert
        var excepcion = accion.Should().Throw<EvaluadoresInsuficientesException>().Which;
        excepcion.Codigo.Should().Be(EvaluadoresInsuficientesException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.3 (RF-06 / RN-POS-04): En modo automático con excepción autorizada, solicitar 1 evaluador elige al de menor carga.
    [Fact]
    public void Asignar_ModoAutomaticoCantidadUnoConExcepcion_SeleccionaMenorCarga()
    {
        // Arrange
        var evalCargado = UuidV7.Nuevo();
        var evalLibre = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalCargado,
            evaluadoresAdicionalesIds: [evalLibre]);
        var miembroCargado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCargado);
        var cargas = new Dictionary<Guid, int> { [miembroCargado.Id] = 2 };

        // Act
        var resultado = ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 1,
            vigentes: [],
            cargas,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            minimoEvaluadores: ServicioAsignacionEvaluadores.MinimoEvaluadoresConExcepcion);

        // Assert
        resultado.Should().ContainSingle();
        resultado[0].UsuarioEvaluadorId.Should().Be(evalLibre);
    }

    // HU 6.2 (RF-06 / RF-39): Cerrar un conflicto en REEMPLAZO_PENDIENTE con una nueva asignación preserva su origen inmutable.
    [Fact]
    public void MarcarReemplazado_SobreConflictoPendiente_CierraConflictoConservandoOrigenInmutable()
    {
        // Arrange
        var nuevaAsignacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.ReemplazoPendiente();
        var motivoOriginal = conflicto.MotivoJustificado;
        var fechaDeclaracionOriginal = conflicto.FechaDeclaracion;

        // Act
        conflicto.MarcarReemplazado(nuevaAsignacionId, _ahora, coordinadorId);

        // Assert
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflicto.AsignacionReemplazoId.Should().Be(nuevaAsignacionId);
        conflicto.MotivoJustificado.Should().Be(motivoOriginal);
        conflicto.FechaDeclaracion.Should().Be(fechaDeclaracionOriginal);
    }

    // HU 6.2 (RF-06): Guardas de argumentos en Asignar — mínimo fuera de rango, fecha default y usuario vacío.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Asignar_ConMinimoEvaluadoresFueraDeRango_LanzaArgumentOutOfRange(int minimoInvalido)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo(),
            minimoEvaluadores: minimoInvalido);

        // Assert
        accion.Should().Throw<ArgumentOutOfRangeException>();
    }

    // HU 6.2 (RF-06): Guardas de auditoría en Asignar — ahora default o usuarioAsignaId vacío lanzan ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Asignar_ConAhoraOUsuarioAsignaInvalido_LanzaArgumentException(bool ahoraDefault, bool usuarioVacio)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            _cargaVacia,
            ahoraDefault ? default : _ahora,
            _fechaLimite,
            usuarioVacio ? Guid.Empty : UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 6.2 (RF-06): Asignar sobre un comité inactivo lanza COMITE_INACTIVO (422).
    [Fact]
    public void Asignar_EnComiteInactivo_LanzaComiteInactivo()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.Inactivo();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ComiteInactivoException>();
    }

    // HU 6.2 (RF-06): Asignar rechaza postulación vacía, fecha límite no futura, cantidad <= 0, modo ambiguo y usuario vacío en lista manual.
    [Fact]
    public void Asignar_ConPostulacionVacia_LanzaAsignacionInvalida()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            Guid.Empty,
            usuariosSolicitados: null,
            cantidad: 2,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06): Asignar con cantidad <= 0 en modo automático rechaza con ASIGNACION_INVALIDA.
    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Asignar_ModoAutomaticoConCantidadMenorOIgualACero_LanzaAsignacionInvalida(int cantidadInvalida)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuariosSolicitados: null,
            cantidad: cantidadInvalida,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06): Asignar sin modo (ni usuarios ni cantidad), con ambos modos o con fecha límite no futura lanza ASIGNACION_INVALIDA.
    [Theory]
    [InlineData(false, false, 10)]
    [InlineData(true, true, 10)]
    [InlineData(false, true, 0)]
    public void Asignar_ConModoInvalidoOFechaLimiteNoFutura_LanzaAsignacionInvalida(
        bool enviarUsuarios,
        bool enviarCantidad,
        int minutosOffsetLimite)
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        IReadOnlyCollection<Guid>? usuarios = enviarUsuarios ? [eval1] : null;
        int? cantidad = enviarCantidad ? 2 : null;

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            usuarios,
            cantidad,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _ahora.AddMinutes(minutosOffsetLimite),
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06): En selección manual, incluir un Guid.Empty en usuariosSolicitados lanza ASIGNACION_INVALIDA.
    [Fact]
    public void Asignar_ModoManualConUsuarioVacioEnLista_LanzaAsignacionInvalida()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);

        // Act
        var accion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            UuidV7.Nuevo(),
            [eval1, Guid.Empty],
            cantidad: null,
            vigentes: [],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06): Asignaciones vigentes de otra postulación o de otro comité son rechazadas con ASIGNACION_INVALIDA.
    [Fact]
    public void Asignar_ConVigentesDeOtraPostulacionODeOtroComite_LanzaAsignacionInvalida()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var evalOtroComite = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var otraPostulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var otroComite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evalOtroComite);
        var vigenteOtraPostulacion = AsignacionEvaluacionMother.Pendiente(comite, eval1, otraPostulacionId);
        var vigenteOtroComite = AsignacionEvaluacionMother.Pendiente(otroComite, evalOtroComite, postulacionId);

        // Act
        var accionOtraPostulacion = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [eval1, eval2],
            cantidad: null,
            [vigenteOtraPostulacion],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());
        var accionOtroComite = () => ServicioAsignacionEvaluadores.Asignar(
            comite,
            postulacionId,
            [eval1, eval2],
            cantidad: null,
            [vigenteOtroComite],
            _cargaVacia,
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        accionOtraPostulacion.Should().Throw<AsignacionEvaluacionInvalidaException>();
        accionOtroComite.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06 / RF-39): ProponerReemplazo elige el miembro elegible de menor carga excluyendo vigentes y conflictos.
    [Fact]
    public void ProponerReemplazo_ConCandidatosElegibles_SeleccionaMenorCargaExcluyendoVigentesYConflictos()
    {
        // Arrange
        var evalVigente = UuidV7.Nuevo();
        var evalConflicto = UuidV7.Nuevo();
        var evalCargado = UuidV7.Nuevo();
        var evalLibre = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalVigente,
            evaluadoresAdicionalesIds: [evalConflicto, evalCargado, evalLibre]);
        var vigente = AsignacionEvaluacionMother.Pendiente(comite, evalVigente, postulacionId);
        var miembroCargado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalCargado);
        var cargas = new Dictionary<Guid, int> { [miembroCargado.Id] = 4 };

        // Act
        var reemplazo = ServicioAsignacionEvaluadores.ProponerReemplazo(
            comite,
            postulacionId,
            [vigente],
            cargas,
            [evalConflicto],
            _ahora,
            _fechaLimite,
            UuidV7.Nuevo());

        // Assert
        reemplazo.Should().NotBeNull();
        reemplazo!.UsuarioEvaluadorId.Should().Be(evalLibre);
        reemplazo.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
    }

    // HU 6.2 (RF-06 / RF-39): ProponerReemplazo retorna null ante comité inactivo, fecha límite no futura, vigentes de otro comité o sin candidatos.
    [Fact]
    public void ProponerReemplazo_ConComiteInactivoFechaNoFuturaOtroComiteOSinCandidatos_RetornaNull()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var evalOtroComite = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comiteActivo = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        var comiteInactivo = ComiteEvaluadorMother.Inactivo(jefaturaUsuarioId: eval1);
        var otroComite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evalOtroComite);
        var vigenteOtroComite = AsignacionEvaluacionMother.Pendiente(otroComite, evalOtroComite, postulacionId);
        var vigenteUnico = AsignacionEvaluacionMother.Pendiente(comiteActivo, eval1, postulacionId);

        // Act
        var porComiteInactivo = ServicioAsignacionEvaluadores.ProponerReemplazo(
            comiteInactivo, postulacionId, [], _cargaVacia, null, _ahora, _fechaLimite, UuidV7.Nuevo());
        var porFechaVencida = ServicioAsignacionEvaluadores.ProponerReemplazo(
            comiteActivo, postulacionId, [], _cargaVacia, null, _ahora, _ahora, UuidV7.Nuevo());
        var porOtroComite = ServicioAsignacionEvaluadores.ProponerReemplazo(
            comiteActivo, postulacionId, [vigenteOtroComite], _cargaVacia, null, _ahora, _fechaLimite, UuidV7.Nuevo());
        var sinCandidatos = ServicioAsignacionEvaluadores.ProponerReemplazo(
            comiteActivo, postulacionId, [vigenteUnico], _cargaVacia, null, _ahora, _fechaLimite, UuidV7.Nuevo());

        // Assert
        porComiteInactivo.Should().BeNull();
        porFechaVencida.Should().BeNull();
        porOtroComite.Should().BeNull();
        sinCandidatos.Should().BeNull();
    }

    // HU 6.2 (RF-06 / RF-39): ProponerReemplazo rechaza vigentes de otra postulación, postulación vacía y parámetros de auditoría inválidos.
    [Fact]
    public void ProponerReemplazo_ConVigentesDeOtraPostulacionOPostulacionVacia_LanzaAsignacionInvalida()
    {
        // Arrange
        var eval1 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var otraPostulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: eval1);
        var vigenteOtraPostulacion = AsignacionEvaluacionMother.Pendiente(comite, eval1, otraPostulacionId);

        // Act
        var accionOtraPostulacion = () => ServicioAsignacionEvaluadores.ProponerReemplazo(
            comite, postulacionId, [vigenteOtraPostulacion], _cargaVacia, null, _ahora, _fechaLimite, UuidV7.Nuevo());
        var accionPostulacionVacia = () => ServicioAsignacionEvaluadores.ProponerReemplazo(
            comite, Guid.Empty, [], _cargaVacia, null, _ahora, _fechaLimite, UuidV7.Nuevo());

        // Assert
        accionOtraPostulacion.Should().Throw<AsignacionEvaluacionInvalidaException>();
        accionPostulacionVacia.Should().Throw<AsignacionEvaluacionInvalidaException>();
    }

    // HU 6.2 (RF-06 / RF-39): ProponerReemplazo con ahora default o usuarioAsignaId vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ProponerReemplazo_ConAhoraOUsuarioAsignaInvalido_LanzaArgumentException(
        bool ahoraDefault,
        bool usuarioVacio)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => ServicioAsignacionEvaluadores.ProponerReemplazo(
            comite,
            UuidV7.Nuevo(),
            [],
            _cargaVacia,
            null,
            ahoraDefault ? default : _ahora,
            _fechaLimite,
            usuarioVacio ? Guid.Empty : UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentException>();
    }
}

using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Servicios;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Servicio de dominio ServicioRegistroConflictoInteres — derivación de rol, invalidación, reemplazo balanceado y alertas.
public sealed class ServicioRegistroConflictoInteresTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteVigente = new(2026, 12, 10, 23, 59, 59, TimeSpan.Zero);
    private static readonly DateTimeOffset _fechaLimiteVencida = new(2026, 11, 24, 23, 59, 59, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<Guid, int> _cargaVacia = new Dictionary<Guid, int>();

    // HU 39.1 y HU 39.2 (RF-39): Deriva el rol declarante según los roles reales del token y el rol solicitado opcional.
    [Theory]
    [InlineData(true, false, null, RolConflicto.Evaluador)]
    [InlineData(true, false, RolConflicto.Evaluador, RolConflicto.Evaluador)]
    [InlineData(false, true, null, RolConflicto.Coordinador)]
    [InlineData(false, true, RolConflicto.Coordinador, RolConflicto.Coordinador)]
    [InlineData(true, true, RolConflicto.Evaluador, RolConflicto.Evaluador)]
    [InlineData(true, true, RolConflicto.Coordinador, RolConflicto.Coordinador)]
    public void ResolverRolDeclarante_ConCombinacionValida_RetornaRolEsperado(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado,
        RolConflicto rolEsperado)
    {
        // Arrange & Act
        var resultado = ServicioRegistroConflictoInteres.ResolverRolDeclarante(
            esMiembroComite,
            esCoordinador,
            rolSolicitado);

        // Assert
        resultado.Should().Be(rolEsperado);
    }

    // HU 39.1 (RF-39): Usuario con ambos roles sin indicar rolDeclarante recibe 422 ROL_DECLARANTE_REQUERIDO.
    [Fact]
    public void ResolverRolDeclarante_CuandoPoseeAmbosRolesYSinSolicitarRol_LanzaRolDeclaranteRequerido()
    {
        // Arrange & Act
        var accion = () => ServicioRegistroConflictoInteres.ResolverRolDeclarante(
            esMiembroComite: true,
            esCoordinador: true,
            rolSolicitado: null);

        // Assert
        var ex = accion.Should().Throw<RolDeclaranteRequeridoException>().Which;
        ex.Codigo.Should().Be(RolDeclaranteRequeridoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
    }

    // HU 39.1 (RF-39): Solicitar un rol que el usuario no posee o no tener ningún rol válido lanza 403 ROL_DECLARANTE_NO_AUTORIZADO.
    [Theory]
    [InlineData(true, false, RolConflicto.Coordinador)]
    [InlineData(false, true, RolConflicto.Evaluador)]
    [InlineData(false, false, null)]
    [InlineData(false, false, RolConflicto.Evaluador)]
    public void ResolverRolDeclarante_CuandoNoPoseeRolSolicitado_LanzaRolDeclaranteNoAutorizado(
        bool esMiembroComite,
        bool esCoordinador,
        RolConflicto? rolSolicitado)
    {
        // Arrange & Act
        var accion = () => ServicioRegistroConflictoInteres.ResolverRolDeclarante(
            esMiembroComite,
            esCoordinador,
            rolSolicitado);

        // Assert
        var ex = accion.Should().Throw<RolDeclaranteNoAutorizadoException>().Which;
        ex.Codigo.Should().Be(RolDeclaranteNoAutorizadoException.CodigoError);
        ex.EstadoHttp.Should().Be(403);
    }

    // HU 39.1 (RF-39): Un rol solicitado fuera de enum lanza ConflictoInteresInvalidoException.
    [Fact]
    public void ResolverRolDeclarante_ConRolSolicitadoFueraDeEnum_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var rolInvalido = (RolConflicto)(-1);

        // Act
        var accion = () => ServicioRegistroConflictoInteres.ResolverRolDeclarante(
            esMiembroComite: true,
            esCoordinador: false,
            rolSolicitado: rolInvalido);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador con asignación PENDIENTE sin evaluación pasa a REASIGNADA_POR_CONFLICTO y asigna suplente heredando fecha límite.
    [Fact]
    public void RegistrarDeEvaluador_ConAsignacionPendienteYSuplenteElegible_ReasignaSinEvaluacionYCreaReemplazoHeredandoPlazo()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        resultado.Conflicto.RolDeclarante.Should().Be(RolConflicto.Evaluador);
        resultado.Conflicto.Irreversible.Should().BeTrue();
        resultado.Conflicto.AsignacionReasignadaId.Should().Be(asignacionA.Id);
        resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        resultado.EvaluacionInvalidada.Should().BeNull();
        resultado.AsignacionReemplazo.Should().NotBeNull();
        resultado.AsignacionReemplazo!.UsuarioEvaluadorId.Should().Be(evaluadorC);
        resultado.AsignacionReemplazo.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        resultado.AsignacionReemplazo.FechaLimiteEvaluacion.Should().Be(_fechaLimiteVigente);
        resultado.Conflicto.AsignacionReemplazoId.Should().Be(resultado.AsignacionReemplazo.Id);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador con borrador en curso invalida el borrador y reasigna su asignación EN_PROGRESO.
    [Fact]
    public void RegistrarDeEvaluador_ConBorradorEnCurso_InvalidaBorradorYReasignaAsignacion()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        var borradorA = EvaluacionMother.Borrador(asignacionA, puntaje: 75.00m);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            borradorA,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        resultado.EvaluacionInvalidada.Should().NotBeNull();
        resultado.EvaluacionInvalidada!.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        resultado.EvaluacionInvalidada.MotivoInvalidacion.Should().Be(ConflictoInteresMother.MotivoValidoPorDefecto);
        resultado.EvaluacionInvalidada.PuntajeTotalPonderado.Should().BeNull();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador con evaluación ENVIADA_DEFINITIVA la invalida conservando puntaje histórico 80.00, fecha de envío e incrementando versión.
    [Fact]
    public void RegistrarDeEvaluador_ConEvaluacionDefinitiva_InvalidaConservandoPuntaje80YFechaEnvio()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionA,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        resultado.EvaluacionInvalidada!.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        resultado.EvaluacionInvalidada.PuntajeTotalPonderado.Should().Be(80.00m);
        resultado.EvaluacionInvalidada.FechaEnvio.Should().Be(EvaluacionMother.FechaEvaluacionPorDefecto);
        resultado.EvaluacionInvalidada.Version.Should().Be(3);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Sin candidato elegible en el comité persiste en REEMPLAZO_PENDIENTE sin abortar e invalidando la evaluación.
    [Fact]
    public void RegistrarDeEvaluador_SinCandidatoElegible_RegistraReemplazoPendienteSinCrearReemplazo()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB]);
        var asignacionA = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var evaluacionA = EvaluacionMother.EnviadaDefinitiva(asignacionA, puntaje: 80.00m);
        asignacionA.CompletarEvaluacion(EvaluacionMother.FechaEvaluacionPorDefecto, evaluadorA);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionA,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        resultado.Conflicto.AsignacionReemplazoId.Should().BeNull();
        resultado.AsignacionReemplazo.Should().BeNull();
        resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
        resultado.EvaluacionInvalidada!.Estado.Should().Be(EstadoEvaluacion.InvalidadaPorConflicto);
        resultado.EvaluacionInvalidada.PuntajeTotalPonderado.Should().Be(80.00m);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Cuando no hay comité o el comité está inactivo registra en REEMPLAZO_PENDIENTE sin abortar.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegistrarDeEvaluador_SinComiteActivo_RegistraReemplazoPendienteSinCrearReemplazo(bool comiteNulo)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comiteOriginal = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comiteOriginal, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comiteOriginal, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        var comiteParaConsulta = comiteNulo
            ? null
            : ComiteEvaluadorMother.Inactivo(convocatoriaId, evaluadorA, evaluadorB, evaluadorC);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comiteParaConsulta,
            [asignacionA, asignacionB],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        resultado.AsignacionReemplazo.Should().BeNull();
        resultado.AsignacionReasignada!.Estado.Should().Be(EstadoAsignacionEvaluacion.ReasignadaPorConflicto);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Si la fecha límite de evaluación ya venció, queda en REEMPLAZO_PENDIENTE sin intentar crear asignación nueva.
    [Fact]
    public void RegistrarDeEvaluador_ConFechaLimiteVencida_RegistraReemplazoPendienteSinCrearReemplazo()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorC]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVencida);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVencida);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        resultado.AsignacionReemplazo.Should().BeNull();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Excluye al miembro con conflicto previo sobre la postulación y selecciona al siguiente elegible.
    [Fact]
    public void RegistrarDeEvaluador_ConCandidatoConConflictoPrevio_OmiteConflictuadoYAsignaSiguienteElegible()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorCConConflicto = UuidV7.Nuevo();
        var evaluadorD = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorCConConflicto, evaluadorD]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionDeclarante: null,
            _cargaVacia,
            [evaluadorCConConflicto],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        resultado.AsignacionReemplazo!.UsuarioEvaluadorId.Should().Be(evaluadorD);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Entre varios candidatos elegibles prioriza al miembro con menor carga abierta.
    [Fact]
    public void RegistrarDeEvaluador_ConVariosCandidatosElegibles_SeleccionaElDeMenorCargaAbierta()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorCarga3 = UuidV7.Nuevo();
        var evaluadorCarga1 = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB, evaluadorCarga3, evaluadorCarga1]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId, fechaLimite: _fechaLimiteVigente);
        var asignacionB = AsignacionEvaluacionMother.Pendiente(comite, evaluadorB, postulacionId, fechaLimite: _fechaLimiteVigente);
        var miembroCarga3 = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorCarga3);
        var miembroCarga1 = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorCarga1);
        var cargas = new Dictionary<Guid, int>
        {
            [miembroCarga3.Id] = 3,
            [miembroCarga1.Id] = 1
        };

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionDeclarante: null,
            cargas,
            [],
            _ahoraUtc);

        // Assert
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        resultado.AsignacionReemplazo!.UsuarioEvaluadorId.Should().Be(evaluadorCarga1);
    }

    // HU 39.1 (RF-39): Evaluador sin asignación vigente sobre la postulación recibe 422 EVALUADOR_SIN_ASIGNACION_VIGENTE.
    [Fact]
    public void RegistrarDeEvaluador_SinAsignacionVigente_LanzaEvaluadorSinAsignacionVigente()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(convocatoriaId: convocatoriaId, jefaturaUsuarioId: evaluadorA);
        var asignacionYaReasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, evaluadorA, postulacionId);

        // Act
        var accion = () => ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionYaReasignada],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        var ex = accion.Should().Throw<EvaluadorSinAsignacionVigenteException>().Which;
        ex.Codigo.Should().Be(EvaluadorSinAsignacionVigenteException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
    }

    // HU 39.1 (RF-39): RegistrarDeEvaluador con fecha default o usuario declarante vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void RegistrarDeEvaluador_ConFechaDefaultOUsuarioVacio_LanzaArgumentException(
        bool fechaDefault,
        bool usuarioVacio)
    {
        // Arrange
        var fecha = fechaDefault ? default : _ahoraUtc;
        var usuarioId = usuarioVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            usuarioId,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite: null,
            [],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            fecha);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 39.1 (RF-39): RegistrarDeEvaluador con postulación o convocatoria vacía lanza ConflictoInteresInvalidoException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void RegistrarDeEvaluador_ConPostulacionOConvocatoriaVacia_LanzaConflictoInteresInvalido(
        bool postulacionVacia,
        bool convocatoriaVacia)
    {
        // Arrange
        var postulacionId = postulacionVacia ? Guid.Empty : UuidV7.Nuevo();
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            UuidV7.Nuevo(),
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite: null,
            [],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39): Si la asignación vigente del evaluador pertenece a otra convocatoria lanza ConflictoInteresInvalidoException.
    [Fact]
    public void RegistrarDeEvaluador_CuandoAsignacionEsDeOtraConvocatoria_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var convocatoriaAsignacionId = UuidV7.Nuevo();
        var otraConvocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(convocatoriaId: convocatoriaAsignacionId, jefaturaUsuarioId: evaluadorA);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId);

        // Act
        var accion = () => ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            otraConvocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA],
            evaluacionDeclarante: null,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39): Si la evaluación proporcionada corresponde a otra asignación lanza ConflictoInteresInvalidoException.
    [Fact]
    public void RegistrarDeEvaluador_CuandoEvaluacionEsDeOtraAsignacion_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            jefaturaUsuarioId: evaluadorA,
            evaluadoresAdicionalesIds: [evaluadorB]);
        var asignacionA = AsignacionEvaluacionMother.Pendiente(comite, evaluadorA, postulacionId);
        var asignacionB = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorB, postulacionId);
        var evaluacionDeB = EvaluacionMother.Borrador(asignacionB);

        // Act
        var accion = () => ServicioRegistroConflictoInteres.RegistrarDeEvaluador(
            postulacionId,
            convocatoriaId,
            evaluadorA,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            comite,
            [asignacionA, asignacionB],
            evaluacionDeB,
            _cargaVacia,
            [],
            _ahoraUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Una asignación ya REASIGNADA_POR_CONFLICTO rechaza reasignación, inicio y completado con 409 ASIGNACION_NO_EVALUABLE.
    [Fact]
    public void ReasignarPorConflicto_SobreAsignacionYaReasignada_LanzaAsignacionNoEvaluable()
    {
        // Arrange
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorA);
        var asignacionReasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, evaluadorA);

        // Act
        var accion = () => asignacionReasignada.ReasignarPorConflicto(_ahoraUtc, evaluadorA);

        // Assert
        var ex = accion.Should().Throw<AsignacionNoEvaluableException>().Which;
        ex.Codigo.Should().Be("ASIGNACION_NO_EVALUABLE");
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Una asignación REASIGNADA_POR_CONFLICTO rechaza iniciar evaluación con 409 ASIGNACION_NO_EVALUABLE.
    [Fact]
    public void IniciarEvaluacion_SobreAsignacionReasignadaPorConflicto_LanzaAsignacionNoEvaluable()
    {
        // Arrange
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorA);
        var asignacionReasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, evaluadorA);

        // Act
        var accion = () => asignacionReasignada.IniciarEvaluacion(_ahoraUtc, evaluadorA);

        // Assert
        var ex = accion.Should().Throw<AsignacionNoEvaluableException>().Which;
        ex.Codigo.Should().Be("ASIGNACION_NO_EVALUABLE");
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Una asignación REASIGNADA_POR_CONFLICTO rechaza completar evaluación con 409 ASIGNACION_NO_EVALUABLE.
    [Fact]
    public void CompletarEvaluacion_SobreAsignacionReasignadaPorConflicto_LanzaAsignacionNoEvaluable()
    {
        // Arrange
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorA);
        var asignacionReasignada = AsignacionEvaluacionMother.ReasignadaPorConflicto(comite, evaluadorA);

        // Act
        var accion = () => asignacionReasignada.CompletarEvaluacion(_ahoraUtc, evaluadorA);

        // Assert
        var ex = accion.Should().Throw<AsignacionNoEvaluableException>().Which;
        ex.Codigo.Should().Be("ASIGNACION_NO_EVALUABLE");
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Una evaluación ya INVALIDADA_POR_CONFLICTO rechaza una segunda invalidación con 409 EVALUACION_INVALIDADA.
    [Fact]
    public void InvalidarPorConflicto_SobreEvaluacionYaInvalidada_LanzaEvaluacionInvalidada()
    {
        // Arrange
        var evaluadorA = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorA);
        var asignacion = AsignacionEvaluacionMother.EnProgreso(comite, evaluadorA);
        var evaluacion = EvaluacionMother.EnviadaDefinitiva(asignacion, puntaje: 80.00m);
        evaluacion.InvalidarPorConflicto(ConflictoInteresMother.MotivoValidoPorDefecto, _ahoraUtc, evaluadorA);

        // Act
        var accion = () => evaluacion.InvalidarPorConflicto(
            ConflictoInteresMother.MotivoValidoPorDefecto,
            _ahoraUtc.AddMinutes(5),
            evaluadorA);

        // Assert
        var ex = accion.Should().Throw<EvaluacionInvalidadaException>().Which;
        ex.Codigo.Should().Be("EVALUACION_INVALIDADA");
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 39.2 (RF-39 / RN-POS-06): RegistrarDeCoordinador genera conflicto en DELEGACION_PENDIENTE sin asignaciones ni evaluación.
    [Fact]
    public void RegistrarDeCoordinador_ConDatosValidos_RegistraEnDelegacionPendienteSinAsignaciones()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        // Act
        var resultado = ServicioRegistroConflictoInteres.RegistrarDeCoordinador(
            postulacionId,
            convocatoriaId,
            coordinadorId,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _ahoraUtc);

        // Assert
        resultado.Conflicto.PostulacionId.Should().Be(postulacionId);
        resultado.Conflicto.ConvocatoriaId.Should().Be(convocatoriaId);
        resultado.Conflicto.UsuarioDeclaranteId.Should().Be(coordinadorId);
        resultado.Conflicto.RolDeclarante.Should().Be(RolConflicto.Coordinador);
        resultado.Conflicto.Irreversible.Should().BeTrue();
        resultado.Conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.DelegacionPendiente);
        resultado.Conflicto.AsignacionReasignadaId.Should().BeNull();
        resultado.Conflicto.AsignacionReemplazoId.Should().BeNull();
        resultado.Conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
        resultado.Conflicto.TipoDelegado.Should().BeNull();
        resultado.Conflicto.FechaDelegacion.Should().BeNull();
        resultado.AsignacionReasignada.Should().BeNull();
        resultado.EvaluacionInvalidada.Should().BeNull();
        resultado.AsignacionReemplazo.Should().BeNull();
    }
}

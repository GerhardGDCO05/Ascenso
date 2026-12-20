using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Agregado raíz ConflictoInteres — invariantes de registro, delegación, cierre de reemplazo e inmutabilidad.
public sealed class ConflictoInteresTests
{
    private static readonly DateTimeOffset _fechaDeclaracionCaracas =
        new(2026, 11, 25, 11, 0, 0, TimeSpan.FromHours(-4));

    private static readonly DateTimeOffset _fechaDeclaracionUtc =
        new(2026, 11, 25, 15, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _fechaDelegacionCaracas =
        new(2026, 11, 25, 13, 30, 0, TimeSpan.FromHours(-4));

    private static readonly DateTimeOffset _fechaDelegacionUtc =
        new(2026, 11, 25, 17, 30, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _fechaCierreReemplazoUtc =
        new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    // HU 39.1 (RF-39 / RN-POS-06): Registrar conflicto de evaluador con reemplazo inicializa UUIDv7, estado REEMPLAZADO, UTC y textos normalizados.
    [Fact]
    public void Registrar_DeEvaluadorConReemplazo_InicializaReemplazadoIrreversibleEnUtc()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var asignacionReasignadaId = UuidV7.Nuevo();
        var asignacionReemplazoId = UuidV7.Nuevo();

        // Act
        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            evaluadorId,
            RolConflicto.Evaluador,
            "   Vínculo académico directo con la persona postulante.   ",
            "   203.0.113.7   ",
            _fechaDeclaracionCaracas,
            asignacionReasignadaId,
            asignacionReemplazoId);

        // Assert
        conflicto.Id.Should().NotBeEmpty();
        conflicto.Id.Version.Should().Be(7);
        conflicto.PostulacionId.Should().Be(postulacionId);
        conflicto.ConvocatoriaId.Should().Be(convocatoriaId);
        conflicto.UsuarioDeclaranteId.Should().Be(evaluadorId);
        conflicto.RolDeclarante.Should().Be(RolConflicto.Evaluador);
        conflicto.MotivoJustificado.Should().Be("Vínculo académico directo con la persona postulante.");
        conflicto.IpOrigen.Should().Be("203.0.113.7");
        conflicto.FechaDeclaracion.Should().Be(_fechaDeclaracionUtc);
        conflicto.FechaDeclaracion.Offset.Should().Be(TimeSpan.Zero);
        conflicto.Irreversible.Should().BeTrue();
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflicto.AsignacionReasignadaId.Should().Be(asignacionReasignadaId);
        conflicto.AsignacionReemplazoId.Should().Be(asignacionReemplazoId);
        conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
        conflicto.TipoDelegado.Should().BeNull();
        conflicto.FechaDelegacion.Should().BeNull();
        conflicto.DelegadoPorUsuarioId.Should().BeNull();
        conflicto.Version.Should().Be(1);
    }

    // HU 39.1 (RF-39 / RN-POS-06): Evaluador sin reemplazo queda en REEMPLAZO_PENDIENTE y una IP en blanco se normaliza a nula.
    [Fact]
    public void Registrar_DeEvaluadorSinReemplazoYConIpEnBlanco_InicializaReemplazoPendienteConIpNula()
    {
        // Arrange
        var asignacionReasignadaId = UuidV7.Nuevo();

        // Act
        var conflicto = ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            "   ",
            _fechaDeclaracionUtc,
            asignacionReasignadaId,
            asignacionReemplazoId: null);

        // Assert
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.ReemplazoPendiente);
        conflicto.AsignacionReasignadaId.Should().Be(asignacionReasignadaId);
        conflicto.AsignacionReemplazoId.Should().BeNull();
        conflicto.IpOrigen.Should().BeNull();
    }

    // HU 39.2 (RF-39 / RN-POS-06): Registrar conflicto de coordinador inicializa DELEGACION_PENDIENTE sin asignaciones ni delegado.
    [Fact]
    public void Registrar_DeCoordinadorValido_InicializaDelegacionPendienteSinAsignaciones()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        // Act
        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        conflicto.RolDeclarante.Should().Be(RolConflicto.Coordinador);
        conflicto.Irreversible.Should().BeTrue();
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.DelegacionPendiente);
        conflicto.AsignacionReasignadaId.Should().BeNull();
        conflicto.AsignacionReemplazoId.Should().BeNull();
        conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
        conflicto.TipoDelegado.Should().BeNull();
        conflicto.FechaDelegacion.Should().BeNull();
    }

    // HU 39.1 (RF-39): Registrar con fecha default o usuario declarante vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Registrar_ConFechaDefaultOUsuarioVacio_LanzaArgumentException(
        bool fechaDefault,
        bool usuarioVacio)
    {
        // Arrange
        var fecha = fechaDefault ? default : _fechaDeclaracionUtc;
        var usuarioId = usuarioVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            usuarioId,
            RolConflicto.Coordinador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            fecha);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 39.1 (RF-39): Registrar con postulación o convocatoria vacía lanza ConflictoInteresInvalidoException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Registrar_ConPostulacionOConvocatoriaVacia_LanzaConflictoInteresInvalido(
        bool postulacionVacia,
        bool convocatoriaVacia)
    {
        // Arrange
        var postulacionId = postulacionVacia ? Guid.Empty : UuidV7.Nuevo();
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        var ex = accion.Should().Throw<ConflictoInteresInvalidoException>().Which;
        ex.Codigo.Should().Be(ConflictoInteresInvalidoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
    }

    // HU 39.1 (RF-39): Registrar con rol declarante fuera del enum lanza ConflictoInteresInvalidoException.
    [Fact]
    public void Registrar_ConRolDeclaranteFueraDeEnum_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var rolInvalido = (RolConflicto)(-1);

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            rolInvalido,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Motivo vacío, solo espacios o menor a 10 caracteres tras trim lanza ConflictoInteresInvalidoException.
    [Theory]
    [InlineData("")]
    [InlineData("         ")]
    [InlineData("123456789")]
    [InlineData("   123456789   ")]
    public void Registrar_ConMotivoVacioOCorto_LanzaConflictoInteresInvalido(string motivoInvalido)
    {
        // Arrange & Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            motivoInvalido,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Motivo que supera 1000 caracteres tras trim lanza ConflictoInteresInvalidoException.
    [Fact]
    public void Registrar_ConMotivoMayorA1000Caracteres_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var motivoExcedido = new string('a', ConflictoInteres.LongitudMaximaMotivo + 1);

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            motivoExcedido,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Motivo en los límites exactos de 10 y 1000 caracteres es aceptado.
    [Theory]
    [InlineData(ConflictoInteres.LongitudMinimaMotivo)]
    [InlineData(ConflictoInteres.LongitudMaximaMotivo)]
    public void Registrar_ConMotivoEnLimitesValidos_RegistraConLongitudEsperada(int longitud)
    {
        // Arrange
        var motivoLimite = new string('m', longitud);

        // Act
        var conflicto = ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            $"  {motivoLimite}  ",
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc);

        // Assert
        conflicto.MotivoJustificado.Should().Be(motivoLimite);
    }

    // HU 39.1 (RF-39): Dirección IP de origen mayor a 45 caracteres lanza ConflictoInteresInvalidoException.
    [Fact]
    public void Registrar_ConIpOrigenMayorA45Caracteres_LanzaConflictoInteresInvalido()
    {
        // Arrange
        var ipExcedida = new string('1', ConflictoInteres.LongitudMaximaIpOrigen + 1);

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ipExcedida,
            _fechaDeclaracionUtc);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39): Conflicto de evaluador sin asignación reasignada (nula o vacía) lanza ConflictoInteresInvalidoException.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrar_DeEvaluadorSinAsignacionReasignadaValida_LanzaConflictoInteresInvalido(bool esNula)
    {
        // Arrange
        Guid? asignacionReasignadaId = esNula ? null : Guid.Empty;

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc,
            asignacionReasignadaId);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39): Conflicto de evaluador con asignación de reemplazo vacía o igual a la reasignada lanza ConflictoInteresInvalidoException.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrar_DeEvaluadorConAsignacionReemplazoInvalida_LanzaConflictoInteresInvalido(bool reemplazoVacio)
    {
        // Arrange
        var asignacionReasignadaId = UuidV7.Nuevo();
        var asignacionReemplazoId = reemplazoVacio ? Guid.Empty : asignacionReasignadaId;

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Evaluador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc,
            asignacionReasignadaId,
            asignacionReemplazoId);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.2 (RF-39): Conflicto de coordinador no puede referenciar asignaciones de evaluación.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Registrar_DeCoordinadorConAsignacionesNoNulas_LanzaConflictoInteresInvalido(
        bool conReasignada,
        bool conReemplazo)
    {
        // Arrange
        Guid? asignacionReasignadaId = conReasignada ? UuidV7.Nuevo() : null;
        Guid? asignacionReemplazoId = conReemplazo ? UuidV7.Nuevo() : null;

        // Act
        var accion = () => ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            RolConflicto.Coordinador,
            ConflictoInteresMother.MotivoValidoPorDefecto,
            ConflictoInteresMother.IpOrigenPorDefecto,
            _fechaDeclaracionUtc,
            asignacionReasignadaId,
            asignacionReemplazoId);

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.2 (RF-39 / RN-POS-06): Asignar delegado transiciona a DELEGADO en UTC conservando inmutables los datos originales.
    [Theory]
    [InlineData(TipoDelegado.Direccion)]
    [InlineData(TipoDelegado.Coordinador)]
    public void AsignarDelegado_EnConflictoCoordinadorPendiente_TransicionaADelegadoConInmutabilidad(
        TipoDelegado tipoDelegado)
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeCoordinador(fechaDeclaracion: _fechaDeclaracionUtc);
        var motivoOriginal = conflicto.MotivoJustificado;
        var rolOriginal = conflicto.RolDeclarante;
        var fechaOriginal = conflicto.FechaDeclaracion;
        var ipOriginal = conflicto.IpOrigen;
        var delegadoId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();

        // Act
        conflicto.AsignarDelegado(delegadoId, tipoDelegado, _fechaDelegacionCaracas, actorId);

        // Assert
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Delegado);
        conflicto.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        conflicto.TipoDelegado.Should().Be(tipoDelegado);
        conflicto.FechaDelegacion.Should().Be(_fechaDelegacionUtc);
        conflicto.FechaDelegacion!.Value.Offset.Should().Be(TimeSpan.Zero);
        conflicto.DelegadoPorUsuarioId.Should().Be(actorId);
        conflicto.Version.Should().Be(2);
        conflicto.MotivoJustificado.Should().Be(motivoOriginal);
        conflicto.RolDeclarante.Should().Be(rolOriginal);
        conflicto.FechaDeclaracion.Should().Be(fechaOriginal);
        conflicto.IpOrigen.Should().Be(ipOriginal);
    }

    // HU 39.2 (RF-39): AsignarDelegado con fecha default o actor vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AsignarDelegado_ConFechaDefaultOActorVacio_LanzaArgumentException(
        bool fechaDefault,
        bool actorVacio)
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var fecha = fechaDefault ? default : _fechaDelegacionUtc;
        var actorId = actorVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => conflicto.AsignarDelegado(UuidV7.Nuevo(), TipoDelegado.Direccion, fecha, actorId);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 39.2 (RF-39): Asignar delegado sobre un conflicto ya DELEGADO lanza 409 DELEGACION_YA_ASIGNADA conservando al original.
    [Fact]
    public void AsignarDelegado_CuandoYaFueDelegado_LanzaDelegacionYaAsignadaYConservaOriginal()
    {
        // Arrange
        var delegadoOriginalId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.Delegado(usuarioDelegadoId: delegadoOriginalId);

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<DelegacionYaAsignadaException>().Which;
        ex.Codigo.Should().Be(DelegacionYaAsignadaException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        conflicto.UsuarioReemplazoDelegadoId.Should().Be(delegadoOriginalId);
    }

    // HU 39.2 (RF-39): Asignar delegado sobre un conflicto de evaluador lanza 422 CONFLICTO_NO_REQUIERE_DELEGACION.
    [Fact]
    public void AsignarDelegado_EnConflictoDeEvaluador_LanzaConflictoNoRequiereDelegacion()
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeEvaluador();

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<ConflictoNoRequiereDelegacionException>().Which;
        ex.Codigo.Should().Be(ConflictoNoRequiereDelegacionException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
    }

    // HU 39.2 (RF-39): Precedencia — si el conflicto ya está DELEGADO prevalece 409 sobre delegado con conflicto.
    [Fact]
    public void AsignarDelegado_CuandoYaEstaDelegadoYDelegadoTieneConflicto_PriorizaDelegacionYaAsignada()
    {
        // Arrange
        var delegadoOriginalId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.Delegado(usuarioDelegadoId: delegadoOriginalId);

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo(),
            delegadoTieneConflictoEnPostulacion: true);

        // Assert
        var ex = accion.Should().Throw<DelegacionYaAsignadaException>().Which;
        ex.EstadoHttp.Should().Be(409);
        conflicto.UsuarioReemplazoDelegadoId.Should().Be(delegadoOriginalId);
    }

    // HU 39.2 (RF-39): Precedencia — si el conflicto es de evaluador prevalece 422 CONFLICTO_NO_REQUIERE_DELEGACION sobre delegado con conflicto.
    [Fact]
    public void AsignarDelegado_CuandoEsDeEvaluadorYDelegadoTieneConflicto_PriorizaNoRequiereDelegacion()
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeEvaluador();

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo(),
            delegadoTieneConflictoEnPostulacion: true);

        // Assert
        var ex = accion.Should().Throw<ConflictoNoRequiereDelegacionException>().Which;
        ex.EstadoHttp.Should().Be(422);
        conflicto.UsuarioReemplazoDelegadoId.Should().BeNull();
    }

    // HU 39.2 (RF-39): Delegado vacío o igual al coordinador declarante lanza 422 DELEGADO_INVALIDO.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AsignarDelegado_CuandoDelegadoEsVacioOIgualAlDeclarante_LanzaDelegadoInvalido(bool delegadoVacio)
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var delegadoPropuesto = delegadoVacio ? Guid.Empty : conflicto.UsuarioDeclaranteId;

        // Act
        var accion = () => conflicto.AsignarDelegado(
            delegadoPropuesto,
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo());

        // Assert
        var ex = accion.Should().Throw<DelegadoInvalidoException>().Which;
        ex.Codigo.Should().Be(DelegadoInvalidoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.DelegacionPendiente);
    }

    // HU 39.2 (RF-39): Delegado que ya posee conflicto sobre la misma postulación lanza 422 DELEGADO_INVALIDO.
    [Fact]
    public void AsignarDelegado_CuandoDelegadoTieneConflictoEnPostulacion_LanzaDelegadoInvalido()
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeCoordinador();

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            TipoDelegado.Coordinador,
            _fechaDelegacionUtc,
            UuidV7.Nuevo(),
            delegadoTieneConflictoEnPostulacion: true);

        // Assert
        var ex = accion.Should().Throw<DelegadoInvalidoException>().Which;
        ex.Codigo.Should().Be(DelegadoInvalidoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
    }

    // HU 39.2 (RF-39): Tipo de delegado fuera del enum lanza 422 DELEGADO_INVALIDO.
    [Fact]
    public void AsignarDelegado_ConTipoDelegadoFueraDeEnum_LanzaDelegadoInvalido()
    {
        // Arrange
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var tipoInvalido = (TipoDelegado)(-1);

        // Act
        var accion = () => conflicto.AsignarDelegado(
            UuidV7.Nuevo(),
            tipoInvalido,
            _fechaDelegacionUtc,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<DelegadoInvalidoException>();
    }

    // HU 39.1 (RF-39): MarcarReemplazado cierra un conflicto en REEMPLAZO_PENDIENTE conservando los datos originales inmutables.
    [Fact]
    public void MarcarReemplazado_EnConflictoReemplazoPendiente_TransicionaAReemplazadoConInmutabilidad()
    {
        // Arrange
        var conflicto = ConflictoInteresMother.ReemplazoPendiente(fechaDeclaracion: _fechaDeclaracionUtc);
        var motivoOriginal = conflicto.MotivoJustificado;
        var rolOriginal = conflicto.RolDeclarante;
        var fechaOriginal = conflicto.FechaDeclaracion;
        var ipOriginal = conflicto.IpOrigen;
        var reemplazoId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        // Act
        conflicto.MarcarReemplazado(reemplazoId, _fechaCierreReemplazoUtc, coordinadorId);

        // Assert
        conflicto.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        conflicto.AsignacionReemplazoId.Should().Be(reemplazoId);
        conflicto.Version.Should().Be(2);
        conflicto.UsuarioModificacionId.Should().Be(coordinadorId);
        conflicto.MotivoJustificado.Should().Be(motivoOriginal);
        conflicto.RolDeclarante.Should().Be(rolOriginal);
        conflicto.FechaDeclaracion.Should().Be(fechaOriginal);
        conflicto.IpOrigen.Should().Be(ipOriginal);
    }

    // HU 39.1 (RF-39): MarcarReemplazado con fecha default o usuario actor vacío lanza ArgumentException.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void MarcarReemplazado_ConFechaDefaultOActorVacio_LanzaArgumentException(
        bool fechaDefault,
        bool actorVacio)
    {
        // Arrange
        var conflicto = ConflictoInteresMother.ReemplazoPendiente();
        var fecha = fechaDefault ? default : _fechaCierreReemplazoUtc;
        var actorId = actorVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => conflicto.MarcarReemplazado(UuidV7.Nuevo(), fecha, actorId);

        // Assert
        accion.Should().Throw<ArgumentException>();
    }

    // HU 39.1 (RF-39): MarcarReemplazado falla si el conflicto ya está REEMPLAZADO o pertenece a un coordinador.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarcarReemplazado_FueraDeReemplazoPendiente_LanzaConflictoInteresInvalido(bool esCoordinador)
    {
        // Arrange
        var conflicto = esCoordinador
            ? ConflictoInteresMother.DeCoordinador()
            : ConflictoInteresMother.DeEvaluador();

        // Act
        var accion = () => conflicto.MarcarReemplazado(
            UuidV7.Nuevo(),
            _fechaCierreReemplazoUtc,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }

    // HU 39.1 (RF-39): MarcarReemplazado rechaza asignación de reemplazo vacía o idéntica a la asignación reasignada.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarcarReemplazado_ConAsignacionReemplazoVaciaOIgualAReasignada_LanzaConflictoInteresInvalido(
        bool reemplazoVacio)
    {
        // Arrange
        var asignacionReasignadaId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.ReemplazoPendiente(asignacionReasignadaId: asignacionReasignadaId);
        var reemplazoInvalido = reemplazoVacio ? Guid.Empty : asignacionReasignadaId;

        // Act
        var accion = () => conflicto.MarcarReemplazado(
            reemplazoInvalido,
            _fechaCierreReemplazoUtc,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ConflictoInteresInvalidoException>();
    }
}

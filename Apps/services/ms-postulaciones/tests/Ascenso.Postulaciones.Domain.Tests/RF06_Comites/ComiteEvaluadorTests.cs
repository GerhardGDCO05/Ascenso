using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Tests.ObjectMothers;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.RF06_Comites;

// RF-06 (HU 6.1): Agregado raíz ComiteEvaluador — conformación con jefatura, miembros internos/externos y desvinculación con historial.
public sealed class ComiteEvaluadorTests
{
    private static readonly DateTimeOffset _fechaOperacion = new(2026, 11, 21, 14, 30, 0, TimeSpan.Zero);

    // HU 6.1 (RF-06): Crear un comité válido lo inicializa activo con UUIDv7, fecha UTC y la jefatura como primer miembro interno.
    [Fact]
    public void Crear_ConDatosValidosYEspaciosLaterales_NaceActivoConJefaturaInternaYAuditoria()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaUsuarioId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaConOffset = new DateTimeOffset(2026, 11, 20, 22, 15, 0, TimeSpan.FromHours(-4));

        // Act
        var comite = ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "  Comité Evaluador Ingeniería 2026-II  ",
            jefaturaUsuarioId,
            fechaConOffset,
            coordinadorId);

        // Assert
        UuidV7.EsVersion7(comite.Id).Should().BeTrue();
        comite.ProgramaBecaId.Should().Be(programaBecaId);
        comite.ConvocatoriaId.Should().Be(convocatoriaId);
        comite.Nombre.Should().Be("Comité Evaluador Ingeniería 2026-II");
        comite.JefaturaUsuarioId.Should().Be(jefaturaUsuarioId);
        comite.FechaConformacion.Should().Be(new DateOnly(2026, 11, 21));
        comite.ConformadoPorUsuarioId.Should().Be(coordinadorId);
        comite.Activo.Should().BeTrue();
        comite.Version.Should().Be(1);
        comite.Miembros.Should().ContainSingle();

        var jefatura = comite.Miembros.Single();
        UuidV7.EsVersion7(jefatura.Id).Should().BeTrue();
        jefatura.ComiteEvaluadorId.Should().Be(comite.Id);
        jefatura.UsuarioEvaluadorId.Should().Be(jefaturaUsuarioId);
        jefatura.Tipo.Should().Be(TipoEvaluador.Interno);
        jefatura.Rol.Should().Be(RolMiembroComite.Jefatura);
        jefatura.FechaAsignacion.Should().Be(new DateOnly(2026, 11, 21));
        jefatura.FechaDesvinculacion.Should().BeNull();
        jefatura.Activo.Should().BeTrue();
    }

    // HU 6.1 (RF-06): El nombre del comité admite exactamente el límite superior de 200 caracteres tras normalizar espacios.
    [Fact]
    public void Crear_ConNombreEnLongitudMaxima200_CreaComiteActivo()
    {
        // Arrange
        var nombreLimite = new string('C', ComiteEvaluador.LongitudMaximaNombre);

        // Act
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            $"  {nombreLimite}  ",
            UuidV7.Nuevo(),
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        comite.Nombre.Should().Be(nombreLimite);
        comite.Activo.Should().BeTrue();
    }

    // HU 6.1 (RF-06): Crear un comité con programa, convocatoria o jefatura vacíos lanza error de dominio.
    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Crear_ConIdentificadorObligatorioVacio_LanzaComiteEvaluadorInvalido(
        bool programaVacio,
        bool convocatoriaVacia,
        bool jefaturaVacia)
    {
        // Arrange
        var programaId = programaVacio ? Guid.Empty : UuidV7.Nuevo();
        var convocatoriaId = convocatoriaVacia ? Guid.Empty : UuidV7.Nuevo();
        var jefaturaId = jefaturaVacia ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => ComiteEvaluador.Crear(
            programaId,
            convocatoriaId,
            "Comité Evaluador",
            jefaturaId,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteEvaluadorInvalidoException>().Which;
        excepcion.Codigo.Should().Be(ComiteEvaluadorInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.1 (RF-06): Crear un comité con nombre vacío, solo espacios o superior a 200 caracteres lanza error de dominio.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Crear_ConNombreVacioOEspacios_LanzaComiteEvaluadorInvalido(string nombreInvalido)
    {
        // Arrange
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();

        // Act
        var accion = () => ComiteEvaluador.Crear(
            programaId,
            convocatoriaId,
            nombreInvalido,
            jefaturaId,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteEvaluadorInvalidoException>().Which;
        excepcion.Codigo.Should().Be(ComiteEvaluadorInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.1 (RF-06): Un nombre mayor a 200 caracteres es rechazado al conformar el comité.
    [Fact]
    public void Crear_ConNombreMayorA200Caracteres_LanzaComiteEvaluadorInvalido()
    {
        // Arrange
        var nombreExcedido = new string('C', ComiteEvaluador.LongitudMaximaNombre + 1);

        // Act
        var accion = () => ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            nombreExcedido,
            UuidV7.Nuevo(),
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteEvaluadorInvalidoException>().Which;
        excepcion.Codigo.Should().Be(ComiteEvaluadorInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.1 (RF-06): Agregar evaluadores internos o externos crea membresía activa con rol EVALUADOR y actualiza versión.
    [Theory]
    [InlineData(TipoEvaluador.Interno)]
    [InlineData(TipoEvaluador.Externo)]
    public void AgregarMiembro_ConEvaluadorValidoInternoOExterno_RegistraMembresiaActivaConRolEvaluador(
        TipoEvaluador tipo)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var versionInicial = comite.Version;
        var evaluadorId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        // Act
        var miembro = comite.AgregarMiembro(evaluadorId, tipo, _fechaOperacion, coordinadorId);

        // Assert
        UuidV7.EsVersion7(miembro.Id).Should().BeTrue();
        miembro.ComiteEvaluadorId.Should().Be(comite.Id);
        miembro.UsuarioEvaluadorId.Should().Be(evaluadorId);
        miembro.Tipo.Should().Be(tipo);
        miembro.Rol.Should().Be(RolMiembroComite.Evaluador);
        miembro.FechaAsignacion.Should().Be(new DateOnly(2026, 11, 21));
        miembro.FechaDesvinculacion.Should().BeNull();
        miembro.Activo.Should().BeTrue();
        comite.Miembros.Should().HaveCount(2);
        comite.Version.Should().Be(versionInicial + 1);
        comite.UsuarioModificacionId.Should().Be(coordinadorId);
        comite.FechaUltimaModificacion.Should().Be(_fechaOperacion);
    }

    // HU 6.1 (RF-06): No se permite agregar nuevamente a un usuario que ya posee membresía activa (incluida la jefatura).
    [Fact]
    public void AgregarMiembro_CuandoUsuarioYaEsJefaturaActiva_LanzaMiembroComiteDuplicadoSinMutar()
    {
        // Arrange
        var jefaturaId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: jefaturaId);
        var versionInicial = comite.Version;

        // Act
        var accion = () => comite.AgregarMiembro(jefaturaId, TipoEvaluador.Interno, _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<MiembroComiteDuplicadoException>().Which;
        excepcion.Codigo.Should().Be(MiembroComiteDuplicadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        comite.Miembros.Should().ContainSingle();
        comite.Version.Should().Be(versionInicial);
    }

    // HU 6.1 (RF-06): No se permite agregar dos veces como activo al mismo evaluador en el comité.
    [Fact]
    public void AgregarMiembro_CuandoEvaluadorYaEstaActivo_LanzaMiembroComiteDuplicadoSinMutar()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var versionInicial = comite.Version;

        // Act
        var accion = () => comite.AgregarMiembro(evaluadorId, TipoEvaluador.Interno, _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<MiembroComiteDuplicadoException>().Which;
        excepcion.Codigo.Should().Be(MiembroComiteDuplicadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        comite.Miembros.Should().HaveCount(2);
        comite.Version.Should().Be(versionInicial);
    }

    // HU 6.1 (RF-06): Un evaluador desvinculado puede reincorporarse mediante una nueva membresía preservando el historial previo.
    [Fact]
    public void AgregarMiembro_CuandoEvaluadorFuePreviamenteDesvinculado_CreaNuevaMembresiaConservandoHistorial()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            fechaConformacion: new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero),
            evaluadoresAdicionalesIds: [evaluadorId]);
        var membresiaPrevia = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var fechaDesvinculacion = new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero);
        var fechaReincorporacion = new DateTimeOffset(2026, 11, 22, 9, 0, 0, TimeSpan.Zero);
        comite.DesvincularMiembro(membresiaPrevia.Id, fechaDesvinculacion, coordinadorId);

        // Act
        var nuevaMembresia = comite.AgregarMiembro(
            evaluadorId,
            TipoEvaluador.Interno,
            fechaReincorporacion,
            coordinadorId);

        // Assert
        nuevaMembresia.Id.Should().NotBe(membresiaPrevia.Id);
        nuevaMembresia.Activo.Should().BeTrue();
        nuevaMembresia.Tipo.Should().Be(TipoEvaluador.Interno);
        nuevaMembresia.FechaAsignacion.Should().Be(new DateOnly(2026, 11, 22));
        nuevaMembresia.FechaDesvinculacion.Should().BeNull();
        membresiaPrevia.Activo.Should().BeFalse();
        membresiaPrevia.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 21));
        comite.Miembros.Should().HaveCount(3);
    }

    // HU 6.1 (RF-06): Agregar un miembro con usuario vacío o tipo no definido rechaza la operación sin mutar.
    [Fact]
    public void AgregarMiembro_ConUsuarioEvaluadorVacio_LanzaComiteEvaluadorInvalido()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => comite.AgregarMiembro(Guid.Empty, TipoEvaluador.Interno, _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteEvaluadorInvalidoException>().Which;
        excepcion.Codigo.Should().Be(ComiteEvaluadorInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
    }

    // HU 6.1 (RF-06): Agregar un miembro con un valor de enumeración de tipo fuera de rango lanza ArgumentOutOfRangeException.
    [Fact]
    public void AgregarMiembro_ConTipoNoDefinido_LanzaArgumentOutOfRange()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => comite.AgregarMiembro(
            UuidV7.Nuevo(),
            (TipoEvaluador)999,
            _fechaOperacion,
            UuidV7.Nuevo());

        // Assert
        accion.Should().Throw<ArgumentOutOfRangeException>();
    }

    // HU 6.1 (RF-06): Agregar un miembro con fecha por defecto o usuario de modificación vacío rechaza el argumento sin mutar.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AgregarMiembro_ConAuditoriaInvalida_LanzaArgumentExceptionSinMutar(
        bool fechaDefault,
        bool usuarioVacio)
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var versionInicial = comite.Version;
        var fecha = fechaDefault ? default : _fechaOperacion;
        var usuarioModificacion = usuarioVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Externo, fecha, usuarioModificacion);

        // Assert
        accion.Should().Throw<ArgumentException>();
        comite.Miembros.Should().ContainSingle();
        comite.Version.Should().Be(versionInicial);
    }

    // HU 6.1 (RF-06): Desvincular un evaluador activo aplica baja lógica con fecha UTC sin eliminarlo físicamente.
    [Fact]
    public void DesvincularMiembro_EvaluadorActivo_AplicaBajaLogicaConFechaUtcYRetornaTrue()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var versionInicial = comite.Version;

        // Act
        var desvinculado = comite.DesvincularMiembro(miembro.Id, _fechaOperacion, coordinadorId);

        // Assert
        desvinculado.Should().BeTrue();
        miembro.Activo.Should().BeFalse();
        miembro.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 21));
        comite.Miembros.Should().HaveCount(2);
        comite.Version.Should().Be(versionInicial + 1);
        comite.UsuarioModificacionId.Should().Be(coordinadorId);
    }

    // HU 6.1 (RF-06): Desvincular nuevamente a un miembro ya desvinculado es idempotente y conserva fecha y versión.
    [Fact]
    public void DesvincularMiembro_YaDesvinculado_EsIdempotenteYConservaFechaYVersion()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var primeraFecha = new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);
        var segundaFecha = new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
        comite.DesvincularMiembro(miembro.Id, primeraFecha, coordinadorId);
        var versionTrasPrimera = comite.Version;

        // Act
        var resultado = comite.DesvincularMiembro(miembro.Id, segundaFecha, UuidV7.Nuevo());

        // Assert
        resultado.Should().BeFalse();
        miembro.Activo.Should().BeFalse();
        miembro.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 21));
        comite.Version.Should().Be(versionTrasPrimera);
    }

    // HU 6.1 (RF-06): La jefatura del comité no puede desvincularse (422 JEFATURA_NO_DESVINCULABLE).
    [Fact]
    public void DesvincularMiembro_CuandoEsJefatura_LanzaJefaturaNoDesvinculableSinMutar()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();
        var jefatura = comite.Miembros.Single();
        var versionInicial = comite.Version;

        // Act
        var accion = () => comite.DesvincularMiembro(jefatura.Id, _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<JefaturaNoDesvinculableException>().Which;
        excepcion.Codigo.Should().Be(JefaturaNoDesvinculableException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        jefatura.Activo.Should().BeTrue();
        jefatura.FechaDesvinculacion.Should().BeNull();
        comite.Version.Should().Be(versionInicial);
    }

    // HU 6.1 (RF-06): Desvincular un identificador de miembro ajeno al comité lanza MIEMBRO_COMITE_NO_ENCONTRADO.
    [Fact]
    public void DesvincularMiembro_ConMiembroInexistente_LanzaMiembroComiteNoEncontrado()
    {
        // Arrange
        var comite = ComiteEvaluadorMother.ActivoConMiembros();

        // Act
        var accion = () => comite.DesvincularMiembro(UuidV7.Nuevo(), _fechaOperacion, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<MiembroComiteNoEncontradoException>().Which;
        excepcion.Codigo.Should().Be(MiembroComiteNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
    }

    // HU 6.1 (RF-06): La fecha de desvinculación no puede ser anterior a la fecha de asignación del miembro.
    [Fact]
    public void DesvincularMiembro_ConFechaAnteriorAAsignacion_LanzaComiteEvaluadorInvalidoSinMutar()
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            fechaConformacion: new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero),
            evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var fechaAnterior = new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);

        // Act
        var accion = () => comite.DesvincularMiembro(miembro.Id, fechaAnterior, UuidV7.Nuevo());

        // Assert
        var excepcion = accion.Should().Throw<ComiteEvaluadorInvalidoException>().Which;
        excepcion.Codigo.Should().Be(ComiteEvaluadorInvalidoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        miembro.Activo.Should().BeTrue();
        miembro.FechaDesvinculacion.Should().BeNull();
    }

    // HU 6.1 (RF-06): Desvincular con fecha por defecto o usuario de modificación vacío rechaza el argumento antes de mutar.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DesvincularMiembro_ConAuditoriaInvalida_LanzaArgumentExceptionSinMutar(
        bool fechaDefault,
        bool usuarioVacio)
    {
        // Arrange
        var evaluadorId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(evaluadoresAdicionalesIds: [evaluadorId]);
        var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorId);
        var versionInicial = comite.Version;
        var fecha = fechaDefault ? default : _fechaOperacion;
        var usuarioModificacion = usuarioVacio ? Guid.Empty : UuidV7.Nuevo();

        // Act
        var accion = () => comite.DesvincularMiembro(miembro.Id, fecha, usuarioModificacion);

        // Assert
        accion.Should().Throw<ArgumentException>();
        miembro.Activo.Should().BeTrue();
        comite.Version.Should().Be(versionInicial);
    }
}

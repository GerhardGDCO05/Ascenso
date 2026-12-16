using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;

namespace Ascenso.Plataforma.Domain.Tests.Identidad;

public sealed class UsuarioInternoDominioTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 23, 0, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009501");
    private static readonly Guid _programaA = Guid.Parse("01950000-0000-7000-8000-00000000A001");
    private static readonly Guid _programaB = Guid.Parse("01950000-0000-7000-8000-00000000A002");

    private static readonly IReadOnlyList<Permiso> _catalogoPermisos = CatalogoRbacSistema.CrearPermisosSemilla();
    private static readonly IReadOnlyList<Rol> _rolesSistema = CatalogoRbacSistema.CrearRolesSemilla(_catalogoPermisos);
    private static readonly string[] _codigosSensibles = _catalogoPermisos
        .Where(p => p.EsSensible)
        .Select(p => p.Codigo)
        .ToArray();

    [Fact]
    public void Usuario_RegistrarInterno_CoordinadorConProgramas_CreaPendienteCon2FaYAlcancePrograma()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo(_ahoraUtc);
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Laura Sofía",
            "Pérez Méndez",
            "  Laura.Perez@Ascenso.org ",
            "CEDULA",
            "1712345678",
            "+593999000111",
            _ahoraUtc,
            _actorId);
        var rolCoordinador = ObtenerRolSistema(CatalogoRbacSistema.RolCoordinadorPrograma);

        // Act
        var usuario = Usuario.RegistrarInterno(
            usuarioId,
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [_programaA, _programaB])],
            _codigosSensibles,
            _actorId,
            _ahoraUtc);

        // Assert
        usuario.Id.Should().Be(usuarioId);
        usuario.PersonaId.Should().Be(persona.Id);
        usuario.EmailLogin.Should().Be("laura.perez@ascenso.org");
        usuario.EmailNormalizado.Should().Be("LAURA.PEREZ@ASCENSO.ORG");
        usuario.Estado.Should().Be(EstadoUsuario.PendienteActivacion);
        usuario.Requiere2FA.Should().BeTrue();
        usuario.Version.Should().Be(1);
        usuario.Asignaciones.Should().HaveCount(2);
        usuario.Asignaciones.Should().OnlyContain(a => a.Alcance == AlcanceRol.Programa);
        usuario.ObtenerProgramasAsignados().Should().Equal(_programaA, _programaB);
        usuario.ObtenerRolesCodigos().Should().Equal(CatalogoRbacSistema.RolCoordinadorPrograma);

        var evento = usuario.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<UsuarioInternoCreadoEvento>().Subject;
        UuidV7.EsVersion7(evento.EventId).Should().BeTrue();
        evento.UsuarioId.Should().Be(usuarioId);
        evento.Requiere2FA.Should().BeTrue();
        evento.ProgramaIds.Should().Equal(_programaA, _programaB);
    }

    [Fact]
    public void Usuario_RegistrarInterno_ConRolPersonalizadoConPermisoSensible_Activa2FaAutomaticamente()
    {
        // Arrange
        var rolPersonalizadoFinanciero = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "TESORERO_DELEGADO",
            nombre: "Tesorero Delegado",
            descripcion: "Rol personalizado con confirmación de desembolsos",
            exige2FA: false,
            permisos: [_catalogoPermisos.Single(p => p.Codigo == CatalogoRbacSistema.PermisoDesembolsosConfirmar)],
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Carlos",
            "Gómez",
            "carlos.gomez@ascenso.org",
            null,
            null,
            null,
            _ahoraUtc,
            _actorId);

        // Act
        var usuario = Usuario.RegistrarInterno(
            UuidV7.Nuevo(_ahoraUtc),
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolPersonalizadoFinanciero)],
            _codigosSensibles,
            _actorId,
            _ahoraUtc);

        // Assert
        usuario.Requiere2FA.Should().BeTrue();
        usuario.Asignaciones.Should().ContainSingle(a => a.Alcance == AlcanceRol.Global && a.ProgramaBecaId == null);
    }

    [Fact]
    public void Usuario_RegistrarInterno_EnlaceUniversidadSinPermisosSensibles_NoExige2FaPorDefecto()
    {
        // Arrange
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Elena",
            "Vargas",
            "elena.vargas@universidad.edu",
            null,
            null,
            null,
            _ahoraUtc,
            _actorId);
        var rolEnlace = ObtenerRolSistema(CatalogoRbacSistema.RolEnlaceUniversidad);

        // Act
        var usuario = Usuario.RegistrarInterno(
            UuidV7.Nuevo(_ahoraUtc),
            persona,
            TipoUsuario.EnlaceInstitucional,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolEnlace)],
            _codigosSensibles,
            _actorId,
            _ahoraUtc);

        // Assert
        usuario.TipoUsuario.Should().Be(TipoUsuario.EnlaceInstitucional);
        usuario.Requiere2FA.Should().BeFalse();
    }

    [Theory]
    [InlineData(CatalogoRbacSistema.RolCoordinadorPrograma)]
    [InlineData(CatalogoRbacSistema.RolMiembroComite)]
    public void Usuario_RegistrarInterno_ConRolAcotadoSinProgramas_LanzaAlcanceProgramaRequeridoException(
        string codigoRol)
    {
        // Arrange
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Marcos",
            "Ruiz",
            "marcos.ruiz@ascenso.org",
            null,
            null,
            null,
            _ahoraUtc,
            _actorId);
        var rol = ObtenerRolSistema(codigoRol);

        // Act
        var accion = () => Usuario.RegistrarInterno(
            UuidV7.Nuevo(_ahoraUtc),
            persona,
            TipoUsuario.Interno,
            solicitar2FA: true,
            [new SolicitudAsignacionRol(rol, [])],
            _codigosSensibles,
            _actorId,
            _ahoraUtc);

        // Assert
        var excepcion = accion.Should().Throw<AlcanceProgramaRequeridoException>().Which;
        excepcion.EstadoHttp.Should().Be(400);
        excepcion.Codigo.Should().Be(AlcanceProgramaRequeridoException.CodigoError);
    }

    [Fact]
    public void Usuario_ActualizarAsignaciones_RevocandoPrograma_IncrementaVersionYMarcaRevocacionSesiones()
    {
        // Arrange
        var usuario = CrearUsuarioCoordinador([_programaA, _programaB]);
        var rolCoordinador = ObtenerRolSistema(CatalogoRbacSistema.RolCoordinadorPrograma);

        // Act
        var evento = usuario.ActualizarAsignaciones(
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [_programaA])],
            _codigosSensibles,
            _actorId,
            _ahoraUtc.AddMinutes(10));

        // Assert
        usuario.Version.Should().Be(2);
        usuario.ObtenerProgramasAsignados().Should().Equal(_programaA);
        evento.ProgramasAntes.Should().Equal(_programaA, _programaB);
        evento.ProgramasDespues.Should().Equal(_programaA);
        evento.RequiereRevocacionSesiones.Should().BeTrue();
    }

    [Fact]
    public void Usuario_Desactivar_AutoDesactivacionOUsuarioYaInactivo_LanzaExcepcion409()
    {
        // Arrange
        var usuario = CrearUsuarioCoordinador([_programaA]);

        // Act - auto-desactivación
        var autoAccion = () => usuario.Desactivar(usuario.Id, "Auto bloqueo", _ahoraUtc.AddMinutes(5));

        // Assert
        var autoEx = autoAccion.Should().Throw<AutoDesactivacionNoPermitidaException>().Which;
        autoEx.EstadoHttp.Should().Be(409);
        autoEx.Codigo.Should().Be(AutoDesactivacionNoPermitidaException.CodigoError);

        // Act - desactivación válida y re-desactivación inválida
        var eventoDesactivado = usuario.Desactivar(_actorId, "Fin de contrato", _ahoraUtc.AddMinutes(6));
        var repetirAccion = () => usuario.Desactivar(_actorId, "Repetido", _ahoraUtc.AddMinutes(7));

        // Assert
        usuario.Estado.Should().Be(EstadoUsuario.Inactivo);
        usuario.Version.Should().Be(2);
        eventoDesactivado.VersionAgregado.Should().Be(2);
        var transEx = repetirAccion.Should().Throw<TransicionEstadoUsuarioInvalidaException>().Which;
        transEx.EstadoHttp.Should().Be(409);
        transEx.Codigo.Should().Be(TransicionEstadoUsuarioInvalidaException.CodigoError);
    }

    [Fact]
    public void Usuario_Activar_DesdePendienteOInactivo_TransicionaAActivoEIncrementaVersion()
    {
        // Arrange
        var usuario = CrearUsuarioCoordinador([_programaA]);
        usuario.Desactivar(_actorId, "Pausa", _ahoraUtc.AddMinutes(5));

        // Act
        usuario.Activar(_actorId, _ahoraUtc.AddMinutes(10));

        // Assert
        usuario.Estado.Should().Be(EstadoUsuario.Activo);
        usuario.FechaDesactivacionUtc.Should().BeNull();
        usuario.MotivoDesactivacion.Should().BeNull();
        usuario.Version.Should().Be(3);
    }

    [Fact]
    public void ExcepcionesIdentidad_CodigosYEstadosHttp_CumplenContrato()
    {
        // Arrange & Act
        var id = UuidV7.Nuevo(_ahoraUtc);
        var noEncontrado = new UsuarioNoEncontradoException(id);
        var duplicado = new UsuarioDuplicadoException("Duplicado");
        var ultimoDir = new UltimoDireccionActivoException();
        var progNoEncontrado = new ProgramaNoEncontradoException([_programaA]);

        // Assert
        noEncontrado.Codigo.Should().Be("USUARIO_NO_ENCONTRADO");
        noEncontrado.EstadoHttp.Should().Be(404);
        duplicado.Codigo.Should().Be("USUARIO_DUPLICADO");
        duplicado.EstadoHttp.Should().Be(409);
        ultimoDir.Codigo.Should().Be("ULTIMO_DIRECCION_ACTIVO");
        ultimoDir.EstadoHttp.Should().Be(409);
        progNoEncontrado.Codigo.Should().Be("PROGRAMA_NO_ENCONTRADO");
        progNoEncontrado.EstadoHttp.Should().Be(400);
        progNoEncontrado.ProgramasFaltantes.Should().Equal(_programaA);
    }

    private static Rol ObtenerRolSistema(string codigo)
        => _rolesSistema.Single(r => r.Codigo == codigo);

    private static Usuario CrearUsuarioCoordinador(Guid[] programas)
    {
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Andrea",
            "Castro",
            "andrea.castro@ascenso.org",
            null,
            null,
            null,
            _ahoraUtc,
            _actorId);

        return Usuario.RegistrarInterno(
            UuidV7.Nuevo(_ahoraUtc),
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(ObtenerRolSistema(CatalogoRbacSistema.RolCoordinadorPrograma), programas)],
            _codigosSensibles,
            _actorId,
            _ahoraUtc);
    }
}

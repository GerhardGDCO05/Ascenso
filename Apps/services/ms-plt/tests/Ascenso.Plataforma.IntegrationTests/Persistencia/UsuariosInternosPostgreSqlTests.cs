using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class UsuariosInternosPostgreSqlTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 23, 25, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009701");
    private static readonly Guid _programaA = Guid.Parse("01950000-0000-7000-8000-00000000C001");
    private static readonly Guid _programaB = Guid.Parse("01950000-0000-7000-8000-00000000C002");

    private readonly PostgreSqlFixture _fixture;

    public UsuariosInternosPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task UsuarioRepository_AgregarYConsultarPorId_PersistePersonaUsuarioYAsignacionesConEnumsVarchar()
    {
        // Arrange
        await using var ctxCreacion = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctxCreacion);

        var rolRepo = new RolRepository(ctxCreacion);
        var usuarioRepo = new UsuarioRepository(ctxCreacion);
        var rolCoordinador = (await rolRepo.ObtenerPorCodigoAsync(CatalogoRbacSistema.RolCoordinadorPrograma))!;

        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Sofía",
            "Delgado",
            "sofia.delgado.pg@ascenso.org",
            "CEDULA",
            "0912345678",
            null,
            _ahoraUtc,
            _actorId);

        var usuarioId = UuidV7.Nuevo(_ahoraUtc);
        var usuario = Usuario.RegistrarInterno(
            usuarioId,
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rolCoordinador, [_programaA, _programaB])],
            [],
            _actorId,
            _ahoraUtc);
        usuario.VincularKeycloakSubject($"kc-pg-{usuarioId:N}");

        // Act
        await usuarioRepo.AgregarAsync(usuario);
        await ctxCreacion.GuardarCambiosAsync();

        await using var ctxLectura = _fixture.CrearContexto();
        var recargado = await new UsuarioRepository(ctxLectura).ObtenerPorIdAsync(usuarioId);
        var estadoBd = await ctxLectura.Database
            .SqlQuery<string>($"SELECT estado AS \"Value\" FROM plataforma.usuarios WHERE id = {usuarioId}")
            .SingleAsync();

        // Assert
        recargado.Should().NotBeNull();
        recargado!.Persona.Nombres.Should().Be("Sofía");
        recargado.Estado.Should().Be(EstadoUsuario.PendienteActivacion);
        estadoBd.Should().Be("PENDIENTE_ACTIVACION");
        recargado.Requiere2FA.Should().BeTrue();
        recargado.Asignaciones.Should().HaveCount(2);
        recargado.ObtenerProgramasAsignados().Should().Equal(_programaA, _programaB);
    }

    [Fact]
    public async Task GuardarCambiosAsync_AlInsertarCorreoDuplicadoEnPostgres_LanzaUsuarioDuplicadoException409()
    {
        // Arrange
        await using var ctx1 = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctx1);
        var rolFinanzas = (await new RolRepository(ctx1).ObtenerPorCodigoAsync(CatalogoRbacSistema.RolAdminFinanciero))!;

        var primero = CrearUsuario(
            UuidV7.Nuevo(_ahoraUtc),
            "unico.pg@ascenso.org",
            rolFinanzas,
            null);
        await new UsuarioRepository(ctx1).AgregarAsync(primero);
        await ctx1.GuardarCambiosAsync();

        await using var ctx2 = _fixture.CrearContexto();
        var rolFinanzas2 = (await new RolRepository(ctx2).ObtenerPorCodigoAsync(CatalogoRbacSistema.RolAdminFinanciero))!;
        var duplicado = CrearUsuario(
            UuidV7.Nuevo(_ahoraUtc.AddSeconds(1)),
            "UNICO.PG@ascenso.org",
            rolFinanzas2,
            null);
        await new UsuarioRepository(ctx2).AgregarAsync(duplicado);

        // Act
        var accion = () => ctx2.GuardarCambiosAsync();

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<UsuarioDuplicadoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(UsuarioDuplicadoException.CodigoError);
    }

    [Fact]
    public async Task GuardarCambiosAsync_EdicionSimultaneaYDesactivacionLogica_ControlaConcurrenciaYConservaRegistro()
    {
        // Arrange
        await using var ctxInicial = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctxInicial);
        var rolComite = (await new RolRepository(ctxInicial).ObtenerPorCodigoAsync(CatalogoRbacSistema.RolMiembroComite))!;

        var usuarioId = UuidV7.Nuevo(_ahoraUtc);
        var usuario = CrearUsuario(usuarioId, "concurrente.usr@ascenso.org", rolComite, [_programaA]);
        usuario.Activar(_actorId, _ahoraUtc);
        await new UsuarioRepository(ctxInicial).AgregarAsync(usuario);
        await ctxInicial.GuardarCambiosAsync();

        await using var ctxA = _fixture.CrearContexto();
        await using var ctxB = _fixture.CrearContexto();

        var usrA = (await new UsuarioRepository(ctxA).ObtenerPorIdAsync(usuarioId))!;
        var usrB = (await new UsuarioRepository(ctxB).ObtenerPorIdAsync(usuarioId))!;

        usrA.Desactivar(_actorId, "Cierre ciclo", _ahoraUtc.AddMinutes(5));
        await ctxA.GuardarCambiosAsync();

        usrB.Desactivar(_actorId, "Intento paralelo", _ahoraUtc.AddMinutes(6));

        // Act
        var accion = () => ctxB.GuardarCambiosAsync();

        // Assert
        var conflicto = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        conflicto.EstadoHttp.Should().Be(409);

        await using var ctxVerificar = _fixture.CrearContexto();
        var persistido = await new UsuarioRepository(ctxVerificar).ObtenerPorIdAsync(usuarioId);
        persistido.Should().NotBeNull();
        persistido!.Estado.Should().Be(EstadoUsuario.Inactivo);
    }

    private static Usuario CrearUsuario(
        Guid usuarioId,
        string email,
        Domain.Rbac.Agregados.Rol rol,
        Guid[]? programas)
    {
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Prueba",
            "Integración",
            email,
            null,
            null,
            null,
            _ahoraUtc,
            _actorId);

        return Usuario.RegistrarInterno(
            usuarioId,
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rol, programas)],
            [],
            _actorId,
            _ahoraUtc);
    }
}

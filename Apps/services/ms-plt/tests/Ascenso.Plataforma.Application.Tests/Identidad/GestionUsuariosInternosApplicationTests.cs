using System.Text.Json;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;
using Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.Consultas.ListarUsuariosInternos;
using Ascenso.Plataforma.Application.Identidad.Consultas.ObtenerUsuarioInterno;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;

namespace Ascenso.Plataforma.Application.Tests.Identidad;

public sealed class GestionUsuariosInternosApplicationTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 23, 15, 0, TimeSpan.Zero);
    private static readonly Guid _actorAdminId = Guid.Parse("01950000-0000-7000-8000-000000009601");
    private static readonly Guid _programaA = Guid.Parse("01950000-0000-7000-8000-00000000B001");
    private static readonly Guid _programaB = Guid.Parse("01950000-0000-7000-8000-00000000B002");

    [Fact]
    public async Task RegistrarUsuarioInterno_CoordinadorConProgramas_PersisteSincronizaKeycloakYPublicaEventos()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var handler = CrearRegistrarHandler(ctx);

        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Lucía",
            Apellidos: "Navarro",
            Email: "  Lucia.Navarro@Ascenso.org ",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones:
            [
                new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [_programaA, _programaB])
            ]);

        // Act
        var resultado = await handler.EjecutarAsync(comando);

        // Assert
        resultado.EmailLogin.Should().Be("lucia.navarro@ascenso.org");
        resultado.Estado.Should().Be("PENDIENTE_ACTIVACION");
        resultado.Requiere2FA.Should().BeTrue();
        resultado.KeycloakSubjectId.Should().StartWith("kc-sub-");
        resultado.ProgramaIds.Should().Equal(_programaA, _programaB);
        resultado.Asignaciones.Should().HaveCount(2);

        ctx.ValidadorProgramasSpy.ProgramasValidados.Should().BeEquivalentTo([_programaA, _programaB]);
        ctx.KeycloakSpy.Creaciones.Should().ContainSingle(c =>
            c.Email == "lucia.navarro@ascenso.org"
            && c.Requiere2FA
            && c.RolesCodigos.Contains(CatalogoRbacSistema.RolCoordinadorPrograma)
            && c.ProgramaIds.Count == 2);

        ctx.AuditoriaSpy.Eventos.Should().ContainSingle(e =>
            e.Accion == "USUARIO_INTERNO_CREADO"
            && e.EntidadId == resultado.Id
            && e.UsuarioActorId == _actorAdminId);

        ctx.EventosSpy.UsuariosCreados.Should().ContainSingle(e =>
            e.UsuarioId == resultado.Id
            && e.EmailLogin == "lucia.navarro@ascenso.org"
            && e.Requiere2FA);
    }

    [Fact]
    public async Task RegistrarUsuarioInterno_ConCorreoDuplicado_LanzaUsuarioDuplicadoException409()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        SembrarUsuario(ctx, Guid.Parse("01950000-0000-7000-8000-000000009610"), "duplicado@ascenso.org", CatalogoRbacSistema.RolAdminFinanciero, EstadoUsuario.Activo);
        var handler = CrearRegistrarHandler(ctx);

        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Otro",
            Apellidos: "Usuario",
            Email: "DUPLICADO@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: true,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<UsuarioDuplicadoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(UsuarioDuplicadoException.CodigoError);
        ctx.KeycloakSpy.Creaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task RegistrarUsuarioInterno_ConProgramaInexistente_LanzaProgramaNoEncontradoException400()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var programaFaltante = Guid.Parse("01950000-0000-7000-8000-00000000FFFF");
        ctx.ValidadorProgramasSpy.Excepcion = new ProgramaNoEncontradoException([programaFaltante]);

        var handler = CrearRegistrarHandler(ctx);
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Valeria",
            Apellidos: "Sánchez",
            Email: "valeria@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [programaFaltante])]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ProgramaNoEncontradoException>()).Which;
        excepcion.EstadoHttp.Should().Be(400);
        excepcion.Codigo.Should().Be(ProgramaNoEncontradoException.CodigoError);
        excepcion.ProgramasFaltantes.Should().Equal(programaFaltante);
        ctx.KeycloakSpy.Creaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task RegistrarUsuarioInterno_CuandoKeycloakFalla_Lanza503YRevierteTransaccionSinPersistir()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        ctx.KeycloakSpy.Excepcion = new DependenciaNoDisponibleException("Keycloak Admin fuera de línea.");
        var handler = CrearRegistrarHandler(ctx);

        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Rollback",
            Apellidos: "Prueba",
            Email: "rollback@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: true,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which;
        excepcion.EstadoHttp.Should().Be(503);
        (await ctx.UsuarioRepo.ObtenerPorEmailNormalizadoAsync("ROLLBACK@ASCENSO.ORG")).Should().BeNull();
        ctx.AuditoriaSpy.Eventos.Should().BeEmpty();
        ctx.EventosSpy.UsuariosCreados.Should().BeEmpty();
    }

    [Fact]
    public async Task ActualizarAsignacionesUsuario_QuitandoRolDireccionAlUltimoActivo_LanzaUltimoDireccionActivoException409()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var unicoDireccion = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009620"),
            "director@ascenso.org",
            CatalogoRbacSistema.RolDireccion,
            EstadoUsuario.Activo);

        var handler = CrearActualizarAsignacionesHandler(ctx);
        var comando = new ActualizarAsignacionesUsuarioCommand(
            unicoDireccion.Id,
            Solicitar2FA: true,
            [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)],
            VersionEsperada: 2);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<UltimoDireccionActivoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(UltimoDireccionActivoException.CodigoError);
    }

    [Fact]
    public async Task ActualizarAsignacionesUsuario_ConVersionObsoleta_LanzaExcepcionConflictoConcurrencia409()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var coordinador = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009625"),
            "coord@ascenso.org",
            CatalogoRbacSistema.RolCoordinadorPrograma,
            EstadoUsuario.Activo,
            [_programaA]);

        var handler = CrearActualizarAsignacionesHandler(ctx);
        var comando = new ActualizarAsignacionesUsuarioCommand(
            coordinador.Id,
            Solicitar2FA: true,
            [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolCoordinadorPrograma, [_programaA, _programaB])],
            VersionEsperada: 99);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        ctx.KeycloakSpy.Actualizaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task DesactivarUsuarioInterno_AutoDesactivacion_LanzaAutoDesactivacionNoPermitidaException409()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        SembrarUsuario(ctx, _actorAdminId, "admin.propio@ascenso.org", CatalogoRbacSistema.RolDireccion, EstadoUsuario.Activo);
        SembrarUsuario(ctx, Guid.Parse("01950000-0000-7000-8000-000000009630"), "director2@ascenso.org", CatalogoRbacSistema.RolDireccion, EstadoUsuario.Activo);

        var handler = CrearDesactivarHandler(ctx);

        // Act
        var accion = () => handler.EjecutarAsync(new DesactivarUsuarioInternoCommand(_actorAdminId, "Intento propio"));

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<AutoDesactivacionNoPermitidaException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(AutoDesactivacionNoPermitidaException.CodigoError);
        ctx.KeycloakSpy.Desactivaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task DesactivarUsuarioInterno_UltimoDireccionActivo_LanzaUltimoDireccionActivoException409()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var unicoDirector = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009640"),
            "unico.director@ascenso.org",
            CatalogoRbacSistema.RolDireccion,
            EstadoUsuario.Activo);

        var handler = CrearDesactivarHandler(ctx);

        // Act
        var accion = () => handler.EjecutarAsync(new DesactivarUsuarioInternoCommand(unicoDirector.Id, "Salida"));

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<UltimoDireccionActivoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public async Task DesactivarYActivarUsuarioInterno_TerceroValido_ConservaRegistroRevocaKeycloakYPublicaEventos()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var usuario = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009650"),
            "evaluador@ascenso.org",
            CatalogoRbacSistema.RolMiembroComite,
            EstadoUsuario.Activo,
            [_programaA]);

        var desactivarHandler = CrearDesactivarHandler(ctx);
        var activarHandler = new ActivarUsuarioInternoCommandHandler(
            ctx.UsuarioRepo,
            ctx.KeycloakSpy,
            ctx.UnitOfWork,
            ctx.UsuarioActual,
            ctx.AuditoriaSpy,
            ctx.EventosSpy,
            ctx.FalloAuditoriaSpy,
            new ActivarUsuarioInternoCommandValidator(),
            ctx.Reloj);

        // Act - Desactivar
        var desactivado = await desactivarHandler.EjecutarAsync(
            new DesactivarUsuarioInternoCommand(usuario.Id, "Culminó periodo de comité", VersionEsperada: 2));

        // Assert desactivación
        desactivado.Estado.Should().Be("INACTIVO");
        desactivado.Version.Should().Be(3);
        (await ctx.UsuarioRepo.ObtenerPorIdAsync(usuario.Id)).Should().NotBeNull();
        ctx.KeycloakSpy.Desactivaciones.Should().ContainSingle(email => email == "evaluador@ascenso.org");
        ctx.EventosSpy.UsuariosDesactivados.Should().ContainSingle(e =>
            e.UsuarioId == usuario.Id && e.Motivo == "Culminó periodo de comité");

        // Act - Reactivar
        var activado = await activarHandler.EjecutarAsync(new ActivarUsuarioInternoCommand(usuario.Id, VersionEsperada: 3));

        // Assert activación
        activado.Estado.Should().Be("ACTIVO");
        activado.Version.Should().Be(4);
        ctx.KeycloakSpy.Activaciones.Should().ContainSingle(email => email == "evaluador@ascenso.org");
        ctx.EventosSpy.UsuariosActivados.Should().ContainSingle(e =>
            e.UsuarioId == usuario.Id && e.EstadoAnterior == EstadoUsuario.Inactivo);
        ctx.AuditoriaSpy.Eventos.Should().HaveCount(2);
    }

    [Fact]
    public async Task DesactivarUsuarioInterno_CuandoKeycloakSubjectIdCoincideConActor_LanzaAutoDesactivacion()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var usuario = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009651"),
            "mismo-actor@ascenso.org",
            CatalogoRbacSistema.RolMiembroComite,
            EstadoUsuario.Activo,
            [_programaA]);
        usuario.VincularKeycloakSubject(ctx.UsuarioActual.UsuarioId.ToString().ToUpperInvariant());

        var desactivarHandler = CrearDesactivarHandler(ctx);

        // Act
        var accion = () => desactivarHandler.EjecutarAsync(
            new DesactivarUsuarioInternoCommand(usuario.Id, "Auto bloqueo por sub"));

        // Assert
        await accion.Should().ThrowAsync<AutoDesactivacionNoPermitidaException>();
        ctx.KeycloakSpy.Desactivaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task RegistrarUsuarioInterno_CuandoPersistenciaFallaTrasKeycloak_EjecutaCompensacion()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        ctx.UnitOfWork.ExcepcionAlGuardar = new InvalidOperationException("Fallo simulado de commit");
        var handler = new RegistrarUsuarioInternoCommandHandler(
            ctx.UsuarioRepo,
            ctx.RolRepo,
            ctx.PermisoRepo,
            ctx.ValidadorProgramasSpy,
            ctx.KeycloakSpy,
            ctx.UnitOfWork,
            ctx.UsuarioActual,
            ctx.AuditoriaSpy,
            ctx.EventosSpy,
            ctx.FalloAuditoriaSpy,
            new RegistrarUsuarioInternoCommandValidator(),
            ctx.Reloj);

        // Act
        var accion = () => handler.EjecutarAsync(new RegistrarUsuarioInternoCommand(
            "Ana",
            "Pérez",
            "ana.compensacion@ascenso.org",
            TipoUsuario.Interno,
            Solicitar2FA: true,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolMiembroComite, [_programaA])]));

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();
        ctx.KeycloakSpy.Creaciones.Should().ContainSingle();
        ctx.KeycloakSpy.Desactivaciones.Should().ContainSingle(e => e == "ana.compensacion@ascenso.org");
    }

    [Fact]
    public async Task ListarUsuariosInternosYObtenerPorId_ConFiltros_RetornaPaginadoY404SiNoExiste()
    {
        // Arrange
        var ctx = CrearContextoPruebas();
        var coordinador = SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009660"),
            "coord1@ascenso.org",
            CatalogoRbacSistema.RolCoordinadorPrograma,
            EstadoUsuario.Activo,
            [_programaA]);
        SembrarUsuario(
            ctx,
            Guid.Parse("01950000-0000-7000-8000-000000009661"),
            "finanzas@ascenso.org",
            CatalogoRbacSistema.RolAdminFinanciero,
            EstadoUsuario.PendienteActivacion);

        var listarHandler = new ListarUsuariosInternosQueryHandler(ctx.UsuarioRepo);
        var obtenerHandler = new ObtenerUsuarioInternoQueryHandler(ctx.UsuarioRepo);

        // Act
        var filtrados = await listarHandler.EjecutarAsync(new ListarUsuariosInternosQuery(
            Estado: EstadoUsuario.Activo,
            CodigoRol: CatalogoRbacSistema.RolCoordinadorPrograma,
            ProgramaId: _programaA));
        var detalle = await obtenerHandler.EjecutarAsync(new ObtenerUsuarioInternoQuery(coordinador.Id));
        var inexistenteAccion = () => obtenerHandler.EjecutarAsync(new ObtenerUsuarioInternoQuery(UuidV7.Nuevo(_ahoraUtc)));

        // Assert
        filtrados.TotalRegistros.Should().Be(1);
        filtrados.Elementos.Should().ContainSingle(u => u.Id == coordinador.Id);
        detalle.EmailLogin.Should().Be("coord1@ascenso.org");

        var notFound = (await inexistenteAccion.Should().ThrowAsync<UsuarioNoEncontradoException>()).Which;
        notFound.EstadoHttp.Should().Be(404);
    }

    [Fact]
    public void UsuarioInternoPayloads_CrearSobreIntegracion_SerializaEnCamelCaseYSinSecretos()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo(_ahoraUtc);
        var personaId = UuidV7.Nuevo(_ahoraUtc);
        var eventoCreado = new UsuarioInternoCreadoEvento(
            usuarioId,
            personaId,
            "nuevo@ascenso.org",
            "Nuevo",
            "Coordinador",
            TipoUsuario.Interno,
            EstadoUsuario.PendienteActivacion,
            requiere2FA: true,
            [CatalogoRbacSistema.RolCoordinadorPrograma],
            [_programaA],
            _actorAdminId,
            _ahoraUtc);

        // Act
        var sobre = UsuarioInternoCreadoPayload.CrearSobreIntegracion(eventoCreado);
        var json = JsonSerializer.Serialize(sobre);

        // Assert
        sobre.Producer.Should().Be("ms-plt");
        sobre.AccionEsperada.Should().Be(UsuarioInternoCreadoPayload.AccionEsperadaBienvenidaYAuditoria);
        json.Should().Contain($"\"usuarioId\":\"{usuarioId}\"");
        json.Should().Contain("\"requiere2FA\":true");
        json.Should().NotContain("password");
        json.Should().NotContain("secret");
        json.Should().NotContain("contrasena");
    }

    [Theory]
    [InlineData("Ana123", "Pérez")]
    [InlineData("Ana", "Pérez$")]
    public void RegistrarUsuarioInternoValidator_ConNombresOApellidosInvalidos_Rechaza(string nombres, string apellidos)
    {
        // Arrange
        var validator = new RegistrarUsuarioInternoCommandValidator();
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: nombres,
            Apellidos: apellidos,
            Email: "ana.perez@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(comando.Nombres) || e.PropertyName == nameof(comando.Apellidos));
    }

    [Theory]
    [InlineData("usuario@ascenso.c")]
    [InlineData("pppppp")]
    public void RegistrarUsuarioInternoValidator_ConEmailInvalido_Rechaza(string email)
    {
        // Arrange
        var validator = new RegistrarUsuarioInternoCommandValidator();
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Ana",
            Apellidos: "Pérez",
            Email: email,
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)]);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(comando.Email));
    }

    [Theory]
    [InlineData("pppppp")]
    [InlineData("12345")]
    [InlineData("412+5551234")]
    public void RegistrarUsuarioInternoValidator_ConTelefonoOpcionalInvalido_Rechaza(string telefono)
    {
        // Arrange
        var validator = new RegistrarUsuarioInternoCommandValidator();
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Ana",
            Apellidos: "Pérez",
            Email: "ana.perez@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)],
            Telefono: telefono);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(comando.Telefono));
    }

    [Theory]
    [InlineData("AAAAAAA")]
    [InlineData("---")]
    [InlineData("123")]
    public void RegistrarUsuarioInternoValidator_ConNumeroDocumentoOpcionalInvalido_Rechaza(string numeroDocumento)
    {
        // Arrange
        var validator = new RegistrarUsuarioInternoCommandValidator();
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Ana",
            Apellidos: "Pérez",
            Email: "ana.perez@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)],
            TipoDocumento: "CEDULA",
            NumeroDocumento: numeroDocumento);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == nameof(comando.NumeroDocumento));
    }

    [Theory]
    [InlineData("+58 412 5550194", "CEDULA", "V-28451920")]
    [InlineData("+58 412 5550194", "CEDULA", "28451920")]
    [InlineData("+58 412 5550194", "PASAPORTE", "AB123456")]
    public void RegistrarUsuarioInternoValidator_ConTelefonoYDocumentoOpcionalesValidos_Acepta(
        string telefono,
        string tipoDocumento,
        string numeroDocumento)
    {
        // Arrange
        var validator = new RegistrarUsuarioInternoCommandValidator();
        var comando = new RegistrarUsuarioInternoCommand(
            Nombres: "Ana María",
            Apellidos: "Pérez-López",
            Email: "ana.perez@ascenso.org",
            TipoUsuario: TipoUsuario.Interno,
            Solicitar2FA: false,
            Asignaciones: [new AsignacionRolSolicitudDto(CatalogoRbacSistema.RolAdminFinanciero)],
            Telefono: telefono,
            TipoDocumento: tipoDocumento,
            NumeroDocumento: numeroDocumento);

        // Act
        var resultado = validator.Validate(comando);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    private static RegistrarUsuarioInternoCommandHandler CrearRegistrarHandler(ContextoPruebas ctx)
        => new(
            ctx.UsuarioRepo,
            ctx.RolRepo,
            ctx.PermisoRepo,
            ctx.ValidadorProgramasSpy,
            ctx.KeycloakSpy,
            ctx.UnitOfWork,
            ctx.UsuarioActual,
            ctx.AuditoriaSpy,
            ctx.EventosSpy,
            ctx.FalloAuditoriaSpy,
            new RegistrarUsuarioInternoCommandValidator(),
            ctx.Reloj);

    private static ActualizarAsignacionesUsuarioCommandHandler CrearActualizarAsignacionesHandler(ContextoPruebas ctx)
        => new(
            ctx.UsuarioRepo,
            ctx.RolRepo,
            ctx.PermisoRepo,
            ctx.ValidadorProgramasSpy,
            ctx.KeycloakSpy,
            ctx.UnitOfWork,
            ctx.UsuarioActual,
            ctx.AuditoriaSpy,
            ctx.EventosSpy,
            ctx.FalloAuditoriaSpy,
            new ActualizarAsignacionesUsuarioCommandValidator(),
            ctx.Reloj);

    private static DesactivarUsuarioInternoCommandHandler CrearDesactivarHandler(ContextoPruebas ctx)
        => new(
            ctx.UsuarioRepo,
            ctx.KeycloakSpy,
            ctx.UnitOfWork,
            ctx.UsuarioActual,
            ctx.AuditoriaSpy,
            ctx.EventosSpy,
            ctx.FalloAuditoriaSpy,
            new DesactivarUsuarioInternoCommandValidator(),
            ctx.Reloj);

    private static Usuario SembrarUsuario(
        ContextoPruebas ctx,
        Guid usuarioId,
        string email,
        string codigoRol,
        EstadoUsuario estadoInicial,
        Guid[]? programaIds = null)
    {
        var rol = ctx.RolesPorCodigo[codigoRol];
        var persona = Persona.Crear(
            UuidV7.Nuevo(_ahoraUtc),
            "Nombre",
            "Apellido",
            email,
            null,
            null,
            null,
            _ahoraUtc,
            _actorAdminId);

        var usuario = Usuario.RegistrarInterno(
            usuarioId,
            persona,
            TipoUsuario.Interno,
            solicitar2FA: false,
            [new SolicitudAsignacionRol(rol, programaIds)],
            ctx.CodigosSensibles,
            _actorAdminId,
            _ahoraUtc);

        usuario.VincularKeycloakSubject($"kc-sub-{usuarioId:N}");

        if (estadoInicial == EstadoUsuario.Activo)
        {
            usuario.Activar(_actorAdminId, _ahoraUtc);
        }

        ctx.UsuarioRepo.SembrarDirecto(usuario);
        return usuario;
    }

    private static ContextoPruebas CrearContextoPruebas()
    {
        var reloj = new RelojFijo(_ahoraUtc);
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var roles = CatalogoRbacSistema.CrearRolesSemilla(permisos);
        var codigosSensibles = permisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray();

        var permisoRepo = new FakePermisoRepository(permisos);
        var rolRepo = new FakeRolRepository(roles);
        var usuarioRepo = new FakeUsuarioRepository();
        var unitOfWork = new FakeUnitOfWork(usuarioRepo);
        var usuarioActual = new FakeUsuarioActual(_actorAdminId);
        var validadorProgramas = new SpyValidadorProgramasClient();
        var keycloak = new SpySincronizadorUsuariosKeycloak();
        var auditoria = new SpyPublicadorAuditoria();
        var eventos = new SpyPublicadorEventosPlataforma();
        var falloAuditoria = new SpyRegistradorFalloAuditoria();

        return new ContextoPruebas(
            reloj,
            roles.ToDictionary(r => r.Codigo, StringComparer.Ordinal),
            codigosSensibles,
            permisoRepo,
            rolRepo,
            usuarioRepo,
            unitOfWork,
            usuarioActual,
            validadorProgramas,
            keycloak,
            auditoria,
            eventos,
            falloAuditoria);
    }

    private sealed record ContextoPruebas(
        RelojFijo Reloj,
        Dictionary<string, Rol> RolesPorCodigo,
        string[] CodigosSensibles,
        FakePermisoRepository PermisoRepo,
        FakeRolRepository RolRepo,
        FakeUsuarioRepository UsuarioRepo,
        FakeUnitOfWork UnitOfWork,
        FakeUsuarioActual UsuarioActual,
        SpyValidadorProgramasClient ValidadorProgramasSpy,
        SpySincronizadorUsuariosKeycloak KeycloakSpy,
        SpyPublicadorAuditoria AuditoriaSpy,
        SpyPublicadorEventosPlataforma EventosSpy,
        SpyRegistradorFalloAuditoria FalloAuditoriaSpy);

    private sealed class RelojFijo(DateTimeOffset inicialUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => inicialUtc;
    }

    private sealed class FakeUsuarioActual(Guid usuarioId) : IUsuarioActual
    {
        public bool EstaAutenticado => usuarioId != Guid.Empty;

        public Guid UsuarioId => usuarioId;

        public IReadOnlyCollection<string> Roles => [];

        public IReadOnlyCollection<string> Permisos => [];

        public IReadOnlyCollection<Guid> ProgramaIds => [];

        public Guid? PostulanteId => null;
    }

    private sealed class FakePermisoRepository(IReadOnlyList<Permiso> permisos) : IPermisoRepository
    {
        public Task<IReadOnlyList<Permiso>> ListarTodosAsync(CancellationToken ct = default)
            => Task.FromResult(permisos);

        public Task<IReadOnlyList<Permiso>> ObtenerPorCodigosAsync(
            IReadOnlyCollection<string> codigos,
            CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Permiso>>(permisos.Where(p => codigos.Contains(p.Codigo)).ToArray());

        public Task<IReadOnlyList<string>> ListarCodigosSensiblesAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<string>>(permisos.Where(p => p.EsSensible).Select(p => p.Codigo).ToArray());
    }

    private sealed class FakeRolRepository(IReadOnlyList<Rol> roles) : IRolRepository
    {
        public Task<IReadOnlyList<Rol>> ListarTodosAsync(CancellationToken ct = default) => Task.FromResult(roles);

        public Task<Rol?> ObtenerPorIdAsync(Guid rolId, CancellationToken ct = default)
            => Task.FromResult(roles.FirstOrDefault(r => r.Id == rolId));

        public Task<Rol?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
            => Task.FromResult(roles.FirstOrDefault(r => string.Equals(r.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteConCodigoAsync(string codigo, Guid? excluirRolId = null, CancellationToken ct = default)
            => Task.FromResult(roles.Any(r => string.Equals(r.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteConNombreNormalizadoAsync(
            string nombreNormalizado,
            Guid? excluirRolId = null,
            CancellationToken ct = default)
            => Task.FromResult(roles.Any(r => r.NombreNormalizado == nombreNormalizado));

        public Task<bool> TieneUsuariosAsignadosAsync(Guid rolId, CancellationToken ct = default)
            => Task.FromResult(false);

        public Task AgregarAsync(Rol rol, CancellationToken ct = default) => Task.CompletedTask;

        public void Eliminar(Rol rol)
        {
        }
    }

    private sealed class FakeUsuarioRepository : IUsuarioRepository
    {
        private Dictionary<Guid, Usuario> _usuarios = [];

        public void SembrarDirecto(Usuario usuario) => _usuarios[usuario.Id] = usuario;

        public Dictionary<Guid, Usuario> CrearSnapshot() => new(_usuarios);

        public void RestaurarSnapshot(Dictionary<Guid, Usuario> snapshot) => _usuarios = snapshot;

        public Task<(IReadOnlyList<Usuario> Elementos, int TotalRegistros)> ListarInternosAsync(
            EstadoUsuario? estado = null,
            string? codigoRol = null,
            Guid? programaId = null,
            int pagina = 1,
            int tamanoPagina = 20,
            CancellationToken ct = default)
        {
            var consulta = _usuarios.Values.AsEnumerable();

            if (estado.HasValue)
            {
                consulta = consulta.Where(u => u.Estado == estado.Value);
            }

            if (!string.IsNullOrWhiteSpace(codigoRol))
            {
                consulta = consulta.Where(u => u.PoseeRol(codigoRol));
            }

            if (programaId.HasValue)
            {
                consulta = consulta.Where(u => u.Asignaciones.Any(a => a.ProgramaBecaId == programaId.Value));
            }

            var lista = consulta.OrderBy(u => u.EmailLogin, StringComparer.Ordinal).ToList();
            var paginados = lista.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToArray();
            return Task.FromResult<(IReadOnlyList<Usuario>, int)>((paginados, lista.Count));
        }

        public Task<Usuario?> ObtenerPorIdAsync(Guid usuarioId, CancellationToken ct = default)
            => Task.FromResult(_usuarios.GetValueOrDefault(usuarioId));

        public Task<Usuario?> ObtenerPorEmailNormalizadoAsync(string emailNormalizado, CancellationToken ct = default)
            => Task.FromResult(_usuarios.Values.FirstOrDefault(u => u.EmailNormalizado == emailNormalizado));

        public Task<bool> ExisteConEmailNormalizadoAsync(
            string emailNormalizado,
            Guid? excluirUsuarioId = null,
            CancellationToken ct = default)
            => Task.FromResult(_usuarios.Values.Any(u => u.Id != excluirUsuarioId && u.EmailNormalizado == emailNormalizado));

        public Task<int> ContarActivosConRolAsync(
            string codigoRol,
            Guid? excluirUsuarioId = null,
            CancellationToken ct = default)
            => Task.FromResult(_usuarios.Values.Count(u =>
                u.Id != excluirUsuarioId
                && u.Estado == EstadoUsuario.Activo
                && u.PoseeRol(codigoRol)));

        public Task AgregarAsync(Usuario usuario, CancellationToken ct = default)
        {
            _usuarios[usuario.Id] = usuario;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork(FakeUsuarioRepository usuarioRepo) : IUnitOfWork
    {
        public Exception? ExcepcionAlGuardar { get; set; }

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
        {
            if (ExcepcionAlGuardar is not null)
            {
                throw ExcepcionAlGuardar;
            }

            return Task.FromResult(1);
        }

        public async Task EjecutarEnTransaccionAsync(
            Func<CancellationToken, Task> operacion,
            CancellationToken cancellationToken = default)
        {
            var snapshot = usuarioRepo.CrearSnapshot();
            try
            {
                await operacion(cancellationToken);
            }
            catch
            {
                usuarioRepo.RestaurarSnapshot(snapshot);
                throw;
            }
        }
    }

    private sealed class SpyValidadorProgramasClient : IValidadorProgramasClient
    {
        public Exception? Excepcion { get; set; }

        public List<Guid> ProgramasValidados { get; } = [];

        public Task ValidarExistenciaProgramasAsync(IReadOnlyCollection<Guid> programaIds, CancellationToken ct = default)
        {
            if (Excepcion is not null)
            {
                throw Excepcion;
            }

            ProgramasValidados.AddRange(programaIds);
            return Task.CompletedTask;
        }
    }

    private sealed class SpySincronizadorUsuariosKeycloak : ISincronizadorUsuariosKeycloak
    {
        public Exception? Excepcion { get; set; }

        public List<SolicitudCreacionUsuarioKeycloak> Creaciones { get; } = [];

        public List<SolicitudActualizacionUsuarioKeycloak> Actualizaciones { get; } = [];

        public List<string> Desactivaciones { get; } = [];

        public List<string> Activaciones { get; } = [];

        public Task<ResultadoUsuarioKeycloak> CrearUsuarioAsync(
            SolicitudCreacionUsuarioKeycloak solicitud,
            CancellationToken ct = default)
        {
            if (Excepcion is not null)
            {
                throw Excepcion;
            }

            Creaciones.Add(solicitud);
            return Task.FromResult(new ResultadoUsuarioKeycloak($"kc-sub-{solicitud.UsuarioPlataformaId:N}"));
        }

        public Task ActualizarUsuarioAsync(
            SolicitudActualizacionUsuarioKeycloak solicitud,
            CancellationToken ct = default)
        {
            if (Excepcion is not null)
            {
                throw Excepcion;
            }

            Actualizaciones.Add(solicitud);
            return Task.CompletedTask;
        }

        public Task DesactivarUsuarioAsync(string? keycloakSubjectId, string email, CancellationToken ct = default)
        {
            Desactivaciones.Add(email);
            return Task.CompletedTask;
        }

        public Task ActivarUsuarioAsync(string? keycloakSubjectId, string email, CancellationToken ct = default)
        {
            Activaciones.Add(email);
            return Task.CompletedTask;
        }

        public Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(
            Guid postulanteId,
            string codigoRol,
            CancellationToken ct = default)
            => Task.FromResult(ResultadoAsignacionRolExterno.Asignado);
    }

    private sealed class SpyPublicadorAuditoria : IPublicadorAuditoria
    {
        public List<EventoAuditoriaPlataforma> Eventos { get; } = [];

        public Task PublicarEventoAsync(EventoAuditoriaPlataforma evento, CancellationToken cancellationToken = default)
        {
            Eventos.Add(evento);
            return Task.CompletedTask;
        }
    }

    private sealed class SpyPublicadorEventosPlataforma : IPublicadorEventosPlataforma
    {
        public List<UsuarioInternoCreadoEvento> UsuariosCreados { get; } = [];

        public List<UsuarioInternoRolesActualizadosEvento> RolesActualizados { get; } = [];

        public List<UsuarioInternoDesactivadoEvento> UsuariosDesactivados { get; } = [];

        public List<UsuarioInternoActivadoEvento> UsuariosActivados { get; } = [];

        public Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default)
        {
            UsuariosCreados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarUsuarioInternoRolesActualizadosAsync(
            UsuarioInternoRolesActualizadosEvento evento,
            CancellationToken ct = default)
        {
            RolesActualizados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarUsuarioInternoDesactivadoAsync(
            UsuarioInternoDesactivadoEvento evento,
            CancellationToken ct = default)
        {
            UsuariosDesactivados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarUsuarioInternoActivadoAsync(
            UsuarioInternoActivadoEvento evento,
            CancellationToken ct = default)
        {
            UsuariosActivados.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarConsultaCreadaAsync(ConsultaCreadaEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarMensajeConsultaEnviadoAsync(MensajeConsultaEnviadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarConsultaCerradaAsync(ConsultaCerradaEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarPeriodoAcademicoCreadoAsync(
            PeriodoAcademicoCreadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarPeriodoAcademicoActualizadoAsync(
            PeriodoAcademicoActualizadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarPeriodoAcademicoActivadoAsync(
            PeriodoAcademicoActivadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;
    }

    private sealed class SpyRegistradorFalloAuditoria : IRegistradorFalloAuditoria
    {
        public void RegistrarErrorPublicacion(string accion, Guid entidadId, Exception excepcion)
        {
        }
    }
}

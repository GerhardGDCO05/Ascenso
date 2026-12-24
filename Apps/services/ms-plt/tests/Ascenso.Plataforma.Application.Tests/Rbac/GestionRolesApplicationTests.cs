using System.Text.Json;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;
using Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarPermisos;
using Ascenso.Plataforma.Application.Rbac.Consultas.ListarRoles;
using Ascenso.Plataforma.Application.Rbac.Consultas.ObtenerRol;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentAssertions;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Tests.Rbac;

public sealed class GestionRolesApplicationTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 22, 30, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009101");

    [Fact]
    public async Task CrearRol_ConDatosYPermisosValidos_PersisteSincronizaKeycloakYPublicaAuditoriaYEvento()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        var comando = new CrearRolCommand(
            Codigo: null,
            Nombre: "Asistente de Seguimiento",
            Descripcion: "Soporte operativo a becarios y postulantes",
            Exige2FA: true,
            PermisosCodigos:
            [
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
            ]);

        // Act
        var resultado = await handler.EjecutarAsync(comando);

        // Assert
        resultado.Codigo.Should().Be("ASISTENTE_DE_SEGUIMIENTO");
        resultado.Nombre.Should().Be("Asistente de Seguimiento");
        resultado.EsSistema.Should().BeFalse();
        resultado.Exige2FA.Should().BeTrue();
        resultado.Version.Should().Be(1);
        resultado.PermisosCodigos.Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);

        var rolPersistido = await contexto.RolRepo.ObtenerPorIdAsync(resultado.Id);
        rolPersistido.Should().NotBeNull();

        contexto.KeycloakSpy.RolesSincronizados.Should().ContainSingle(s =>
            s.CodigoRol == "ASISTENTE_DE_SEGUIMIENTO"
            && s.Exige2FA
            && !s.RequiereRevocacionSesiones
            && s.PermisosCodigos.Count == 2);

        contexto.AuditoriaSpy.Eventos.Should().ContainSingle(e =>
            e.Accion == "ROL_PERMISOS_ACTUALIZADO"
            && e.EntidadTipo == "Rol"
            && e.EntidadId == resultado.Id
            && e.UsuarioActorId == _actorId);

        contexto.EventosSpy.EventosRol.Should().ContainSingle(e =>
            e.RolId == resultado.Id
            && e.TipoOperacion == RolPermisosActualizadoEvento.OperacionCreado
            && e.PermisosAgregados.Count == 2);
    }

    [Fact]
    public async Task CrearRol_ConNombreDuplicado_LanzaRolDuplicadoExceptionYSinEfectosSecundarios()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        var comando = new CrearRolCommand(
            Codigo: "DIRECCION_COPIA",
            Nombre: "  dirección ",
            Descripcion: "Duplicado case-insensitive",
            Exige2FA: true,
            PermisosCodigos: [CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RolDuplicadoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(RolDuplicadoException.CodigoError);
        contexto.KeycloakSpy.RolesSincronizados.Should().BeEmpty();
        contexto.AuditoriaSpy.Eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task CrearRol_ConPermisoInexistente_LanzaPermisosInvalidosException()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        var comando = new CrearRolCommand(
            Codigo: "ROL_INVALIDO",
            Nombre: "Rol con permiso inválido",
            Descripcion: "No existe en catálogo",
            Exige2FA: false,
            PermisosCodigos: ["modulo:permiso_inexistente"]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<PermisosInvalidosException>()).Which;
        excepcion.EstadoHttp.Should().Be(400);
        excepcion.Codigo.Should().Be(PermisosInvalidosException.CodigoError);
        excepcion.CodigosInvalidos.Should().Equal("modulo:permiso_inexistente");
        contexto.KeycloakSpy.RolesSincronizados.Should().BeEmpty();
    }

    [Fact]
    public async Task CrearRol_ConListaDePermisosVacia_LanzaValidationException()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        var comando = new CrearRolCommand(
            Codigo: "ROL_VACIO",
            Nombre: "Rol Vacío",
            Descripcion: "Sin permisos",
            Exige2FA: false,
            PermisosCodigos: []);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().Contain(e => e.ErrorCode == CrearRolCommandValidator.CodigoPermisosRequeridos);
    }

    [Fact]
    public async Task ActualizarRol_RevocandoPermisoSensible_PropagaRevocacionSesionesADominioKeycloakYEventos()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rolInicial = CrearRolPersonalizadoEnRepo(
            contexto,
            "ANALISTA_BECAS",
            "Analista Becas",
            [CatalogoRbacSistema.PermisoDesembolsosConfirmar, CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        var handler = new ActualizarRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new ActualizarRolCommandValidator(),
            contexto.Reloj);

        contexto.Reloj.Avanzar(TimeSpan.FromMinutes(10));

        var comando = new ActualizarRolCommand(
            RolId: rolInicial.Id,
            Nombre: "Analista de Seguimiento",
            Descripcion: "Se retira confirmación de desembolsos y se agrega mensajería",
            Exige2FA: true,
            PermisosCodigos:
            [
                CatalogoRbacSistema.PermisoConvocatoriasLeer,
                CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
            ],
            VersionEsperada: 1);

        // Act
        var actualizado = await handler.EjecutarAsync(comando);

        // Assert
        actualizado.Version.Should().Be(2);
        actualizado.Nombre.Should().Be("Analista de Seguimiento");
        actualizado.PermisosCodigos.Should().Equal(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);

        contexto.KeycloakSpy.RolesSincronizados.Should().ContainSingle(s =>
            s.CodigoRol == "ANALISTA_BECAS"
            && s.RequiereRevocacionSesiones);

        var evento = contexto.EventosSpy.EventosRol.Should().ContainSingle().Subject;
        evento.RequiereRevocacionSesiones.Should().BeTrue();
        evento.PermisosAgregados.Should().Equal(CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);
        evento.PermisosRevocados.Should().Equal(CatalogoRbacSistema.PermisoDesembolsosConfirmar);
        contexto.AuditoriaSpy.Eventos.Should().ContainSingle();
    }

    [Fact]
    public async Task ActualizarRol_ConVersionEsperadaObsoleta_LanzaExcepcionConflictoConcurrencia()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rol = CrearRolPersonalizadoEnRepo(
            contexto,
            "OPERADOR_CALENDARIO",
            "Operador Calendario",
            [CatalogoRbacSistema.PermisoCalendarioGestionar]);

        var handler = new ActualizarRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new ActualizarRolCommandValidator(),
            contexto.Reloj);

        var comando = new ActualizarRolCommand(
            RolId: rol.Id,
            Nombre: "Operador Calendario Editado",
            Descripcion: "Versión obsoleta",
            Exige2FA: false,
            PermisosCodigos: [CatalogoRbacSistema.PermisoCalendarioGestionar],
            VersionEsperada: 99);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);
        contexto.KeycloakSpy.RolesSincronizados.Should().BeEmpty();
    }

    [Fact]
    public async Task ActualizarRol_CuandoUnitOfWorkDetectaConcurrencia_PropagaExcepcionConflictoConcurrenciaSinPublicarEventos()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rol = CrearRolPersonalizadoEnRepo(
            contexto,
            "OPERADOR_CONCURRENTE",
            "Operador Concurrente",
            [CatalogoRbacSistema.PermisoCalendarioGestionar]);

        contexto.UnitOfWork.ExcepcionAlGuardar = new ExcepcionConflictoConcurrencia();

        var handler = new ActualizarRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new ActualizarRolCommandValidator(),
            contexto.Reloj);

        var comando = new ActualizarRolCommand(
            RolId: rol.Id,
            Nombre: "Operador Concurrente 2",
            Descripcion: "Conflicto DB",
            Exige2FA: false,
            PermisosCodigos: [CatalogoRbacSistema.PermisoCalendarioGestionar],
            VersionEsperada: 1);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        contexto.KeycloakSpy.RolesSincronizados.Should().HaveCount(2);
        contexto.KeycloakSpy.RolesSincronizados[^1].NombreRol.Should().Be("Operador Concurrente");
        contexto.KeycloakSpy.RolesSincronizados[^1].PermisosCodigos
            .Should().Equal(CatalogoRbacSistema.PermisoCalendarioGestionar);
        contexto.AuditoriaSpy.Eventos.Should().BeEmpty();
        contexto.EventosSpy.EventosRol.Should().BeEmpty();
    }

    [Fact]
    public async Task EliminarRol_SobreRolDeSistema_LanzaRolSistemaProtegidoExceptionSinEliminar()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rolDireccion = (await contexto.RolRepo.ObtenerPorCodigoAsync(CatalogoRbacSistema.RolDireccion))!;
        var handler = new EliminarRolCommandHandler(
            contexto.RolRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new EliminarRolCommandValidator(),
            contexto.Reloj);

        // Act
        var accion = () => handler.EjecutarAsync(new EliminarRolCommand(rolDireccion.Id));

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RolSistemaProtegidoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(RolSistemaProtegidoException.CodigoError);
        (await contexto.RolRepo.ObtenerPorIdAsync(rolDireccion.Id)).Should().NotBeNull();
        contexto.KeycloakSpy.CodigosEliminados.Should().BeEmpty();
    }

    [Fact]
    public async Task EliminarRol_SobreRolPersonalizado_EliminaDeRepoKeycloakYPublicaEventos()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rol = CrearRolPersonalizadoEnRepo(
            contexto,
            "ROL_TEMPORAL",
            "Rol Temporal",
            [CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        var handler = new EliminarRolCommandHandler(
            contexto.RolRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new EliminarRolCommandValidator(),
            contexto.Reloj);

        // Act
        await handler.EjecutarAsync(new EliminarRolCommand(rol.Id));

        // Assert
        (await contexto.RolRepo.ObtenerPorIdAsync(rol.Id)).Should().BeNull();
        contexto.KeycloakSpy.CodigosEliminados.Should().Equal("ROL_TEMPORAL");
        contexto.AuditoriaSpy.Eventos.Should().ContainSingle();
        contexto.EventosSpy.EventosRol.Should().ContainSingle(e =>
            e.TipoOperacion == RolPermisosActualizadoEvento.OperacionEliminado
            && e.RequiereRevocacionSesiones);
    }

    [Fact]
    public async Task CrearRol_CuandoKeycloakFalla_LanzaDependenciaNoDisponibleSinPersistirNiPublicarEventos()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        contexto.KeycloakSpy.ExcepcionAlSincronizar = new DependenciaNoDisponibleException(
            "Keycloak Admin no disponible.");

        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        var comando = new CrearRolCommand(
            Codigo: "ROL_FAIL_CLOSED",
            Nombre: "Rol Fail Closed",
            Descripcion: "Debe revertirse si Keycloak falla",
            Exige2FA: true,
            PermisosCodigos: [CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        // Act
        var accion = () => handler.EjecutarAsync(comando);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<DependenciaNoDisponibleException>()).Which;
        excepcion.EstadoHttp.Should().Be(503);
        (await contexto.RolRepo.ObtenerPorCodigoAsync("ROL_FAIL_CLOSED")).Should().BeNull();
        contexto.AuditoriaSpy.Eventos.Should().BeEmpty();
        contexto.EventosSpy.EventosRol.Should().BeEmpty();
    }

    [Fact]
    public async Task EliminarRol_ConUsuariosAsignados_LanzaRolEnUsoSinInvocarKeycloak()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rol = CrearRolPersonalizadoEnRepo(
            contexto,
            "ROL_ASIGNADO",
            "Rol Asignado",
            [CatalogoRbacSistema.PermisoConvocatoriasLeer]);
        contexto.RolRepo.RolesConUsuarios.Add(rol.Id);

        var handler = new EliminarRolCommandHandler(
            contexto.RolRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new EliminarRolCommandValidator(),
            contexto.Reloj);

        // Act
        var accion = () => handler.EjecutarAsync(new EliminarRolCommand(rol.Id));

        // Assert
        await accion.Should().ThrowAsync<RolEnUsoException>();
        contexto.KeycloakSpy.CodigosEliminados.Should().BeEmpty();
        (await contexto.RolRepo.ObtenerPorIdAsync(rol.Id)).Should().NotBeNull();
    }

    [Fact]
    public async Task CrearRol_CuandoPersistenciaFallaTrasKeycloak_CompensaEliminandoRol()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        contexto.UnitOfWork.ExcepcionAlGuardar = new InvalidOperationException("Fallo simulado de BD");

        var handler = new CrearRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new CrearRolCommandValidator(),
            contexto.Reloj);

        // Act
        var accion = () => handler.EjecutarAsync(new CrearRolCommand(
            Codigo: "ROL_COMPENSAR",
            Nombre: "Rol Compensar",
            Descripcion: "Debe compensarse en Keycloak si BD falla",
            Exige2FA: true,
            PermisosCodigos: [CatalogoRbacSistema.PermisoConvocatoriasLeer]));

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();
        contexto.KeycloakSpy.RolesSincronizados.Should().ContainSingle(r => r.CodigoRol == "ROL_COMPENSAR");
        contexto.KeycloakSpy.CodigosEliminados.Should().ContainSingle(c => c == "ROL_COMPENSAR");
    }

    [Fact]
    public async Task ActualizarRol_CuandoPersistenciaFallaTrasKeycloak_CompensaConSnapshotAnterior()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var rol = CrearRolPersonalizadoEnRepo(
            contexto,
            "ROL_COMPENSAR_UPD",
            "Rol Original",
            [CatalogoRbacSistema.PermisoConvocatoriasLeer]);
        contexto.UnitOfWork.ExcepcionAlGuardar = new InvalidOperationException("Fallo simulado de BD");

        var handler = new ActualizarRolCommandHandler(
            contexto.RolRepo,
            contexto.PermisoRepo,
            contexto.KeycloakSpy,
            contexto.UnitOfWork,
            contexto.UsuarioActual,
            contexto.AuditoriaSpy,
            contexto.EventosSpy,
            contexto.FalloAuditoriaSpy,
            new ActualizarRolCommandValidator(),
            contexto.Reloj);

        // Act
        var accion = () => handler.EjecutarAsync(new ActualizarRolCommand(
            rol.Id,
            "Rol Editado",
            "Nueva desc",
            true,
            [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoProgramasLeer],
            rol.Version));

        // Assert
        await accion.Should().ThrowAsync<InvalidOperationException>();
        contexto.KeycloakSpy.RolesSincronizados.Should().HaveCount(2);
        contexto.KeycloakSpy.RolesSincronizados[^1].NombreRol.Should().Be("Rol Original");
        contexto.KeycloakSpy.RolesSincronizados[^1].PermisosCodigos
            .Should().Equal(CatalogoRbacSistema.PermisoConvocatoriasLeer);
    }

    [Fact]
    public async Task ConsultasRbac_ListarPermisosRolesYObtenerPorId_RetornanDtosEsperadosY404SiNoExiste()
    {
        // Arrange
        var contexto = CrearContextoPruebas();
        var listarPermisos = new ListarPermisosQueryHandler(contexto.PermisoRepo);
        var listarRoles = new ListarRolesQueryHandler(contexto.RolRepo);
        var obtenerRol = new ObtenerRolQueryHandler(contexto.RolRepo);

        var direccion = (await contexto.RolRepo.ObtenerPorCodigoAsync(CatalogoRbacSistema.RolDireccion))!;

        // Act
        var permisos = await listarPermisos.EjecutarAsync();
        var roles = await listarRoles.EjecutarAsync();
        var detalleDireccion = await obtenerRol.EjecutarAsync(new ObtenerRolQuery(direccion.Id));
        var accionInexistente = () => obtenerRol.EjecutarAsync(new ObtenerRolQuery(UuidV7.Nuevo(_ahoraUtc)));

        // Assert
        permisos.Should().HaveCount(38);
        roles.Should().HaveCount(9);
        detalleDireccion.Codigo.Should().Be(CatalogoRbacSistema.RolDireccion);
        detalleDireccion.Exige2FA.Should().BeTrue();
        detalleDireccion.PermisosCodigos.Should().Contain(CatalogoRbacSistema.PermisoRolesGestionar);

        var notFound = (await accionInexistente.Should().ThrowAsync<RolNoEncontradoException>()).Which;
        notFound.EstadoHttp.Should().Be(404);
    }

    [Fact]
    public void RolPermisosActualizadoPayload_CrearSobreIntegracion_SerializaEnCamelCaseYSinSecretos()
    {
        // Arrange
        var rolId = UuidV7.Nuevo(_ahoraUtc);
        var evento = new RolPermisosActualizadoEvento(
            rolId,
            "ASISTENTE_SEGUIMIENTO",
            "Asistente de Seguimiento",
            RolPermisosActualizadoEvento.OperacionActualizado,
            _actorId,
            versionAgregado: 2,
            permisosAntes: [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoRubricasGestionar],
            permisosDespues: [CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoMensajeriaAtenderBecas],
            permisosAgregados: [CatalogoRbacSistema.PermisoMensajeriaAtenderBecas],
            permisosRevocados: [CatalogoRbacSistema.PermisoRubricasGestionar],
            requiereRevocacionSesiones: true,
            fechaCambio: _ahoraUtc);

        // Act
        var sobre = RolPermisosActualizadoPayload.CrearSobreIntegracion(evento);
        var json = JsonSerializer.Serialize(sobre);

        // Assert
        sobre.Producer.Should().Be("ms-plt");
        sobre.AccionEsperada.Should().Be("REGISTRAR_AUDITORIA_ROL_PERMISOS");
        sobre.AggregateId.Should().Be(rolId);
        sobre.AggregateVersion.Should().Be(2);

        json.Should().Contain($"\"rolId\":\"{rolId}\"");
        json.Should().Contain("\"codigoRol\":\"ASISTENTE_SEGUIMIENTO\"");
        json.Should().Contain("\"requiereRevocacionSesiones\":true");
        json.Should().Contain("\"permisosRevocados\":[\"rubricas:gestionar\"]");
        json.Should().NotContain("password");
        json.Should().NotContain("secret");
        json.Should().NotContain("token");
    }

    private static Rol CrearRolPersonalizadoEnRepo(
        ContextoPruebas contexto,
        string codigo,
        string nombre,
        params string[] permisosCodigos)
    {
        var permisos = permisosCodigos
            .Select(c => CatalogoRbacSistema.CrearPermisosSemilla().Single(p => p.Codigo == c))
            .ToArray();

        var rol = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo,
            nombre,
            "Rol de prueba",
            exige2FA: true,
            permisos,
            _actorId,
            _ahoraUtc);

        contexto.RolRepo.SembrarDirecto(rol);
        return rol;
    }

    private static ContextoPruebas CrearContextoPruebas()
    {
        var reloj = new RelojFijo(_ahoraUtc);
        var permisos = CatalogoRbacSistema.CrearPermisosSemilla();
        var rolesSistema = CatalogoRbacSistema.CrearRolesSemilla(permisos);

        var permisoRepo = new FakePermisoRepository(permisos);
        var rolRepo = new FakeRolRepository(rolesSistema);
        var unitOfWork = new FakeUnitOfWork(rolRepo);
        var usuarioActual = new FakeUsuarioActual(_actorId);
        var keycloakSpy = new SpySincronizadorRolesKeycloak();
        var auditoriaSpy = new SpyPublicadorAuditoria();
        var eventosSpy = new SpyPublicadorEventosPlataforma();
        var falloAuditoriaSpy = new SpyRegistradorFalloAuditoria();

        return new ContextoPruebas(
            reloj,
            permisoRepo,
            rolRepo,
            unitOfWork,
            usuarioActual,
            keycloakSpy,
            auditoriaSpy,
            eventosSpy,
            falloAuditoriaSpy);
    }

    private sealed record ContextoPruebas(
        RelojFijo Reloj,
        FakePermisoRepository PermisoRepo,
        FakeRolRepository RolRepo,
        FakeUnitOfWork UnitOfWork,
        FakeUsuarioActual UsuarioActual,
        SpySincronizadorRolesKeycloak KeycloakSpy,
        SpyPublicadorAuditoria AuditoriaSpy,
        SpyPublicadorEventosPlataforma EventosSpy,
        SpyRegistradorFalloAuditoria FalloAuditoriaSpy);

    private sealed class RelojFijo(DateTimeOffset inicialUtc) : TimeProvider
    {
        private DateTimeOffset _ahoraUtc = inicialUtc;

        public override DateTimeOffset GetUtcNow() => _ahoraUtc;

        public void Avanzar(TimeSpan incremento) => _ahoraUtc = _ahoraUtc.Add(incremento);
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
        {
            var conjunto = codigos.ToHashSet(StringComparer.Ordinal);
            IReadOnlyList<Permiso> encontrados = permisos.Where(p => conjunto.Contains(p.Codigo)).ToArray();
            return Task.FromResult(encontrados);
        }

        public Task<IReadOnlyList<string>> ListarCodigosSensiblesAsync(CancellationToken ct = default)
        {
            IReadOnlyList<string> sensibles = permisos
                .Where(p => p.EsSensible)
                .Select(p => p.Codigo)
                .ToArray();
            return Task.FromResult(sensibles);
        }
    }

    private sealed class FakeRolRepository(IReadOnlyList<Rol> iniciales) : IRolRepository
    {
        private Dictionary<Guid, Rol> _roles = iniciales.ToDictionary(r => r.Id);

        public HashSet<Guid> RolesConUsuarios { get; } = [];

        public void SembrarDirecto(Rol rol) => _roles[rol.Id] = rol;

        public Dictionary<Guid, Rol> CrearSnapshot() => new(_roles);

        public void RestaurarSnapshot(Dictionary<Guid, Rol> snapshot) => _roles = snapshot;

        public Task<IReadOnlyList<Rol>> ListarTodosAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Rol>>(_roles.Values.ToArray());

        public Task<Rol?> ObtenerPorIdAsync(Guid rolId, CancellationToken ct = default)
            => Task.FromResult(_roles.GetValueOrDefault(rolId));

        public Task<Rol?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default)
            => Task.FromResult(_roles.Values.FirstOrDefault(r =>
                string.Equals(r.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteConCodigoAsync(string codigo, Guid? excluirRolId = null, CancellationToken ct = default)
            => Task.FromResult(_roles.Values.Any(r =>
                r.Id != excluirRolId
                && string.Equals(r.Codigo, codigo, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> ExisteConNombreNormalizadoAsync(
            string nombreNormalizado,
            Guid? excluirRolId = null,
            CancellationToken ct = default)
            => Task.FromResult(_roles.Values.Any(r =>
                r.Id != excluirRolId
                && string.Equals(r.NombreNormalizado, nombreNormalizado, StringComparison.Ordinal)));

        public Task<bool> TieneUsuariosAsignadosAsync(Guid rolId, CancellationToken ct = default)
            => Task.FromResult(RolesConUsuarios.Contains(rolId));

        public Task AgregarAsync(Rol rol, CancellationToken ct = default)
        {
            _roles[rol.Id] = rol;
            return Task.CompletedTask;
        }

        public void Eliminar(Rol rol) => _roles.Remove(rol.Id);
    }

    private sealed class FakeUnitOfWork(FakeRolRepository rolRepo) : IUnitOfWork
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
            var snapshot = rolRepo.CrearSnapshot();
            try
            {
                await operacion(cancellationToken);
            }
            catch
            {
                rolRepo.RestaurarSnapshot(snapshot);
                throw;
            }
        }
    }

    private sealed class SpySincronizadorRolesKeycloak : ISincronizadorRolesKeycloak
    {
        public Exception? ExcepcionAlSincronizar { get; set; }

        public List<SolicitudSincronizacionRolKeycloak> RolesSincronizados { get; } = [];

        public List<string> CodigosEliminados { get; } = [];

        public Task SincronizarRolAsync(SolicitudSincronizacionRolKeycloak solicitud, CancellationToken ct = default)
        {
            if (ExcepcionAlSincronizar is not null)
            {
                throw ExcepcionAlSincronizar;
            }

            RolesSincronizados.Add(solicitud);
            return Task.CompletedTask;
        }

        public Task EliminarRolAsync(string codigoRol, CancellationToken ct = default)
        {
            CodigosEliminados.Add(codigoRol);
            return Task.CompletedTask;
        }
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
        public List<RolPermisosActualizadoEvento> EventosRol { get; } = [];

        public Task PublicarRolPermisosActualizadoAsync(RolPermisosActualizadoEvento evento, CancellationToken ct = default)
        {
            EventosRol.Add(evento);
            return Task.CompletedTask;
        }

        public Task PublicarUsuarioInternoCreadoAsync(UsuarioInternoCreadoEvento evento, CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoRolesActualizadosAsync(
            UsuarioInternoRolesActualizadosEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoDesactivadoAsync(
            UsuarioInternoDesactivadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

        public Task PublicarUsuarioInternoActivadoAsync(
            UsuarioInternoActivadoEvento evento,
            CancellationToken ct = default)
            => Task.CompletedTask;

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

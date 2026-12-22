using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RbacPostgreSqlTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 12, 15, 22, 40, 0, TimeSpan.Zero);
    private static readonly Guid _actorId = Guid.Parse("01950000-0000-7000-8000-000000009201");

    private readonly PostgreSqlFixture _fixture;

    public RbacPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task InicializadorSemillaRbac_AlEjecutarseDosVeces_EsIdempotenteYSembra31PermisosY9RolesBase()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();

        // Act
        await InicializadorSemillaRbac.SembrarAsync(contexto);
        await InicializadorSemillaRbac.SembrarAsync(contexto);

        // Assert
        var totalPermisos = await contexto.Permisos.CountAsync();
        var rolesSistema = await contexto.Roles.Where(r => r.EsSistema).ToListAsync();

        totalPermisos.Should().Be(31);
        rolesSistema.Should().HaveCount(9);
        rolesSistema.Count(r => r.Exige2FA).Should().Be(6);
        rolesSistema.Count(r => !r.Exige2FA).Should().Be(3);
    }

    [Fact]
    public async Task ArranqueApi_ConBaseDeDatosVacia_SiembraPermisosYRolesBaseAutomaticamente()
    {
        // Arrange
        await using (var ctxLimpieza = _fixture.CrearContexto())
        {
            await ctxLimpieza.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE plataforma.roles_permisos, plataforma.asignaciones_roles, plataforma.roles, plataforma.permisos CASCADE;");
        }

        await using var fabrica = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:Plataforma", _fixture.CadenaConexion);
                builder.UseSetting("BaseDatos:MigrarAlIniciar", "true");
                builder.UseSetting("Rbac:SembrarAlIniciar", "true");
                builder.UseSetting("Hangfire:Habilitado", "false");
                builder.UseSetting("Mensajeria:Habilitada", "false");
                builder.UseSetting("KeycloakAdmin:Habilitado", "false");
                builder.UseSetting("ServiciosExternos:Programas:Habilitado", "false");
                builder.UseSetting("ServiciosExternos:Postulaciones:Habilitado", "false");
                builder.UseSetting("ServiciosExternos:Becas:Habilitado", "false");
            });

        // Act
        using var cliente = fabrica.CreateClient();
        var respuesta = await cliente.GetAsync("/health");

        // Assert
        respuesta.EnsureSuccessStatusCode();

        await using var ctxVerificacion = _fixture.CrearContexto();
        var totalPermisos = await ctxVerificacion.Permisos.CountAsync();
        var totalRolesSistema = await ctxVerificacion.Roles.CountAsync(r => r.EsSistema);

        totalPermisos.Should().Be(CatalogoRbacSistema.CrearPermisosSemilla().Count);
        totalRolesSistema.Should().Be(9);
    }

    [Fact]
    public async Task InicializadorSemillaRbac_ConCatalogoPrevioSinActivarPeriodo_LoAgregaADireccionYPreservaRevocacionesPrevias()
    {
        // Arrange: simular estado previo a HU 38.2 (sin calendario:activar_periodo y con una revocación configurable en ADMIN_FINANCIERO)
        await using (var ctxBase = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctxBase);
            await ctxBase.Database.ExecuteSqlRawAsync(
                """
                DELETE FROM plataforma.roles_permisos rp
                USING plataforma.permisos p
                WHERE rp.permiso_id = p.id
                  AND p.codigo = 'calendario:activar_periodo';

                DELETE FROM plataforma.permisos
                WHERE codigo = 'calendario:activar_periodo';

                DELETE FROM plataforma.roles_permisos rp
                USING plataforma.roles r, plataforma.permisos p
                WHERE rp.rol_id = r.id
                  AND rp.permiso_id = p.id
                  AND r.codigo = 'ADMIN_FINANCIERO'
                  AND p.codigo = 'calendario:gestionar';
                """);
        }

        // Act
        await using (var ctxSiembra = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctxSiembra);
            await InicializadorSemillaRbac.SembrarAsync(ctxSiembra);
        }

        // Assert
        await using var ctxVerificacion = _fixture.CrearContexto();
        var direccion = await ctxVerificacion.Roles
            .Include(r => r.Permisos)
            .SingleAsync(r => r.Codigo == CatalogoRbacSistema.RolDireccion);
        var coordinador = await ctxVerificacion.Roles
            .Include(r => r.Permisos)
            .SingleAsync(r => r.Codigo == CatalogoRbacSistema.RolCoordinadorPrograma);
        var finanzas = await ctxVerificacion.Roles
            .Include(r => r.Permisos)
            .SingleAsync(r => r.Codigo == CatalogoRbacSistema.RolAdminFinanciero);

        direccion.Permisos.Select(p => p.CodigoPermiso)
            .Should().Contain(CatalogoRbacSistema.PermisoCalendarioActivarPeriodo);
        coordinador.Permisos.Select(p => p.CodigoPermiso)
            .Should().NotContain(CatalogoRbacSistema.PermisoCalendarioActivarPeriodo);
        finanzas.Permisos.Select(p => p.CodigoPermiso)
            .Should().NotContain(CatalogoRbacSistema.PermisoCalendarioGestionar);

        var permisoGestionar = await ctxVerificacion.Permisos
            .SingleAsync(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioGestionar);
        finanzas.AsegurarPermisoSemilla(permisoGestionar, CatalogoRbacSistema.FechaSemillaUtc);
        await ctxVerificacion.SaveChangesAsync();
    }

    // PBAC Evaluaciones (RF-37 / RN-PLT-02): Evolución idempotente desde 26 a 31 permisos preservando revocaciones previas.
    [Fact]
    public async Task InicializadorSemillaRbac_ConCatalogoPrevioDe26Permisos_Agrega5PermisosEvaluacionesPropagaSegunMatrizYPreservaRevocacionesPrevias()
    {
        // Arrange: simular BD previa con 26 permisos (sin los 5 nuevos de evaluaciones) y una revocación legítima en ADMIN_FINANCIERO
        string[] nuevosPermisosEvaluaciones =
        [
            CatalogoRbacSistema.PermisoComitesGestionar,
            CatalogoRbacSistema.PermisoAsignacionesAutorizarExcepcion,
            CatalogoRbacSistema.PermisoEvaluacionesLeerResultados,
            CatalogoRbacSistema.PermisoEvaluacionesConsolidar,
            CatalogoRbacSistema.PermisoConflictosInteresGestionar
        ];

        await using (var ctxBase = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctxBase);
            await ctxBase.Database.ExecuteSqlRawAsync(
                """
                DELETE FROM plataforma.roles_permisos rp
                USING plataforma.permisos p
                WHERE rp.permiso_id = p.id
                  AND p.codigo IN (
                    'comites:gestionar',
                    'asignaciones:autorizar_excepcion',
                    'evaluaciones:leer_resultados',
                    'evaluaciones:consolidar',
                    'conflictos_interes:gestionar'
                  );

                DELETE FROM plataforma.permisos
                WHERE codigo IN (
                    'comites:gestionar',
                    'asignaciones:autorizar_excepcion',
                    'evaluaciones:leer_resultados',
                    'evaluaciones:consolidar',
                    'conflictos_interes:gestionar'
                );

                DELETE FROM plataforma.roles_permisos rp
                USING plataforma.roles r, plataforma.permisos p
                WHERE rp.rol_id = r.id
                  AND rp.permiso_id = p.id
                  AND r.codigo = 'ADMIN_FINANCIERO'
                  AND p.codigo = 'calendario:gestionar';
                """);
        }

        // Act
        await using (var ctxSiembra = _fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctxSiembra);
            await InicializadorSemillaRbac.SembrarAsync(ctxSiembra);
        }

        // Assert
        await using var ctxVerificacion = _fixture.CrearContexto();
        var totalPermisos = await ctxVerificacion.Permisos.CountAsync();
        totalPermisos.Should().Be(31);

        var rolesSistema = await ctxVerificacion.Roles
            .Include(r => r.Permisos)
            .Where(r => r.EsSistema)
            .ToDictionaryAsync(r => r.Codigo, StringComparer.Ordinal);

        rolesSistema[CatalogoRbacSistema.RolCoordinadorPrograma].Permisos
            .Select(p => p.CodigoPermiso)
            .Should().Contain(nuevosPermisosEvaluaciones);

        var permisosDireccion = rolesSistema[CatalogoRbacSistema.RolDireccion].Permisos
            .Select(p => p.CodigoPermiso)
            .ToArray();
        permisosDireccion.Should().Contain(
        [
            CatalogoRbacSistema.PermisoAsignacionesAutorizarExcepcion,
            CatalogoRbacSistema.PermisoEvaluacionesLeerResultados,
            CatalogoRbacSistema.PermisoEvaluacionesConsolidar,
            CatalogoRbacSistema.PermisoConflictosInteresGestionar
        ]);
        permisosDireccion.Should().NotContain(CatalogoRbacSistema.PermisoComitesGestionar);

        var permisosAuditorInterno = rolesSistema[CatalogoRbacSistema.RolAuditorInterno].Permisos
            .Select(p => p.CodigoPermiso)
            .ToArray();
        permisosAuditorInterno.Should().Contain(CatalogoRbacSistema.PermisoEvaluacionesLeerResultados);
        permisosAuditorInterno.Should().NotContain(
        [
            CatalogoRbacSistema.PermisoComitesGestionar,
            CatalogoRbacSistema.PermisoAsignacionesAutorizarExcepcion,
            CatalogoRbacSistema.PermisoEvaluacionesConsolidar,
            CatalogoRbacSistema.PermisoConflictosInteresGestionar
        ]);

        var permisosRolesExcluidos = new[]
        {
            CatalogoRbacSistema.RolAdminFinanciero,
            CatalogoRbacSistema.RolMiembroComite,
            CatalogoRbacSistema.RolAuditorExterno,
            CatalogoRbacSistema.RolEnlaceUniversidad,
            CatalogoRbacSistema.RolPostulante,
            CatalogoRbacSistema.RolBecario
        }.SelectMany(codigo => rolesSistema[codigo].Permisos.Select(p => p.CodigoPermiso)).ToArray();

        permisosRolesExcluidos.Should().NotContain(nuevosPermisosEvaluaciones);

        var finanzas = rolesSistema[CatalogoRbacSistema.RolAdminFinanciero];
        finanzas.Permisos.Select(p => p.CodigoPermiso)
            .Should().NotContain(CatalogoRbacSistema.PermisoCalendarioGestionar);

        var permisoGestionar = await ctxVerificacion.Permisos
            .SingleAsync(p => p.Codigo == CatalogoRbacSistema.PermisoCalendarioGestionar);
        finanzas.AsegurarPermisoSemilla(permisoGestionar, CatalogoRbacSistema.FechaSemillaUtc);
        await ctxVerificacion.SaveChangesAsync();
    }

    [Fact]
    public async Task RolRepository_AgregarYConsultarPorId_PersisteYRecargaRolPersonalizadoConSusPermisos()
    {
        // Arrange
        await using var ctxCreacion = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctxCreacion);

        var permisoRepo = new PermisoRepository(ctxCreacion);
        var rolRepo = new RolRepository(ctxCreacion);
        var permisos = await permisoRepo.ObtenerPorCodigosAsync(
        [
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas
        ]);

        var rolId = UuidV7.Nuevo(_ahoraUtc);
        var rol = Rol.CrearPersonalizado(
            rolId,
            codigo: "TUTOR_ACADEMICO_PG",
            nombre: "Tutor Académico PG",
            descripcion: "Rol persistido en PostgreSQL 17",
            exige2FA: true,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        // Act
        await rolRepo.AgregarAsync(rol);
        await ctxCreacion.GuardarCambiosAsync();

        await using var ctxLectura = _fixture.CrearContexto();
        var repoLectura = new RolRepository(ctxLectura);
        var recargado = await repoLectura.ObtenerPorIdAsync(rolId);

        // Assert
        recargado.Should().NotBeNull();
        recargado!.Codigo.Should().Be("TUTOR_ACADEMICO_PG");
        recargado.Exige2FA.Should().BeTrue();
        recargado.EsSistema.Should().BeFalse();
        recargado.Version.Should().Be(1);
        recargado.Permisos.Select(p => p.CodigoPermiso).Should().BeEquivalentTo(
            CatalogoRbacSistema.PermisoConvocatoriasLeer,
            CatalogoRbacSistema.PermisoMensajeriaAtenderBecas);
    }

    [Fact]
    public async Task GuardarCambiosAsync_AlInsertarRolConCodigoDuplicadoEnPostgres_LanzaRolDuplicadoException409()
    {
        // Arrange
        await using var ctx1 = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctx1);

        var permisos = await new PermisoRepository(ctx1)
            .ObtenerPorCodigosAsync([CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        var primero = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc),
            codigo: "UNICO_PG_TEST",
            nombre: "Rol Único PG Uno",
            descripcion: "Primero",
            exige2FA: false,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        await ctx1.Roles.AddAsync(primero);
        await ctx1.GuardarCambiosAsync();

        await using var ctx2 = _fixture.CrearContexto();
        var permisosCtx2 = await new PermisoRepository(ctx2)
            .ObtenerPorCodigosAsync([CatalogoRbacSistema.PermisoConvocatoriasLeer]);

        var duplicado = Rol.CrearPersonalizado(
            UuidV7.Nuevo(_ahoraUtc.AddSeconds(1)),
            codigo: "UNICO_PG_TEST",
            nombre: "Rol Único PG Dos",
            descripcion: "Duplicado por código",
            exige2FA: false,
            permisos: permisosCtx2,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        await ctx2.Roles.AddAsync(duplicado);

        // Act
        var accion = () => ctx2.GuardarCambiosAsync();

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RolDuplicadoException>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(RolDuplicadoException.CodigoError);
    }

    [Fact]
    public async Task GuardarCambiosAsync_ConEdicionSimultaneaEnDosContextos_LanzaExcepcionConflictoConcurrencia409()
    {
        // Arrange
        await using var ctxInicial = _fixture.CrearContexto();
        await InicializadorSemillaRbac.SembrarAsync(ctxInicial);

        var permisos = await new PermisoRepository(ctxInicial)
            .ObtenerPorCodigosAsync([CatalogoRbacSistema.PermisoConvocatoriasLeer, CatalogoRbacSistema.PermisoProgramasLeer]);

        var rolId = UuidV7.Nuevo(_ahoraUtc);
        var rol = Rol.CrearPersonalizado(
            rolId,
            codigo: "CONCURRENTE_PG",
            nombre: "Rol Concurrente PG",
            descripcion: "Prueba concurrencia real",
            exige2FA: false,
            permisos: permisos,
            actorId: _actorId,
            ahoraUtc: _ahoraUtc);

        await ctxInicial.Roles.AddAsync(rol);
        await ctxInicial.GuardarCambiosAsync();

        await using var ctxA = _fixture.CrearContexto();
        await using var ctxB = _fixture.CrearContexto();

        var rolA = (await new RolRepository(ctxA).ObtenerPorIdAsync(rolId))!;
        var rolB = (await new RolRepository(ctxB).ObtenerPorIdAsync(rolId))!;

        var permisosA = await new PermisoRepository(ctxA).ObtenerPorCodigosAsync([CatalogoRbacSistema.PermisoConvocatoriasLeer]);
        var permisosB = await new PermisoRepository(ctxB).ObtenerPorCodigosAsync([CatalogoRbacSistema.PermisoProgramasLeer]);

        rolA.Actualizar(
            "Rol Concurrente Ganador",
            "Primer guardado",
            exige2FA: false,
            nuevosPermisos: permisosA,
            codigosPermisosSensibles: [],
            actorId: _actorId,
            ahoraUtc: _ahoraUtc.AddMinutes(1));

        await ctxA.GuardarCambiosAsync();

        rolB.Actualizar(
            "Rol Concurrente Tardio",
            "Segundo guardado debe fallar por token version",
            exige2FA: false,
            nuevosPermisos: permisosB,
            codigosPermisosSensibles: [],
            actorId: _actorId,
            ahoraUtc: _ahoraUtc.AddMinutes(2));

        // Act
        var accion = () => ctxB.GuardarCambiosAsync();

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        excepcion.EstadoHttp.Should().Be(409);
        excepcion.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);
    }
}

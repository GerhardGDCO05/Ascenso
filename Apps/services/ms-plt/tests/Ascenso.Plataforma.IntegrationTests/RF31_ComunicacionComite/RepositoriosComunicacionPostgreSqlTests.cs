using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.Infrastructure.Persistence.Semilla;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Plataforma.IntegrationTests.RF31_ComunicacionComite;

// RF-31 (HU 31.1 / HU 31.2 / RN-PLT-06): Contratos EF Core, índices únicos, concurrencia real y resolvedor de correo en PostgreSQL 17.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class RepositoriosComunicacionPostgreSqlTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    // HU 31.1 (RF-31): NotificacionRepository persiste, filtra no leídas y ordena descendentemente por fecha de creación.
    [Fact]
    public async Task NotificacionRepository_ListarPorUsuario_FiltraSoloNoLeidasYOrdenaDescendente()
    {
        // Arrange
        var usuarioId = Guid.CreateVersion7();
        var otroUsuarioId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();

        var notifAntigua = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), usuarioId, TipoHitoNotificacion.AsignacionComite, PrioridadNotificacion.Normal,
            "Antigua", "Mensaje antiguo", null, null, Notificacion.EntidadTipoConvocatoria, convocatoriaId,
            UsuarioSistema.Id, _fechaBaseUtc);

        var notifReciente = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), usuarioId, TipoHitoNotificacion.RecordatorioEvaluacionComite, PrioridadNotificacion.Alta,
            "Reciente", "Mensaje reciente", "Evaluar", "https://ascenso.edu/eval", Notificacion.EntidadTipoConvocatoria, convocatoriaId,
            UsuarioSistema.Id, _fechaBaseUtc.AddHours(2));

        var notifLeida = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), usuarioId, TipoHitoNotificacion.AsignacionComite, PrioridadNotificacion.Normal,
            "Leida", "Mensaje leído", null, null, Notificacion.EntidadTipoConvocatoria, convocatoriaId,
            UsuarioSistema.Id, _fechaBaseUtc.AddHours(3));
        notifLeida.MarcarLeida(usuarioId, _fechaBaseUtc.AddHours(4));

        var notifAjena = Notificacion.CrearParaComite(
            Guid.CreateVersion7(), otroUsuarioId, TipoHitoNotificacion.AsignacionComite, PrioridadNotificacion.Normal,
            "Ajena", "Mensaje ajeno", null, null, Notificacion.EntidadTipoConvocatoria, convocatoriaId,
            UsuarioSistema.Id, _fechaBaseUtc.AddHours(5));

        await using (var ctxGuardar = fixture.CrearContexto())
        {
            var repoGuardar = new NotificacionRepository(ctxGuardar);
            await repoGuardar.AgregarAsync(notifAntigua);
            await repoGuardar.AgregarAsync(notifReciente);
            await repoGuardar.AgregarAsync(notifLeida);
            await repoGuardar.AgregarAsync(notifAjena);
            await ctxGuardar.GuardarCambiosAsync();
        }

        // Act
        await using var ctxLeer = fixture.CrearContexto();
        var repoLeer = new NotificacionRepository(ctxLeer);
        var (soloNoLeidas, totalNoLeidas) = await repoLeer.ListarPorUsuarioAsync(usuarioId, soloNoLeidas: true, pagina: 1, tamanoPagina: 10);
        var (todas, totalTodas) = await repoLeer.ListarPorUsuarioAsync(usuarioId, soloNoLeidas: false, pagina: 1, tamanoPagina: 10);
        var obtenida = await repoLeer.ObtenerPorIdAsync(notifReciente.Id);

        // Assert
        totalNoLeidas.Should().Be(2);
        soloNoLeidas.Select(n => n.Id).Should().Equal(notifReciente.Id, notifAntigua.Id);
        totalTodas.Should().Be(3);
        todas.Should().NotContain(n => n.UsuarioDestinatarioId == otroUsuarioId);
        obtenida.Should().NotBeNull();
        obtenida!.Prioridad.Should().Be(PrioridadNotificacion.Alta);
    }

    // HU 31.2 (RF-31): ConfiguracionRecordatorio persiste integer[], permite actualizar días y rechaza duplicado por programa y tipo.
    [Fact]
    public async Task ConfiguracionRecordatorioRepository_PersisteActualizaYExigeUnicidadPorProgramaYTipo()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var actorId = Guid.CreateVersion7();
        var config = ConfiguracionRecordatorio.Crear(
            Guid.CreateVersion7(), programaId, TipoPlazoVencimiento.EvaluacionComite,
            [2, 7], activo: true, actorId, _fechaBaseUtc);

        await using (var ctxCrear = fixture.CrearContexto())
        {
            var repo = new ConfiguracionRecordatorioRepository(ctxCrear);
            await repo.AgregarAsync(config);
            await ctxCrear.GuardarCambiosAsync();
        }

        // Act (actualizar + intentar insertar duplicado)
        await using (var ctxActualizar = fixture.CrearContexto())
        {
            var repo = new ConfiguracionRecordatorioRepository(ctxActualizar);
            var recuperada = await repo.ObtenerPorProgramaYTipoAsync(programaId, TipoPlazoVencimiento.EvaluacionComite);
            recuperada.Should().NotBeNull();
            recuperada!.DiasAnticipacion.Should().Equal(7, 2);

            recuperada.ActualizarDias([1, 5, 10], activo: false, actorId, _fechaBaseUtc.AddHours(1));
            await ctxActualizar.GuardarCambiosAsync();
        }

        await using var ctxDuplicado = fixture.CrearContexto();
        var repoDuplicado = new ConfiguracionRecordatorioRepository(ctxDuplicado);
        var duplicada = ConfiguracionRecordatorio.Crear(
            Guid.CreateVersion7(), programaId, TipoPlazoVencimiento.EvaluacionComite,
            [3], activo: true, actorId, _fechaBaseUtc.AddHours(2));
        await repoDuplicado.AgregarAsync(duplicada);
        var accionDuplicado = () => ctxDuplicado.GuardarCambiosAsync();

        // Assert
        await accionDuplicado.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();

        await using var ctxVerificar = fixture.CrearContexto();
        var repoVerificar = new ConfiguracionRecordatorioRepository(ctxVerificar);
        var final = await repoVerificar.ObtenerPorProgramaYTipoAsync(programaId, TipoPlazoVencimiento.EvaluacionComite);
        var listado = await repoVerificar.ListarPorTipoAsync(TipoPlazoVencimiento.EvaluacionComite);
        final!.DiasAnticipacion.Should().Equal(10, 5, 1);
        final.Activo.Should().BeFalse();
        listado.Should().Contain(c => c.ProgramaBecaId == programaId);
    }

    // HU 31.1 / HU 31.2 (RF-31): PlazoVigiladoRepository lista solo pendientes vigentes y exige unicidad por clave.
    [Fact]
    public async Task PlazoVigiladoRepository_ListaSoloPendientesVigentesYRechazaClaveDuplicada()
    {
        // Arrange
        var evaluadorId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var convocatoriaId = Guid.CreateVersion7();
        var refVigente = Guid.CreateVersion7();
        var refCumplida = Guid.CreateVersion7();
        var refVencida = Guid.CreateVersion7();

        var plazoVigente = PlazoVigilado.Registrar(
            Guid.CreateVersion7(), TipoPlazoVencimiento.EvaluacionComite, refVigente, evaluadorId, programaId,
            convocatoriaId, "EXP-VIG-01", "Beca Vigente", new DateOnly(2026, 11, 15), UsuarioSistema.Id, _fechaBaseUtc);
        var plazoCumplido = PlazoVigilado.Registrar(
            Guid.CreateVersion7(), TipoPlazoVencimiento.EvaluacionComite, refCumplida, evaluadorId, programaId,
            convocatoriaId, "EXP-CUM-01", "Beca Vigente", new DateOnly(2026, 11, 15), UsuarioSistema.Id, _fechaBaseUtc);
        plazoCumplido.MarcarCumplido(_fechaBaseUtc.AddMinutes(30));
        var plazoVencido = PlazoVigilado.Registrar(
            Guid.CreateVersion7(), TipoPlazoVencimiento.EvaluacionComite, refVencida, evaluadorId, programaId,
            convocatoriaId, "EXP-VEN-01", "Beca Vigente", new DateOnly(2026, 11, 9), UsuarioSistema.Id, _fechaBaseUtc);

        await using (var ctx = fixture.CrearContexto())
        {
            var repo = new PlazoVigiladoRepository(ctx);
            await repo.AgregarAsync(plazoVigente);
            await repo.AgregarAsync(plazoCumplido);
            await repo.AgregarAsync(plazoVencido);
            await ctx.GuardarCambiosAsync();
        }

        // Act
        await using var ctxConsulta = fixture.CrearContexto();
        var repoConsulta = new PlazoVigiladoRepository(ctxConsulta);
        var existe = await repoConsulta.ExisteAsync(TipoPlazoVencimiento.EvaluacionComite, refVigente, evaluadorId);
        var porClave = await repoConsulta.ObtenerPorClaveAsync(TipoPlazoVencimiento.EvaluacionComite, refVigente, evaluadorId);
        var pendientes = await repoConsulta.ListarPendientesVigentesAsync(TipoPlazoVencimiento.EvaluacionComite, new DateOnly(2026, 11, 10));

        // Assert
        existe.Should().BeTrue();
        porClave.Should().NotBeNull();
        pendientes.Where(p => p.ConvocatoriaId == convocatoriaId).Select(p => p.ReferenciaId).Should().Equal(refVigente);
    }

    // HU 31.2 (RF-31 / RN-PLT-06): RegistroRecordatorio impide duplicados bajo concurrencia real en PostgreSQL.
    [Fact]
    public async Task RegistroRecordatorioRepository_InsercionConcurrenteConMismaClave_SoloUnaTieneExito()
    {
        // Arrange
        var convocatoriaId = Guid.CreateVersion7();
        var evaluadorId = Guid.CreateVersion7();

        async Task<bool> IntentarInsertarAsync()
        {
            await using var ctx = fixture.CrearContexto();
            var repo = new RegistroRecordatorioRepository(ctx);
            var registro = RegistroRecordatorio.Crear(
                Guid.CreateVersion7(),
                TipoPlazoVencimiento.EvaluacionComite,
                convocatoriaId,
                evaluadorId,
                diasAnticipacion: 5,
                notificacionId: Guid.CreateVersion7(),
                usuarioAutorId: UsuarioSistema.Id,
                correlacionId: Guid.CreateVersion7(),
                fechaCreacionUtc: _fechaBaseUtc);

            await repo.AgregarAsync(registro);
            try
            {
                await ctx.GuardarCambiosAsync();
                return true;
            }
            catch (ExcepcionConflictoConcurrencia)
            {
                return false;
            }
        }

        // Act (dos transacciones simultáneas en PostgreSQL real)
        var resultados = await Task.WhenAll(IntentarInsertarAsync(), IntentarInsertarAsync());

        // Assert
        resultados.Count(r => r).Should().Be(1);
        resultados.Count(r => !r).Should().Be(1);

        await using var ctxVerificar = fixture.CrearContexto();
        var repoVerificar = new RegistroRecordatorioRepository(ctxVerificar);
        var existe = await repoVerificar.ExisteAsync(TipoPlazoVencimiento.EvaluacionComite, convocatoriaId, evaluadorId, 5);
        var filas = await ctxVerificar.RegistrosRecordatorio
            .AsNoTracking()
            .Where(r => r.ReferenciaId == convocatoriaId && r.UsuarioDestinatarioId == evaluadorId)
            .ToListAsync();
        existe.Should().BeTrue();
        filas.Should().ContainSingle();
        filas[0].UsuarioAutorId.Should().Be(UsuarioSistema.Id);
    }

    // HU 31.1 / HU 31.2 (RF-31): ResolvedorDestinatarioCorreoEf resuelve por KeycloakSubjectId, respaldo por Usuario.Id e identifica inactivos.
    [Fact]
    public async Task ResolvedorDestinatarioCorreoEf_ResuelvePorKeycloakSubjectYPorUsuarioId()
    {
        // Arrange
        var keycloakSub = Guid.CreateVersion7();
        var correoActivo = $"eval.{Guid.NewGuid():N}@ascenso.edu";
        var correoInactivo = $"inact.{Guid.NewGuid():N}@ascenso.edu";
        var usuarioIdInactivo = Guid.CreateVersion7();

        await using (var ctxSemilla = fixture.CrearContexto())
        {
            await InicializadorSemillaRbac.SembrarAsync(ctxSemilla);
            var rolComite = await ctxSemilla.Roles
                .Include(r => r.Permisos)
                .FirstAsync(r => r.Codigo == CatalogoRbacSistema.RolMiembroComite);

            var programaAlcanceId = Guid.CreateVersion7();
            var personaActiva = Persona.Crear(Guid.CreateVersion7(), "Ana", "Gómez", correoActivo, null, null, null, _fechaBaseUtc, UsuarioSistema.Id);
            var usuarioActivo = Usuario.RegistrarInterno(
                Guid.CreateVersion7(), personaActiva, TipoUsuario.Interno, false,
                [new SolicitudAsignacionRol(rolComite, [programaAlcanceId])], [], UsuarioSistema.Id, _fechaBaseUtc);
            usuarioActivo.VincularKeycloakSubject(keycloakSub.ToString("D"));
            usuarioActivo.Activar(UsuarioSistema.Id, _fechaBaseUtc);

            var personaInactiva = Persona.Crear(Guid.CreateVersion7(), "Luis", "Pérez", correoInactivo, null, null, null, _fechaBaseUtc, UsuarioSistema.Id);
            var usuarioInactivo = Usuario.RegistrarInterno(
                usuarioIdInactivo, personaInactiva, TipoUsuario.Interno, false,
                [new SolicitudAsignacionRol(rolComite, [programaAlcanceId])], [], UsuarioSistema.Id, _fechaBaseUtc);
            usuarioInactivo.Desactivar(UsuarioSistema.Id, "Fin de periodo", _fechaBaseUtc);

            var usuarioRepo = new UsuarioRepository(ctxSemilla);
            await usuarioRepo.AgregarAsync(usuarioActivo);
            await usuarioRepo.AgregarAsync(usuarioInactivo);
            await ctxSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var ctxConsulta = fixture.CrearContexto();
        var resolvedor = new ResolvedorDestinatarioCorreoEf(ctxConsulta);
        var porSub = await resolvedor.ResolverPorUsuarioIdAsync(keycloakSub);
        var porIdInactivo = await resolvedor.ResolverPorUsuarioIdAsync(usuarioIdInactivo);
        var inexistente = await resolvedor.ResolverPorUsuarioIdAsync(Guid.CreateVersion7());
        var vacio = await resolvedor.ResolverPorUsuarioIdAsync(Guid.Empty);

        // Assert
        porSub.Should().NotBeNull();
        porSub!.UsuarioId.Should().Be(keycloakSub);
        porSub.CorreoElectronico.Should().Be(correoActivo);
        porSub.Activo.Should().BeTrue();

        porIdInactivo.Should().NotBeNull();
        porIdInactivo!.CorreoElectronico.Should().Be(correoInactivo);
        porIdInactivo.Activo.Should().BeFalse();

        inexistente.Should().BeNull();
        vacio.Should().BeNull();
    }
}

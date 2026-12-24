using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Infrastructure.Persistence.Repositorios;
using Ascenso.Plataforma.IntegrationTests.Persistencia;
using Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas.ObjectMothers;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Plataforma.IntegrationTests.RF_EventosAcademicosBecas;

// RN-PLT-06 / RN-BEC-05: Migración real, restricciones CHECK de plazos_vigilados, repositorios y resolvedor de coordinadores en PostgreSQL 17.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class EventosAcademicosPostgreSqlTests(PostgreSqlFixture fixture)
{
    // RN-PLT-06: Persiste ENTREGA_REPORTE_ACADEMICO sin campos de comité y rechaza violaciones CHECK de comité y académico.
    [Fact]
    public async Task PlazosVigilados_MigracionYCheckConstraints_AceptaAcademicoYRechazaFilasIncompletas()
    {
        // Arrange
        var plazoAcademicoId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var destinatarioId = Guid.CreateVersion7();

        var plazoAcademico = PlazoVigilado.RegistrarReporteAcademico(
            plazoAcademicoId,
            Guid.CreateVersion7(),
            becaId,
            periodoId,
            programaId,
            destinatarioId,
            EventosAcademicosIntegracionMother.FechaLimiteDefecto,
            UsuarioSistema.Id,
            EventosAcademicosIntegracionMother.FechaBaseUtc);

        await using (var ctxGuardar = fixture.CrearContexto())
        {
            var repo = new PlazoVigiladoRepository(ctxGuardar);
            await repo.AgregarAsync(plazoAcademico);
            await ctxGuardar.GuardarCambiosAsync();
        }

        // Act & Assert 1: consultar plazo académico pendiente por (BecaId, PeriodoAcademicoId)
        await using (var ctxConsultar = fixture.CrearContexto())
        {
            var repo = new PlazoVigiladoRepository(ctxConsultar);
            var pendientes = await repo.ListarPendientesPorBecaYPeriodoAsync(becaId, periodoId);
            pendientes.Should().ContainSingle();
            pendientes[0].Id.Should().Be(plazoAcademicoId);
            pendientes[0].TipoPlazo.Should().Be(TipoPlazoVencimiento.EntregaReporteAcademico);
            pendientes[0].ConvocatoriaId.Should().BeNull();
            pendientes[0].CodigoExpediente.Should().BeNull();
            pendientes[0].NombrePrograma.Should().BeNull();
            pendientes[0].BecaId.Should().Be(becaId);
            pendientes[0].PeriodoAcademicoId.Should().Be(periodoId);
        }

        // Act & Assert 2: SQL directo con EVALUACION_COMITE sin convocatoria_id viola ck_plazos_vigilados_datos_comite
        await using (var ctxCheckComite = fixture.CrearContexto())
        {
            var insertarComiteIncompleto = async () => await ctxCheckComite.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO plataforma.plazos_vigilados
                    (id, tipo_plazo, referencia_id, usuario_destinatario_id, programa_beca_id,
                     convocatoria_id, codigo_expediente, nombre_programa, beca_id, periodo_academico_id,
                     fecha_limite, cumplido, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
                VALUES
                    ({Guid.CreateVersion7()}, 'EVALUACION_COMITE', {Guid.CreateVersion7()}, {destinatarioId}, {programaId},
                     NULL, NULL, NULL, NULL, NULL,
                     {EventosAcademicosIntegracionMother.FechaLimiteDefecto}, FALSE,
                     {EventosAcademicosIntegracionMother.FechaBaseUtc}, {UsuarioSistema.Id},
                     {EventosAcademicosIntegracionMother.FechaBaseUtc}, {UsuarioSistema.Id}, 1)
                """);

            var ex = await insertarComiteIncompleto.Should().ThrowAsync<PostgresException>();
            ex.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
            ex.Which.ConstraintName.Should().Be("ck_plazos_vigilados_datos_comite");
        }

        // Act & Assert 3: SQL directo con ENTREGA_REPORTE_ACADEMICO sin beca_id viola ck_plazos_vigilados_datos_academicos
        await using (var ctxCheckAcademico = fixture.CrearContexto())
        {
            var insertarAcademicoIncompleto = async () => await ctxCheckAcademico.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO plataforma.plazos_vigilados
                    (id, tipo_plazo, referencia_id, usuario_destinatario_id, programa_beca_id,
                     convocatoria_id, codigo_expediente, nombre_programa, beca_id, periodo_academico_id,
                     fecha_limite, cumplido, fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
                VALUES
                    ({Guid.CreateVersion7()}, 'ENTREGA_REPORTE_ACADEMICO', {Guid.CreateVersion7()}, {destinatarioId}, {programaId},
                     NULL, NULL, NULL, NULL, {periodoId},
                     {EventosAcademicosIntegracionMother.FechaLimiteDefecto}, FALSE,
                     {EventosAcademicosIntegracionMother.FechaBaseUtc}, {UsuarioSistema.Id},
                     {EventosAcademicosIntegracionMother.FechaBaseUtc}, {UsuarioSistema.Id}, 1)
                """);

            var ex = await insertarAcademicoIncompleto.Should().ThrowAsync<PostgresException>();
            ex.Which.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
            ex.Which.ConstraintName.Should().Be("ck_plazos_vigilados_datos_academicos");
        }
    }

    // RN-BEC-05: ResolvedorCoordinadoresProgramaEf devuelve únicamente usuarios activos con rol COORDINADOR_PROGRAMA del programa.
    [Fact]
    public async Task ResolvedorCoordinadoresProgramaEf_ConUsuariosMixtos_RetornaSoloCoordinadoresActivosDelPrograma()
    {
        // Arrange
        var programaId = Guid.CreateVersion7();
        var otroProgramaId = Guid.CreateVersion7();

        Guid coord1Sub;
        string coord1Email;
        Guid coord2Id;
        string coord2Email;
        Guid coordInactivoSub;

        await using (var ctxSemilla = fixture.CrearContexto())
        {
            (coord1Sub, coord1Email, coord2Id, coord2Email, coordInactivoSub) =
                await EventosAcademicosIntegracionMother.SembrarCoordinadoresEnProgramaAsync(
                    ctxSemilla,
                    programaId,
                    otroProgramaId);
        }

        // Act
        await using var ctxConsulta = fixture.CrearContexto();
        var resolvedor = new ResolvedorCoordinadoresProgramaEf(ctxConsulta);
        var encontrados = await resolvedor.ListarActivosPorProgramaAsync(programaId);
        var vacio = await resolvedor.ListarActivosPorProgramaAsync(Guid.Empty);

        // Assert
        encontrados.Should().HaveCount(2);
        encontrados.Select(c => c.UsuarioDestinatarioId).Should().BeEquivalentTo([coord1Sub, coord2Id]);
        encontrados.Select(c => c.CorreoElectronico).Should().BeEquivalentTo([coord1Email, coord2Email]);
        encontrados.Should().NotContain(c => c.UsuarioDestinatarioId == coordInactivoSub);
        vacio.Should().BeEmpty();
    }

    // Idempotencia: EventoIntegracionProcesadoRepository exige PK event_id y unicidad parcial de clave_deduplicacion_correlacion.
    [Fact]
    public async Task EventoIntegracionProcesadoRepository_ExigeUnicidadPorEventIdYClaveCorrelacion()
    {
        // Arrange
        var eventId = Guid.CreateVersion7();
        var correlationId = Guid.CreateVersion7();
        var becaId = Guid.CreateVersion7();
        var claveCorrelacion = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(correlationId, becaId);

        await using (var ctx1 = fixture.CrearContexto())
        {
            var repo = new EventoIntegracionProcesadoRepository(ctx1);
            await repo.AgregarAsync(EventoIntegracionProcesado.Crear(
                eventId,
                "ConsecuenciaPermanenciaAplicada",
                correlationId,
                becaId,
                claveCorrelacion,
                EventosAcademicosIntegracionMother.FechaBaseUtc));
            await ctx1.GuardarCambiosAsync();
        }

        // Act & Assert 1: consultas de existencia
        await using (var ctxConsulta = fixture.CrearContexto())
        {
            var repo = new EventoIntegracionProcesadoRepository(ctxConsulta);
            (await repo.ExistePorEventIdAsync(eventId)).Should().BeTrue();
            (await repo.ExistePorCorrelacionCicloVidaBecaAsync(correlationId, becaId, claveCorrelacion)).Should().BeTrue();
        }

        // Act & Assert 2: insertar mismo eventId dispara ExcepcionConflictoConcurrencia
        await using (var ctxDuplicadoEventId = fixture.CrearContexto())
        {
            var repo = new EventoIntegracionProcesadoRepository(ctxDuplicadoEventId);
            await repo.AgregarAsync(EventoIntegracionProcesado.Crear(
                eventId,
                "ConsecuenciaPermanenciaAplicada",
                Guid.CreateVersion7(),
                becaId,
                null,
                EventosAcademicosIntegracionMother.FechaBaseUtc));

            var accion = () => ctxDuplicadoEventId.GuardarCambiosAsync();
            await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        }

        // Act & Assert 3: insertar distinto eventId pero misma clave_deduplicacion_correlacion dispara ExcepcionConflictoConcurrencia
        await using (var ctxDuplicadoClave = fixture.CrearContexto())
        {
            var repo = new EventoIntegracionProcesadoRepository(ctxDuplicadoClave);
            await repo.AgregarAsync(EventoIntegracionProcesado.Crear(
                Guid.CreateVersion7(),
                "ConsecuenciaPermanenciaAplicada",
                correlationId,
                becaId,
                claveCorrelacion,
                EventosAcademicosIntegracionMother.FechaBaseUtc));

            var accion = () => ctxDuplicadoClave.GuardarCambiosAsync();
            await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>();
        }
    }
}

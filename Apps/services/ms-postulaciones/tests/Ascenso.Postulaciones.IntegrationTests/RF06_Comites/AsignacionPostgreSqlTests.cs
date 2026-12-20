using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Postulaciones.IntegrationTests.RF06_Comites;

// RF-06 (HU 6.2): Persistencia real en PostgreSQL (Testcontainers), contrato de AsignacionEvaluacionRepository, CHECK/FK/UK parcial y concurrencia.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class AsignacionPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 24, 14, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public AsignacionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 6.2 (RF-06): Persiste asignaciones, calcula carga solo de estados abiertos y pagina por fecha límite ascendente.
    [Fact]
    public async Task CicloVidaPersistencia_PersistirConsultarCargaYPaginarPorEvaluador_RetornaDatosOrdenadosEnPostgreSql()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var jefaturaUsuarioId = UuidV7.Nuevo();
        var evaluadorInternoId = UuidV7.Nuevo();
        var evaluadorExternoId = UuidV7.Nuevo();
        var postulacion1Id = UuidV7.Nuevo();
        var postulacion2Id = UuidV7.Nuevo();
        var fechaLimite1 = _fechaBaseUtc.AddDays(5);
        var fechaLimite2 = _fechaBaseUtc.AddDays(10);

        ComiteEvaluador comite;
        Guid miembroJefaturaId;
        Guid miembroInternoId;
        Guid miembroExternoId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoComite = new ComiteEvaluadorRepository(contextoSemilla);
            comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité Asignaciones PostgreSQL Real",
                jefaturaUsuarioId,
                _fechaBaseUtc,
                coordinadorId);

            miembroJefaturaId = comite.Miembros.Single().Id;
            miembroInternoId = comite.AgregarMiembro(
                evaluadorInternoId,
                TipoEvaluador.Interno,
                _fechaBaseUtc.AddMinutes(1),
                coordinadorId).Id;
            miembroExternoId = comite.AgregarMiembro(
                evaluadorExternoId,
                TipoEvaluador.Externo,
                _fechaBaseUtc.AddMinutes(2),
                coordinadorId).Id;

            await repoComite.AgregarAsync(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        Guid asignacion1Id;
        Guid asignacion2Id;
        Guid asignacion3Id;
        Guid asignacion4Id;

        // Act
        await using (var contextoAsignar = _fixture.CrearContexto())
        {
            var repoComite = new ComiteEvaluadorRepository(contextoAsignar);
            var repoAsignaciones = new AsignacionEvaluacionRepository(contextoAsignar);
            var comiteLeido = (await repoComite.ObtenerPorIdAsync(comite.Id))!;

            var asignacion1 = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembroJefaturaId,
                postulacion1Id,
                _fechaBaseUtc.AddMinutes(10),
                fechaLimite2,
                coordinadorId);
            var asignacion2 = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembroExternoId,
                postulacion1Id,
                _fechaBaseUtc.AddMinutes(11),
                fechaLimite2,
                coordinadorId);
            var asignacion3 = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembroJefaturaId,
                postulacion2Id,
                _fechaBaseUtc.AddMinutes(12),
                fechaLimite1,
                coordinadorId);
            var asignacion4 = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembroInternoId,
                postulacion2Id,
                _fechaBaseUtc.AddMinutes(13),
                fechaLimite1,
                coordinadorId);

            asignacion1Id = asignacion1.Id;
            asignacion2Id = asignacion2.Id;
            asignacion3Id = asignacion3.Id;
            asignacion4Id = asignacion4.Id;

            await repoAsignaciones.AgregarRangoAsync([asignacion1, asignacion2, asignacion3, asignacion4]);
            await contextoAsignar.GuardarCambiosAsync();
        }

        await using (var contextoEstado = _fixture.CrearContexto())
        {
            await contextoEstado.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'COMPLETADA'
                WHERE id = {asignacion4Id}
                """);
        }

        // Assert
        await using var contextoLectura = _fixture.CrearContexto();
        var repoLectura = new AsignacionEvaluacionRepository(contextoLectura);

        var porPostulacion1 = await repoLectura.ListarPorPostulacionAsync(postulacion1Id);
        porPostulacion1.Select(a => a.Id).Should().Equal(asignacion1Id, asignacion2Id);
        porPostulacion1[0].ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        porPostulacion1[0].Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
        porPostulacion1[0].FechaAsignacion.Should().Be(_fechaBaseUtc.AddMinutes(10));
        porPostulacion1[0].FechaLimiteEvaluacion.Should().Be(fechaLimite2);
        porPostulacion1[0].Version.Should().Be(1);

        var vigentesPostulacion2 = await repoLectura.ListarVigentesPorPostulacionAsync(postulacion2Id);
        vigentesPostulacion2.Select(a => a.Id).Should().BeEquivalentTo([asignacion3Id, asignacion4Id]);

        var carga = await repoLectura.ObtenerCargaPorMiembroAsync(comite.Id);
        carga[miembroJefaturaId].Should().Be(2);
        carga[miembroExternoId].Should().Be(1);
        carga.Should().NotContainKey(miembroInternoId);

        var pagina1 = await repoLectura.ListarPorEvaluadorAsync(
            jefaturaUsuarioId,
            EstadoAsignacionEvaluacion.Pendiente,
            pagina: 1,
            tamano: 1);
        pagina1.Total.Should().Be(2);
        pagina1.Items.Should().ContainSingle(a => a.Id == asignacion3Id);

        var pagina2 = await repoLectura.ListarPorEvaluadorAsync(
            jefaturaUsuarioId,
            EstadoAsignacionEvaluacion.Pendiente,
            pagina: 2,
            tamano: 1);
        pagina2.Total.Should().Be(2);
        pagina2.Items.Should().ContainSingle(a => a.Id == asignacion1Id);

        var sinFiltroEstado = await repoLectura.ListarPorEvaluadorAsync(
            jefaturaUsuarioId,
            estado: null,
            pagina: 1,
            tamano: 10);
        sinFiltroEstado.Total.Should().Be(2);
        sinFiltroEstado.Items.Select(a => a.Id).Should().Equal(asignacion3Id, asignacion1Id);
    }

    // HU 6.2 (RF-06): Consultar asignaciones o carga para identificadores sin registros retorna colecciones vacías.
    [Fact]
    public async Task ConsultarAsignaciones_CuandoNoExistenRegistros_RetornaColeccionesVacias()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new AsignacionEvaluacionRepository(contexto);

        // Act
        var vigentes = await repositorio.ListarVigentesPorPostulacionAsync(UuidV7.Nuevo());
        var todas = await repositorio.ListarPorPostulacionAsync(UuidV7.Nuevo());
        var carga = await repositorio.ObtenerCargaPorMiembroAsync(UuidV7.Nuevo());
        var pagina = await repositorio.ListarPorEvaluadorAsync(UuidV7.Nuevo(), estado: null, pagina: 1, tamano: 10);

        // Assert
        vigentes.Should().BeEmpty();
        todas.Should().BeEmpty();
        carga.Should().BeEmpty();
        pagina.Total.Should().Be(0);
        pagina.Items.Should().BeEmpty();
    }

    // HU 6.2 (RF-06): AsignacionEvaluacionRepository rechaza constructor nulo, rango nulo o colección vacía.
    [Fact]
    public async Task ConstructorYAgregarRango_ConArgumentoNuloOVacio_LanzaExcepcionDeArgumento()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new AsignacionEvaluacionRepository(contexto);

        // Act
        var ctorNulo = () => new AsignacionEvaluacionRepository(null!);
        var agregarNulo = () => repositorio.AgregarRangoAsync(null!);
        var agregarVacio = () => repositorio.AgregarRangoAsync([]);

        // Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await agregarNulo.Should().ThrowAsync<ArgumentNullException>();
        await agregarVacio.Should().ThrowAsync<ArgumentException>();
    }

    // HU 6.2 (RF-06): AsignacionEvaluacionRepository rechaza Guid.Empty y estado no definido con ArgumentException.
    [Fact]
    public async Task ConsultasAsignaciones_ConIdentificadorVacioOEstadoNoDefinido_LanzaArgumentException()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new AsignacionEvaluacionRepository(contexto);

        // Act
        var vigentesVacio = () => repositorio.ListarVigentesPorPostulacionAsync(Guid.Empty);
        var porPostulacionVacio = () => repositorio.ListarPorPostulacionAsync(Guid.Empty);
        var cargaVacia = () => repositorio.ObtenerCargaPorMiembroAsync(Guid.Empty);
        var evaluadorVacio = () => repositorio.ListarPorEvaluadorAsync(Guid.Empty, null, 1, 10);
        var estadoIndefinido = () => repositorio.ListarPorEvaluadorAsync(
            UuidV7.Nuevo(),
            (EstadoAsignacionEvaluacion)999,
            1,
            10);

        // Assert
        await vigentesVacio.Should().ThrowAsync<ArgumentException>();
        await porPostulacionVacio.Should().ThrowAsync<ArgumentException>();
        await cargaVacia.Should().ThrowAsync<ArgumentException>();
        await evaluadorVacio.Should().ThrowAsync<ArgumentException>();
        await estadoIndefinido.Should().ThrowAsync<ArgumentException>();
    }

    // HU 6.2 (RF-06): ListarPorEvaluadorAsync rechaza página menor a 1 o tamaño fuera de [1, 100] con ArgumentOutOfRangeException.
    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task ListarPorEvaluador_ConPaginaOTamanoFueraDeRango_LanzaArgumentOutOfRangeException(
        int pagina,
        int tamano)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new AsignacionEvaluacionRepository(contexto);

        // Act
        var accion = () => repositorio.ListarPorEvaluadorAsync(UuidV7.Nuevo(), null, pagina, tamano);

        // Assert
        await accion.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // HU 6.2 (RF-06): El índice único parcial rechaza duplicado vigente (409) y permite reinserción tras REASIGNADA_POR_CONFLICTO.
    [Fact]
    public async Task AsignarEvaluador_ConDuplicadoVigenteYTrasReasignacionPorConflicto_Traduce409YPermiteReinsercion()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        ComiteEvaluador comite;
        Guid miembro1Id;
        Guid primeraAsignacionId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité Índice Único Parcial",
                evaluador1Id,
                _fechaBaseUtc,
                coordinadorId);
            miembro1Id = comite.Miembros.Single().Id;
            comite.AgregarMiembro(UuidV7.Nuevo(), TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);

            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        await using (var contexto1 = _fixture.CrearContexto())
        {
            var comiteLeido = (await new ComiteEvaluadorRepository(contexto1).ObtenerPorIdAsync(comite.Id))!;
            var asignacion = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembro1Id,
                postulacionId,
                _fechaBaseUtc.AddMinutes(5),
                _fechaBaseUtc.AddDays(5),
                coordinadorId);
            primeraAsignacionId = asignacion.Id;

            contexto1.AsignacionesEvaluacion.Add(asignacion);
            await contexto1.GuardarCambiosAsync();
        }

        // Act
        await using var contextoDuplicado = _fixture.CrearContexto();
        var comiteParaDuplicado = (await new ComiteEvaluadorRepository(contextoDuplicado).ObtenerPorIdAsync(comite.Id))!;
        contextoDuplicado.AsignacionesEvaluacion.Add(AsignacionEvaluacion.Crear(
            comiteParaDuplicado,
            miembro1Id,
            postulacionId,
            _fechaBaseUtc.AddMinutes(10),
            _fechaBaseUtc.AddDays(6),
            coordinadorId));
        var guardarDuplicada = () => contextoDuplicado.GuardarCambiosAsync();

        var exDuplicada = (await guardarDuplicada.Should().ThrowAsync<AsignacionDuplicadaException>()).Which;

        await using (var contextoReasignar = _fixture.CrearContexto())
        {
            await contextoReasignar.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET estado = 'REASIGNADA_POR_CONFLICTO'
                WHERE id = {primeraAsignacionId}
                """);
        }

        Guid nuevaVigenteId;
        await using (var contextoReinsertar = _fixture.CrearContexto())
        {
            var repoAsignaciones = new AsignacionEvaluacionRepository(contextoReinsertar);
            var comiteLeido = (await new ComiteEvaluadorRepository(contextoReinsertar).ObtenerPorIdAsync(comite.Id))!;
            var nuevaVigente = AsignacionEvaluacion.Crear(
                comiteLeido,
                miembro1Id,
                postulacionId,
                _fechaBaseUtc.AddMinutes(20),
                _fechaBaseUtc.AddDays(7),
                coordinadorId);
            nuevaVigenteId = nuevaVigente.Id;

            await repoAsignaciones.AgregarRangoAsync([nuevaVigente]);
            await contextoReinsertar.GuardarCambiosAsync();
        }

        // Assert
        exDuplicada.Codigo.Should().Be(AsignacionDuplicadaException.CodigoError);
        exDuplicada.EstadoHttp.Should().Be(409);

        await using var contextoVerificacion = _fixture.CrearContexto();
        var repoVerificacion = new AsignacionEvaluacionRepository(contextoVerificacion);
        var vigentes = await repoVerificacion.ListarVigentesPorPostulacionAsync(postulacionId);
        var todas = await repoVerificacion.ListarPorPostulacionAsync(postulacionId);

        vigentes.Should().ContainSingle(a => a.Id == nuevaVigenteId);
        todas.Should().HaveCount(2);
    }

    // HU 6.2 (RF-06): PostgreSQL impone CHECKs de estado y fecha límite, FK Restrict a comité/miembro y conserva historial al desvincular.
    [Fact]
    public async Task AsignacionesPersistencia_ConChecksIncumplidosFksRestrictYDesvinculacion_RechazaViolacionesYConservaHistorial()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        ComiteEvaluador comite;
        Guid miembro2Id;
        Guid asignacionMiembro2Id;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité CHECKs y FKs",
                UuidV7.Nuevo(),
                _fechaBaseUtc,
                coordinadorId);
            miembro2Id = comite.AgregarMiembro(
                evaluador2Id,
                TipoEvaluador.Externo,
                _fechaBaseUtc.AddMinutes(1),
                coordinadorId).Id;

            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();

            var asignacion = AsignacionEvaluacion.Crear(
                comite,
                miembro2Id,
                postulacionId,
                _fechaBaseUtc.AddMinutes(5),
                _fechaBaseUtc.AddDays(5),
                coordinadorId);
            asignacionMiembro2Id = asignacion.Id;

            contextoSemilla.AsignacionesEvaluacion.Add(asignacion);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoSql = _fixture.CrearContexto();
        var estadoInvalido = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.asignaciones_evaluacion
            SET estado = 'ANULADA'
            WHERE id = {asignacionMiembro2Id}
            """);

        var fechaLimiteNoPosterior = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.asignaciones_evaluacion
            SET fecha_limite_evaluacion = fecha_asignacion
            WHERE id = {asignacionMiembro2Id}
            """);

        var borrarMiembro = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM postulaciones.miembros_comite
            WHERE id = {miembro2Id}
            """);

        var borrarComite = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM postulaciones.comites_evaluadores
            WHERE id = {comite.Id}
            """);

        // Assert
        var exEstado = (await estadoInvalido.Should().ThrowAsync<PostgresException>()).Which;
        exEstado.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exEstado.ConstraintName.Should().Be("ck_asignaciones_estado_valido");

        var exFecha = (await fechaLimiteNoPosterior.Should().ThrowAsync<PostgresException>()).Which;
        exFecha.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exFecha.ConstraintName.Should().Be("ck_asignaciones_fecha_limite_posterior");

        var exFkMiembro = (await borrarMiembro.Should().ThrowAsync<PostgresException>()).Which;
        exFkMiembro.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exFkMiembro.ConstraintName.Should().Be("fk_asignaciones_miembros_comite");

        var exFkComite = (await borrarComite.Should().ThrowAsync<PostgresException>()).Which;
        exFkComite.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        exFkComite.ConstraintName.Should().Be("fk_asignaciones_comites");

        await using (var contextoDesvincular = _fixture.CrearContexto())
        {
            var repoComite = new ComiteEvaluadorRepository(contextoDesvincular);
            var comiteParaActualizar = (await repoComite.ObtenerParaActualizarPorIdAsync(comite.Id))!;
            comiteParaActualizar.DesvincularMiembro(miembro2Id, _fechaBaseUtc.AddDays(1), coordinadorId)
                .Should().BeTrue();
            await contextoDesvincular.GuardarCambiosAsync();
        }

        await using var contextoVerificar = _fixture.CrearContexto();
        var repoAsignaciones = new AsignacionEvaluacionRepository(contextoVerificar);
        var porPostulacion = await repoAsignaciones.ListarPorPostulacionAsync(postulacionId);
        var porEvaluador = await repoAsignaciones.ListarPorEvaluadorAsync(evaluador2Id, estado: null, pagina: 1, tamano: 10);

        porPostulacion.Should().ContainSingle(a =>
            a.Id == asignacionMiembro2Id
            && a.MiembroComiteId == miembro2Id
            && a.UsuarioEvaluadorId == evaluador2Id
            && a.Estado == EstadoAsignacionEvaluacion.Pendiente);
        porEvaluador.Total.Should().Be(1);
        porEvaluador.Items.Should().ContainSingle(a => a.Id == asignacionMiembro2Id);
    }

    // HU 6.2 (RF-06 / Concurrencia): Dos asignaciones simultáneas para misma postulación y evaluador confirman una y rechazan la otra con 409.
    [Fact]
    public async Task AsignarEvaluador_ConDosScopesConcurrentesParaMismaPostulacionYEvaluador_ConfirmaUnaYRechazaOtraCon409()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        Guid comiteId;
        Guid miembroId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité Concurrencia Asignaciones",
                evaluadorId,
                _fechaBaseUtc,
                coordinadorId);
            comiteId = comite.Id;
            miembroId = comite.Miembros.Single().Id;

            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var listo1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listo2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrera = Task.WhenAll(listo1.Task, listo2.Task);

        // Act
        var resultados = await Task.WhenAll(
            Task.Run(() => EjecutarAsignacionConcurrenteAsync(comiteId, miembroId, postulacionId, coordinadorId, listo1, barrera)),
            Task.Run(() => EjecutarAsignacionConcurrenteAsync(comiteId, miembroId, postulacionId, coordinadorId, listo2, barrera)));

        // Assert
        resultados.Count(resultado => resultado.Exito).Should().Be(1);
        resultados.Count(resultado => resultado.Excepcion is not null).Should().Be(1);

        var duplicada = resultados.Single(resultado => resultado.Excepcion is not null).Excepcion
            .Should().BeOfType<AsignacionDuplicadaException>().Subject;
        duplicada.Codigo.Should().Be(AsignacionDuplicadaException.CodigoError);
        duplicada.EstadoHttp.Should().Be(409);

        await using var contextoFinal = _fixture.CrearContexto();
        var vigentes = await new AsignacionEvaluacionRepository(contextoFinal)
            .ListarVigentesPorPostulacionAsync(postulacionId);
        vigentes.Should().ContainSingle(a => a.UsuarioEvaluadorId == evaluadorId);
    }

    private async Task<(bool Exito, Exception? Excepcion)> EjecutarAsignacionConcurrenteAsync(
        Guid comiteId,
        Guid miembroId,
        Guid postulacionId,
        Guid coordinadorId,
        TaskCompletionSource senalPropia,
        Task barrera)
    {
        await using var contexto = _fixture.CrearContexto();
        var repoComite = new ComiteEvaluadorRepository(contexto);
        var repoAsignaciones = new AsignacionEvaluacionRepository(contexto);

        var comite = (await repoComite.ObtenerPorIdAsync(comiteId))!;
        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembroId,
            postulacionId,
            _fechaBaseUtc.AddMinutes(5),
            _fechaBaseUtc.AddDays(7),
            coordinadorId);

        await repoAsignaciones.AgregarRangoAsync([asignacion]);

        senalPropia.TrySetResult();
        await barrera.WaitAsync(TimeSpan.FromSeconds(10));

        try
        {
            await contexto.GuardarCambiosAsync();
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex);
        }
    }
}

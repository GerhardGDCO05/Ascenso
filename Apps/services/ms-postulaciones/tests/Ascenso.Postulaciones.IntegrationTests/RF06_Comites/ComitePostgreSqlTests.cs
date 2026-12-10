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

// RF-06 (HU 6.1): Persistencia real en PostgreSQL (Testcontainers), contrato de ComiteEvaluadorRepository, CHECK/UK parciales y concurrencia.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ComitePostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public ComitePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 6.1 (RF-06): Persiste creación, miembros internos/externos, desvinculación y reincorporación en PostgreSQL real.
    [Fact]
    public async Task CicloVidaPersistencia_CrearDesvincularYReincorporarMiembros_PersisteEstadoFinalEnPostgreSql()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var jefaturaUsuarioId = UuidV7.Nuevo();
        var evaluadorInternoId = UuidV7.Nuevo();
        var evaluadorExternoId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var fechaDesvinculacion = _fechaBaseUtc.AddDays(1);
        var fechaReincorporacion = _fechaBaseUtc.AddDays(2);

        Guid comiteId;
        Guid miembroJefaturaId;
        Guid miembroInternoPrimeraMembresiaId;
        Guid miembroExternoId;
        Guid miembroInternoSegundaMembresiaId;

        // Act
        await using (var contextoCrear = _fixture.CrearContexto())
        {
            var repoCrear = new ComiteEvaluadorRepository(contextoCrear);
            var comite = ComiteEvaluador.Crear(
                programaBecaId,
                convocatoriaId,
                "Comité Evaluador Beca Excelencia 2026-II",
                jefaturaUsuarioId,
                _fechaBaseUtc,
                coordinadorId);

            comiteId = comite.Id;
            miembroJefaturaId = comite.Miembros.Single().Id;
            miembroInternoPrimeraMembresiaId = comite.AgregarMiembro(
                evaluadorInternoId,
                TipoEvaluador.Interno,
                _fechaBaseUtc.AddMinutes(5),
                coordinadorId).Id;
            miembroExternoId = comite.AgregarMiembro(
                evaluadorExternoId,
                TipoEvaluador.Externo,
                _fechaBaseUtc.AddMinutes(10),
                coordinadorId).Id;

            await repoCrear.AgregarAsync(comite);
            await contextoCrear.GuardarCambiosAsync();
        }

        await using (var contextoEditar = _fixture.CrearContexto())
        {
            var repoEditar = new ComiteEvaluadorRepository(contextoEditar);
            var comite = (await repoEditar.ObtenerParaActualizarPorIdAsync(comiteId))!;

            comite.DesvincularMiembro(miembroInternoPrimeraMembresiaId, fechaDesvinculacion, coordinadorId);
            miembroInternoSegundaMembresiaId = comite.AgregarMiembro(
                evaluadorInternoId,
                TipoEvaluador.Interno,
                fechaReincorporacion,
                coordinadorId).Id;

            await contextoEditar.GuardarCambiosAsync();
        }

        // Assert
        await using var contextoLectura = _fixture.CrearContexto();
        var repoLectura = new ComiteEvaluadorRepository(contextoLectura);
        var existe = await repoLectura.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId);
        var comitePorId = await repoLectura.ObtenerPorIdAsync(comiteId);
        var comitePorPrograma = await repoLectura.ObtenerPorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId);

        existe.Should().BeTrue();
        comitePorId.Should().NotBeNull();
        comitePorPrograma.Should().NotBeNull();
        comitePorPrograma!.Id.Should().Be(comiteId);

        comitePorId!.ProgramaBecaId.Should().Be(programaBecaId);
        comitePorId.ConvocatoriaId.Should().Be(convocatoriaId);
        comitePorId.Nombre.Should().Be("Comité Evaluador Beca Excelencia 2026-II");
        comitePorId.JefaturaUsuarioId.Should().Be(jefaturaUsuarioId);
        comitePorId.ConformadoPorUsuarioId.Should().Be(coordinadorId);
        comitePorId.FechaConformacion.Should().Be(new DateOnly(2026, 11, 22));
        comitePorId.Activo.Should().BeTrue();
        comitePorId.Version.Should().Be(5);
        comitePorId.Miembros.Should().HaveCount(4);

        var jefatura = comitePorId.Miembros.Single(m => m.Id == miembroJefaturaId);
        jefatura.UsuarioEvaluadorId.Should().Be(jefaturaUsuarioId);
        jefatura.Tipo.Should().Be(TipoEvaluador.Interno);
        jefatura.Rol.Should().Be(RolMiembroComite.Jefatura);
        jefatura.Activo.Should().BeTrue();
        jefatura.FechaDesvinculacion.Should().BeNull();

        var externo = comitePorId.Miembros.Single(m => m.Id == miembroExternoId);
        externo.UsuarioEvaluadorId.Should().Be(evaluadorExternoId);
        externo.Tipo.Should().Be(TipoEvaluador.Externo);
        externo.Rol.Should().Be(RolMiembroComite.Evaluador);
        externo.Activo.Should().BeTrue();
        externo.FechaDesvinculacion.Should().BeNull();

        var desvinculado = comitePorId.Miembros.Single(m => m.Id == miembroInternoPrimeraMembresiaId);
        desvinculado.UsuarioEvaluadorId.Should().Be(evaluadorInternoId);
        desvinculado.Tipo.Should().Be(TipoEvaluador.Interno);
        desvinculado.Rol.Should().Be(RolMiembroComite.Evaluador);
        desvinculado.Activo.Should().BeFalse();
        desvinculado.FechaDesvinculacion.Should().Be(new DateOnly(2026, 11, 23));

        var reincorporado = comitePorId.Miembros.Single(m => m.Id == miembroInternoSegundaMembresiaId);
        reincorporado.UsuarioEvaluadorId.Should().Be(evaluadorInternoId);
        reincorporado.Tipo.Should().Be(TipoEvaluador.Interno);
        reincorporado.Rol.Should().Be(RolMiembroComite.Evaluador);
        reincorporado.Activo.Should().BeTrue();
        reincorporado.FechaAsignacion.Should().Be(new DateOnly(2026, 11, 24));
        reincorporado.FechaDesvinculacion.Should().BeNull();
    }

    // HU 6.1 (RF-06): Consultar un comité inexistente por ID o por programa/convocatoria retorna null y false.
    [Fact]
    public async Task ConsultarComite_CuandoNoExisteEnBaseDeDatos_RetornaNuloYFalso()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ComiteEvaluadorRepository(contexto);

        // Act
        var porId = await repositorio.ObtenerPorIdAsync(UuidV7.Nuevo());
        var paraActualizar = await repositorio.ObtenerParaActualizarPorIdAsync(UuidV7.Nuevo());
        var porPrograma = await repositorio.ObtenerPorProgramaYConvocatoriaAsync(UuidV7.Nuevo(), UuidV7.Nuevo());
        var existe = await repositorio.ExistePorProgramaYConvocatoriaAsync(UuidV7.Nuevo(), UuidV7.Nuevo());

        // Assert
        porId.Should().BeNull();
        paraActualizar.Should().BeNull();
        porPrograma.Should().BeNull();
        existe.Should().BeFalse();
    }

    // HU 6.1 (RF-06): ComiteEvaluadorRepository rechaza contexto o agregado nulos con ArgumentNullException.
    [Fact]
    public async Task ConstructorYAgregar_ConArgumentoNulo_LanzaArgumentNullException()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ComiteEvaluadorRepository(contexto);

        // Act
        var crearNulo = () => new ComiteEvaluadorRepository(null!);
        var agregarNulo = () => repositorio.AgregarAsync(null!);

        // Assert
        crearNulo.Should().Throw<ArgumentNullException>();
        await agregarNulo.Should().ThrowAsync<ArgumentNullException>();
    }

    // HU 6.1 (RF-06): ComiteEvaluadorRepository rechaza Guid.Empty en consultas por ID con ArgumentException.
    [Fact]
    public async Task ConsultasPorId_ConIdentificadorVacio_LanzaArgumentException()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ComiteEvaluadorRepository(contexto);

        // Act
        var porId = () => repositorio.ObtenerPorIdAsync(Guid.Empty);
        var paraActualizar = () => repositorio.ObtenerParaActualizarPorIdAsync(Guid.Empty);

        // Assert
        await porId.Should().ThrowAsync<ArgumentException>();
        await paraActualizar.Should().ThrowAsync<ArgumentException>();
    }

    // HU 6.1 (RF-06): ComiteEvaluadorRepository rechaza programa o convocatoria vacíos en consultas compuestas.
    [Theory]
    [MemberData(nameof(ParesConGuidVacio))]
    public async Task ConsultasPorProgramaYConvocatoria_ConIdentificadorVacio_LanzaArgumentException(
        Guid programaBecaId,
        Guid convocatoriaId)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ComiteEvaluadorRepository(contexto);

        // Act
        var obtener = () => repositorio.ObtenerPorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId);
        var existe = () => repositorio.ExistePorProgramaYConvocatoriaAsync(programaBecaId, convocatoriaId);

        // Assert
        await obtener.Should().ThrowAsync<ArgumentException>();
        await existe.Should().ThrowAsync<ArgumentException>();
    }

    // HU 6.1 (RF-06): El índice único ux_comites_programa_convocatoria impide duplicados y traduce a 409 COMITE_DUPLICADO.
    [Fact]
    public async Task CrearComite_ConProgramaYConvocatoriaDuplicados_TraduceIndiceUnicoA409ComiteDuplicado()
    {
        // Arrange
        var programaBecaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        await using (var contexto1 = _fixture.CrearContexto())
        {
            contexto1.ComitesEvaluadores.Add(ComiteEvaluador.Crear(
                programaBecaId,
                convocatoriaId,
                "Comité Original",
                UuidV7.Nuevo(),
                _fechaBaseUtc,
                usuarioId));
            await contexto1.GuardarCambiosAsync();
        }

        // Act
        await using var contexto2 = _fixture.CrearContexto();
        contexto2.ComitesEvaluadores.Add(ComiteEvaluador.Crear(
            programaBecaId,
            convocatoriaId,
            "Comité Duplicado",
            UuidV7.Nuevo(),
            _fechaBaseUtc.AddMinutes(1),
            usuarioId));

        var accion = () => contexto2.GuardarCambiosAsync();

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ComiteDuplicadoException>()).Which;
        excepcion.Codigo.Should().Be(ComiteDuplicadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
    }

    // HU 6.1 (RF-06): Los índices parciales rechazan usuario activo duplicado (409) y doble jefatura activa en PostgreSQL real.
    [Fact]
    public async Task MiembrosComite_ConUsuarioActivoOJefaturaActivaDuplicados_RechazaPorIndicesParcialesYTraduce409()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var jefaturaId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();
        var nuevoEvaluadorSimultaneo = UuidV7.Nuevo();
        var fechaAsignacion = new DateOnly(2026, 11, 22);

        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Índices Parciales",
            jefaturaId,
            _fechaBaseUtc,
            usuarioId);
        var miembroEvaluador = comite.AgregarMiembro(
            evaluadorId,
            TipoEvaluador.Interno,
            _fechaBaseUtc.AddMinutes(1),
            usuarioId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoSql = _fixture.CrearContexto();
        var insertarUsuarioDuplicado = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.miembros_comite (
                id, comite_evaluador_id, usuario_evaluador_id, tipo, rol,
                fecha_asignacion, fecha_desvinculacion, activo,
                fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version
            ) VALUES (
                {UuidV7.Nuevo()}, {comite.Id}, {evaluadorId}, 'EXTERNO', 'EVALUADOR',
                {fechaAsignacion}, NULL, TRUE,
                {_fechaBaseUtc}, {usuarioId}, {_fechaBaseUtc}, {usuarioId}, 1
            )
            """);

        await using var contextoB = _fixture.CrearContexto();
        var comiteEnB = (await new ComiteEvaluadorRepository(contextoB).ObtenerParaActualizarPorIdAsync(comite.Id))!;
        await contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.miembros_comite (
                id, comite_evaluador_id, usuario_evaluador_id, tipo, rol,
                fecha_asignacion, fecha_desvinculacion, activo,
                fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version
            ) VALUES (
                {UuidV7.Nuevo()}, {comite.Id}, {nuevoEvaluadorSimultaneo}, 'INTERNO', 'EVALUADOR',
                {fechaAsignacion}, NULL, TRUE,
                {_fechaBaseUtc}, {usuarioId}, {_fechaBaseUtc}, {usuarioId}, 1
            )
            """);
        comiteEnB.AgregarMiembro(
            nuevoEvaluadorSimultaneo,
            TipoEvaluador.Interno,
            _fechaBaseUtc.AddMinutes(10),
            usuarioId);
        var guardarMiembroDuplicado = () => contextoB.GuardarCambiosAsync();

        var actualizarAJefatura = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.miembros_comite
            SET rol = 'JEFATURA', tipo = 'INTERNO'
            WHERE id = {miembroEvaluador.Id}
            """);

        // Assert
        var pgExUsuario = (await insertarUsuarioDuplicado.Should().ThrowAsync<PostgresException>()).Which;
        pgExUsuario.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        pgExUsuario.ConstraintName.Should().Be("ux_miembros_comite_usuario_activo");

        var exTraducida = (await guardarMiembroDuplicado.Should().ThrowAsync<MiembroComiteDuplicadoException>()).Which;
        exTraducida.Codigo.Should().Be(MiembroComiteDuplicadoException.CodigoError);
        exTraducida.EstadoHttp.Should().Be(409);

        var pgExJefatura = (await actualizarAJefatura.Should().ThrowAsync<PostgresException>()).Which;
        pgExJefatura.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        pgExJefatura.ConstraintName.Should().Be("ux_miembros_comite_jefatura_activa");
    }

    // HU 6.1 (RF-06): Las restricciones CHECK de miembros_comite rechazan tipo, rol, desvinculación incoherente y jefatura externa.
    [Theory]
    [MemberData(nameof(ViolacionesCheckMiembrosComite))]
    public async Task MiembrosComite_ConViolacionDeRestriccionCheck_RechazaConCheckViolation(
        bool sobreJefatura,
        string tipoSql,
        string rolSql,
        bool activoSql,
        DateOnly? fechaDesvinculacionSql,
        string constraintEsperada)
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité Validación CHECKs",
            UuidV7.Nuevo(),
            _fechaBaseUtc,
            usuarioId);
        var miembroJefatura = comite.Miembros.Single();
        var miembroEvaluador = comite.AgregarMiembro(
            UuidV7.Nuevo(),
            TipoEvaluador.Interno,
            _fechaBaseUtc.AddMinutes(1),
            usuarioId);

        await using var contexto = _fixture.CrearContexto();
        contexto.ComitesEvaluadores.Add(comite);
        await contexto.GuardarCambiosAsync();

        var miembroObjetivoId = sobreJefatura ? miembroJefatura.Id : miembroEvaluador.Id;

        // Act
        var accionSql = () => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.miembros_comite
            SET tipo = {tipoSql}, rol = {rolSql}, activo = {activoSql}, fecha_desvinculacion = {fechaDesvinculacionSql}
            WHERE id = {miembroObjetivoId}
            """);

        // Assert
        var pgEx = (await accionSql.Should().ThrowAsync<PostgresException>()).Which;
        pgEx.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        pgEx.ConstraintName.Should().Be(constraintEsperada);
    }

    // HU 6.1 (RF-06 / Concurrencia): Dos altas concurrentes sobre el mismo comité confirman una y rechazan la otra por versión optimista.
    [Fact]
    public async Task AgregarMiembro_ConDosScopesConcurrentesSobreMismoComite_ConfirmaUnoYRechazaOtroPorConcurrencia()
    {
        // Arrange
        var usuarioId = UuidV7.Nuevo();
        Guid comiteId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité Concurrencia Altas",
                UuidV7.Nuevo(),
                _fechaBaseUtc,
                usuarioId);
            comiteId = comite.Id;
            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var listo1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listo2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrera = Task.WhenAll(listo1.Task, listo2.Task);

        // Act
        var resultados = await Task.WhenAll(
            Task.Run(() => EjecutarAltaConcurrenteAsync(comiteId, UuidV7.Nuevo(), TipoEvaluador.Interno, usuarioId, listo1, barrera)),
            Task.Run(() => EjecutarAltaConcurrenteAsync(comiteId, UuidV7.Nuevo(), TipoEvaluador.Externo, usuarioId, listo2, barrera)));

        // Assert
        resultados.Count(resultado => resultado.Exito).Should().Be(1);
        resultados.Count(resultado => resultado.Excepcion is not null).Should().Be(1);
        resultados.Single(resultado => resultado.Excepcion is not null).Excepcion
            .Should().BeOfType<ExcepcionConflictoConcurrencia>();

        await using var contextoFinal = _fixture.CrearContexto();
        var comiteFinal = await new ComiteEvaluadorRepository(contextoFinal).ObtenerPorIdAsync(comiteId);
        comiteFinal.Should().NotBeNull();
        comiteFinal!.Version.Should().Be(2);
        comiteFinal.Miembros.Should().HaveCount(2);
    }

    public static TheoryData<Guid, Guid> ParesConGuidVacio()
        => new()
        {
            { Guid.Empty, UuidV7.Nuevo() },
            { UuidV7.Nuevo(), Guid.Empty }
        };

    public static TheoryData<bool, string, string, bool, DateOnly?, string> ViolacionesCheckMiembrosComite()
        => new()
        {
            { false, "INVITADO", "EVALUADOR", true, null, "ck_miembros_comite_tipo_valido" },
            { false, "INTERNO", "SECRETARIO", true, null, "ck_miembros_comite_rol_valido" },
            { false, "INTERNO", "EVALUADOR", false, null, "ck_miembros_comite_desvinculacion_coherente" },
            { false, "INTERNO", "EVALUADOR", true, new DateOnly(2026, 11, 22), "ck_miembros_comite_desvinculacion_coherente" },
            { false, "INTERNO", "EVALUADOR", false, new DateOnly(2026, 11, 21), "ck_miembros_comite_desvinculacion_coherente" },
            { true, "EXTERNO", "JEFATURA", true, null, "ck_miembros_comite_jefatura_interna" }
        };

    private async Task<(bool Exito, Exception? Excepcion)> EjecutarAltaConcurrenteAsync(
        Guid comiteId,
        Guid evaluadorId,
        TipoEvaluador tipo,
        Guid usuarioId,
        TaskCompletionSource senalPropia,
        Task barrera)
    {
        await using var contexto = _fixture.CrearContexto();
        var repo = new ComiteEvaluadorRepository(contexto);
        var comite = (await repo.ObtenerParaActualizarPorIdAsync(comiteId))!;
        comite.AgregarMiembro(evaluadorId, tipo, _fechaBaseUtc.AddMinutes(2), usuarioId);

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

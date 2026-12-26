using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.RegistrarConflictoInteres;
using Ascenso.Postulaciones.Application.ConflictosInteres.DTOs;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Evaluaciones.Agregados;
using Ascenso.Postulaciones.Domain.Evaluaciones.ObjetosValor;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF39_ConflictosInteres;

// RF-39 (HU 39.1 y HU 39.2): Persistencia real en PostgreSQL (Testcontainers) — ConflictoInteresRepository, ConsultaContextoConflictoInteresRepository, CHECK/FK/índice único y concurrencia C1/C5.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConflictoInteresPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public ConflictoInteresPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 39.1 (RF-39): ConflictoInteresRepository valida constructor y entidad nula en AgregarAsync.
    [Fact]
    public async Task ConflictoInteresRepository_ConContextoOEntidadNula_LanzaArgumentNullException()
    {
        // Arrange
        var ctorNulo = () => new ConflictoInteresRepository(null!);
        await using var contexto = _fixture.CrearContexto();
        var repo = new ConflictoInteresRepository(contexto);

        // Act
        var agregarNulo = () => repo.AgregarAsync(null!);

        // Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await agregarNulo.Should().ThrowAsync<ArgumentNullException>();
    }

    // HU 39.1 y HU 39.2 (RF-39): ConflictoInteresRepository rechaza Guid.Empty en todos sus métodos de lectura y verificación.
    [Theory]
    [InlineData("ObtenerPorId")]
    [InlineData("ObtenerParaActualizarPorId")]
    [InlineData("ExisteDeclaranteVacio")]
    [InlineData("ExistePostulacionVacia")]
    [InlineData("ListarPorPostulacion")]
    [InlineData("ListarUsuariosConConflicto")]
    [InlineData("ListarPendientesReemplazo")]
    public async Task ConflictoInteresRepository_ConIdentificadorVacio_LanzaArgumentException(string caso)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repo = new ConflictoInteresRepository(contexto);

        // Act
        var accion = () => InvocarGuardaIdentificadorVacioAsync(repo, caso);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 39.2 (RF-39): ListarPaginadoAsync rechaza convocatoriaId vacío o EstadoSeguimiento fuera del enum con ArgumentException.
    [Theory]
    [InlineData("ConvocatoriaVacia")]
    [InlineData("EstadoInvalido")]
    public async Task ListarPaginadoAsync_ConConvocatoriaVaciaOEstadoInvalido_LanzaArgumentException(string caso)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repo = new ConflictoInteresRepository(contexto);

        // Act
        var accion = () => InvocarGuardaPaginadoInvalidoAsync(repo, caso);

        // Assert
        await accion.Should().ThrowAsync<ArgumentException>();
    }

    // HU 39.2 (RF-39): ListarPaginadoAsync rechaza página < 1 o tamaño fuera de [1, 100] con ArgumentOutOfRangeException.
    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task ListarPaginadoAsync_ConPaginaOTamanoFueraDeRango_LanzaArgumentOutOfRangeException(
        int pagina,
        int tamano)
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repo = new ConflictoInteresRepository(contexto);

        // Act
        var accion = () => repo.ListarPaginadoAsync(null, null, pagina, tamano);

        // Assert
        await accion.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    // HU 39.1 y HU 39.2 (RF-39): ConflictoInteresRepository persiste, consulta con AsNoTracking y pagina con filtros opcionales en PostgreSQL real.
    [Fact]
    public async Task ConflictoInteresRepository_ConsultasLecturaAsNoTrackingYPaginacion_RetornaResultadosOrdenadosYFiltrados()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var otraConvocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();

        var (_, asignaciones) = await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluador1Id, evaluador2Id],
            [evaluador1Id, evaluador2Id],
            _fechaBaseUtc);

        var conflictoPendiente = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            evaluador1Id,
            RolConflicto.Evaluador,
            "Relación académica directa previa con el candidato.",
            "198.51.100.20",
            _fechaBaseUtc.AddMinutes(-10),
            asignacionReasignadaId: asignaciones[evaluador1Id].Id);
        var conflictoCoordinador = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            "Parentesco cercano declarado sobre la postulación.",
            "198.51.100.21",
            _fechaBaseUtc.AddMinutes(-5));
        var conflictoOtraConvocatoria = ConflictoInteres.Registrar(
            UuidV7.Nuevo(),
            otraConvocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            "Conflicto en otra convocatoria para validar filtros.",
            null,
            _fechaBaseUtc);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoSemilla = new ConflictoInteresRepository(contextoSemilla);
            await repoSemilla.AgregarAsync(conflictoPendiente);
            await repoSemilla.AgregarAsync(conflictoCoordinador);
            await repoSemilla.AgregarAsync(conflictoOtraConvocatoria);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoLectura = _fixture.CrearContexto();
        var repo = new ConflictoInteresRepository(contextoLectura);

        var porId = await repo.ObtenerPorIdAsync(conflictoPendiente.Id);
        var existeEvaluador1 = await repo.ExisteAsync(evaluador1Id, postulacionId);
        var existeEvaluador2 = await repo.ExisteAsync(evaluador2Id, postulacionId);
        var porPostulacion = await repo.ListarPorPostulacionAsync(postulacionId);
        var usuariosConConflicto = await repo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId);
        var paginaSoloPendientes = await repo.ListarPaginadoAsync(convocatoriaId, EstadoSeguimientoConflictoInteres.ReemplazoPendiente, 1, 10);
        var paginaConvocatoria = await repo.ListarPaginadoAsync(convocatoriaId, null, 1, 1);
        var paginaSinFiltros = await repo.ListarPaginadoAsync(null, null, 1, 10);

        // Assert
        porId.Should().NotBeNull();
        porId!.IpOrigen.Should().Be("198.51.100.20");
        contextoLectura.Entry(porId).State.Should().Be(EntityState.Detached);
        existeEvaluador1.Should().BeTrue();
        existeEvaluador2.Should().BeFalse();
        porPostulacion.Select(c => c.Id).Should().Equal(conflictoPendiente.Id, conflictoCoordinador.Id);
        usuariosConConflicto.Should().BeEquivalentTo([evaluador1Id, coordinadorId]);
        paginaSoloPendientes.Total.Should().Be(1);
        paginaSoloPendientes.Items.Should().ContainSingle(c => c.Id == conflictoPendiente.Id);
        paginaConvocatoria.Total.Should().Be(2);
        paginaConvocatoria.Items.Should().ContainSingle(c => c.Id == conflictoPendiente.Id);
        paginaSinFiltros.Total.Should().BeGreaterThanOrEqualTo(3);
    }

    // HU 39.1 y HU 39.2 (RF-39 / RF-06): ListarPendientesReemplazoPorPostulacionAsync y ObtenerParaActualizarPorIdAsync rastrean entidades y persisten transiciones con incremento de versión.
    [Fact]
    public async Task ConflictoInteresRepository_ConsultasConTracking_PermiteCerrarReemplazoYAsignarDelegadoEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1Id = UuidV7.Nuevo();
        var evaluador2Id = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        var direccionId = UuidV7.Nuevo();

        var (_, asignaciones) = await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluador1Id, evaluador2Id],
            [evaluador1Id, evaluador2Id],
            _fechaBaseUtc);

        var conflictoEval = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            evaluador1Id,
            RolConflicto.Evaluador,
            "Conflicto pendiente de reemplazo manual vía RF-06.",
            "198.51.100.30",
            _fechaBaseUtc,
            asignacionReasignadaId: asignaciones[evaluador1Id].Id);
        var conflictoCoord = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            "Conflicto de coordinador pendiente de delegación.",
            "198.51.100.31",
            _fechaBaseUtc.AddMinutes(1));

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoSemilla = new ConflictoInteresRepository(contextoSemilla);
            await repoSemilla.AgregarAsync(conflictoEval);
            await repoSemilla.AgregarAsync(conflictoCoord);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        EntityState estadoTrackingPendiente;
        EntityState estadoTrackingActualizar;
        await using (var contextoMutacion = _fixture.CrearContexto())
        {
            var repo = new ConflictoInteresRepository(contextoMutacion);
            var pendientes = await repo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId);
            estadoTrackingPendiente = contextoMutacion.Entry(pendientes.Single()).State;
            pendientes[0].MarcarReemplazado(asignaciones[evaluador2Id].Id, _fechaBaseUtc.AddMinutes(10), coordinadorId);

            var rastreadoCoord = (await repo.ObtenerParaActualizarPorIdAsync(conflictoCoord.Id))!;
            estadoTrackingActualizar = contextoMutacion.Entry(rastreadoCoord).State;
            rastreadoCoord.AsignarDelegado(delegadoId, TipoDelegado.Direccion, _fechaBaseUtc.AddMinutes(12), direccionId);

            await contextoMutacion.GuardarCambiosAsync();
        }

        // Assert
        estadoTrackingPendiente.Should().Be(EntityState.Unchanged);
        estadoTrackingActualizar.Should().Be(EntityState.Unchanged);

        await using var contextoVerificar = _fixture.CrearContexto();
        var repoVerificar = new ConflictoInteresRepository(contextoVerificar);
        var evalActualizado = await repoVerificar.ObtenerPorIdAsync(conflictoEval.Id);
        evalActualizado!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
        evalActualizado.AsignacionReemplazoId.Should().Be(asignaciones[evaluador2Id].Id);
        evalActualizado.Version.Should().Be(2);
        (await repoVerificar.ListarPendientesReemplazoPorPostulacionAsync(postulacionId)).Should().BeEmpty();

        var coordActualizado = await repoVerificar.ObtenerPorIdAsync(conflictoCoord.Id);
        coordActualizado!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Delegado);
        coordActualizado.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        coordActualizado.Version.Should().Be(2);
    }

    // HU 39.1 (RF-39 / RF-09): Eliminar resultado consolidado provisional rastreado se ejecuta limpiamente en PostgreSQL real.
    [Fact]
    public async Task ResultadoConsolidadoRepository_EliminarProvisionalRastreado_EliminaTransaccionalmenteEnPostgreSql()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var actorId = UuidV7.Nuevo();
        var provisional = CrearResultadoProvisional(convocatoriaId, postulacionId, 82.00m, 2, _fechaBaseUtc, actorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.Add(provisional);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using (var contextoEliminar = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoEliminar);
            var rastreado = await repo.ObtenerParaActualizarPorPostulacionAsync(postulacionId);
            repo.Eliminar(rastreado!);
            await contextoEliminar.GuardarCambiosAsync();
        }

        // Assert
        await using var contextoVerificar = _fixture.CrearContexto();
        var restante = await new ResultadoConsolidadoRepository(contextoVerificar).ObtenerPorPostulacionAsync(postulacionId);
        restante.Should().BeNull();
    }

    // HU 39.1 (RF-39 / Decisión 1A / INT-03): ConsultaContextoConflictoInteresRepository valida constructor nulo y postulacionId vacío.
    [Fact]
    public async Task ConsultaContextoRepository_ConContextoNuloOPostulacionVacia_LanzaExcepcionDeContrato()
    {
        // Arrange
        var ctorNulo = () => new ConsultaContextoConflictoInteresRepository(null!);
        await using var contexto = _fixture.CrearContexto();
        var repo = new ConsultaContextoConflictoInteresRepository(contexto);

        // Act
        var accionVacia = () => repo.ObtenerConvocatoriaIdPorPostulacionAsync(Guid.Empty);

        // Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await accionVacia.Should().ThrowAsync<ArgumentException>();
    }

    // HU 39.1 (RF-39 / Decisión 1A / INT-03): Deriva convocatoria desde asignaciones, consolidado o respaldo real en postulaciones.postulaciones y retorna null si no existe.
    [Fact]
    public async Task ObtenerConvocatoriaIdPorPostulacionAsync_DesdeAsignacionConsolidadoRespaldoPostulacionOInexistente_ResuelveCorrectamente()
    {
        // Arrange
        var convocatoriaPorAsignacion = UuidV7.Nuevo();
        var convocatoriaPorConsolidado = UuidV7.Nuevo();
        var convocatoriaPorPostulacion = UuidV7.Nuevo();
        var postulacionConAsignacion = UuidV7.Nuevo();
        var postulacionSoloConsolidado = UuidV7.Nuevo();
        var postulacionInexistente = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorId = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaPorAsignacion,
            postulacionConAsignacion,
            coordinadorId,
            [evaluadorId],
            [evaluadorId],
            _fechaBaseUtc);

        await using (var contextoConsolidado = _fixture.CrearContexto())
        {
            contextoConsolidado.ResultadosConsolidadosRanking.Add(
                CrearResultadoProvisional(convocatoriaPorConsolidado, postulacionSoloConsolidado, 84.00m, 2, _fechaBaseUtc, coordinadorId));
            await contextoConsolidado.GuardarCambiosAsync();
        }

        var postulacionRespaldoId = await SembrarPostulacionRealAsync(convocatoriaPorPostulacion);

        // Act
        await using var contextoConsulta = _fixture.CrearContexto();
        var repoContexto = new ConsultaContextoConflictoInteresRepository(contextoConsulta);

        var desdeAsignacion = await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionConAsignacion);
        var desdeConsolidado = await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionSoloConsolidado);
        var desdePostulacion = await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionRespaldoId);
        var sinContexto = await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionInexistente);

        // Assert
        desdeAsignacion.Should().Be(convocatoriaPorAsignacion);
        desdeConsolidado.Should().Be(convocatoriaPorConsolidado);
        desdePostulacion.Should().Be(convocatoriaPorPostulacion);
        sinContexto.Should().BeNull();
    }

    // HU 39.1 (RF-39 / RN-POS-06): Índice único (usuario_declarante_id, postulacion_id) se traduce a ConflictoInteresYaDeclaradoException (409).
    [Fact]
    public async Task IndiceUnicoDeclarantePostulacion_AlInsertarDuplicado_TraduceAConflictoInteresYaDeclarado409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var usuarioId = UuidV7.Nuevo();

        await using (var contexto1 = _fixture.CrearContexto())
        {
            contexto1.ConflictosInteres.Add(ConflictoInteres.Registrar(
                postulacionId,
                convocatoriaId,
                usuarioId,
                RolConflicto.Coordinador,
                "Primera declaración irreversible del coordinador.",
                null,
                _fechaBaseUtc));
            await contexto1.GuardarCambiosAsync();
        }

        await using var contexto2 = _fixture.CrearContexto();
        contexto2.ConflictosInteres.Add(ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            usuarioId,
            RolConflicto.Coordinador,
            "Segunda declaración duplicada contra el índice único.",
            null,
            _fechaBaseUtc.AddMinutes(1)));

        // Act
        var accion = () => contexto2.GuardarCambiosAsync();

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresYaDeclaradoException>()).Which;
        ex.Codigo.Should().Be(ConflictoInteresYaDeclaradoException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 39.1 (RF-39): Las claves foráneas hacia asignaciones_evaluacion aplican ON DELETE RESTRICT.
    [Theory]
    [InlineData("Reasignada", "fk_conflictos_interes_asignacion_reasignada")]
    [InlineData("Reemplazo", "fk_conflictos_interes_asignacion_reemplazo")]
    public async Task RestriccionForeignKey_AlEliminarAsignacionReferenciadaPorConflicto_RechazaPorRestrict(
        string tipoReferencia,
        string nombreRestriccionEsperada)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluador1 = UuidV7.Nuevo();
        var evaluador2 = UuidV7.Nuevo();

        var (_, asignaciones) = await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluador1, evaluador2],
            [evaluador1, evaluador2],
            _fechaBaseUtc);

        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            evaluador1,
            RolConflicto.Evaluador,
            "Conflicto con asignación reasignada y asignación de reemplazo.",
            "203.0.113.10",
            _fechaBaseUtc,
            asignacionReasignadaId: asignaciones[evaluador1].Id,
            asignacionReemplazoId: asignaciones[evaluador2].Id);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ConflictosInteres.Add(conflicto);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var asignacionObjetivoId = tipoReferencia == "Reasignada"
            ? asignaciones[evaluador1].Id
            : asignaciones[evaluador2].Id;

        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM postulaciones.asignaciones_evaluacion
            WHERE id = {asignacionObjetivoId}
            """);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be(PostgresErrorCodes.ForeignKeyViolation);
        ex.ConstraintName.Should().Be(nombreRestriccionEsperada);
    }

    // HU 39.1 (RF-39): Restricciones CHECK de irreversibilidad y longitud mínima de motivo rechazan filas corruptas en PostgreSQL.
    [Theory]
    [InlineData(false, "Motivo suficientemente largo.", "ck_conflictos_interes_irreversible")]
    [InlineData(true, "   123456789   ", "ck_conflictos_interes_motivo")]
    public async Task RestriccionCheck_IrreversibleYMotivo_RechazaInsercionInvalida(
        bool irreversible,
        string motivo,
        string restriccionEsperada)
    {
        // Arrange
        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => InsertarConflictoDirectoAsync(
            contextoSql,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "COORDINADOR",
            motivo,
            irreversible,
            "DELEGACION_PENDIENTE",
            null,
            null,
            null,
            null,
            null,
            null);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.Should().Be(restriccionEsperada);
    }

    // HU 39.1 y HU 39.2 (RF-39): Valores fuera de dominio en rol, estado o tipo_delegado delegan limpiamente a su CHECK específico sin ser interceptados por coherencia.
    [Theory]
    [InlineData("INVALIDO", "DELEGACION_PENDIENTE", null, false, "ck_conflictos_interes_rol")]
    [InlineData("COORDINADOR", "INVALIDO", null, false, "ck_conflictos_interes_estado")]
    [InlineData("COORDINADOR", "DELEGADO", "INVALIDO", true, "ck_conflictos_interes_tipo_delegado")]
    public async Task RestriccionCheck_DominiosDeEnum_DelegaLimpiamenteARestriccionEspecifica(
        string rolDeclarante,
        string estadoSeguimiento,
        string? tipoDelegado,
        bool poblarCamposDelegacion,
        string restriccionEsperada)
    {
        // Arrange
        await using var contextoSql = _fixture.CrearContexto();
        var usuarioDelegadoId = poblarCamposDelegacion ? UuidV7.Nuevo() : (Guid?)null;
        var fechaDelegacion = poblarCamposDelegacion ? _fechaBaseUtc : (DateTimeOffset?)null;
        var delegadoPorId = poblarCamposDelegacion ? UuidV7.Nuevo() : (Guid?)null;

        // Act
        var accion = () => InsertarConflictoDirectoAsync(
            contextoSql,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            rolDeclarante,
            "Motivo suficientemente largo.",
            irreversible: true,
            estadoSeguimiento,
            null,
            null,
            usuarioDelegadoId,
            tipoDelegado,
            fechaDelegacion,
            delegadoPorId);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.Should().Be(restriccionEsperada);
    }

    // HU 39.1 (RF-39): Restricción CHECK de coherencia rechaza filas inconsistentes de EVALUADOR (con tipo_delegado, sin reemplazo en REEMPLAZADO o sin reasignada).
    [Theory]
    [InlineData("REEMPLAZO_PENDIENTE", true, "DIRECCION")]
    [InlineData("REEMPLAZADO", true, null)]
    [InlineData("REEMPLAZO_PENDIENTE", false, null)]
    public async Task RestriccionCheck_CoherenciaEvaluador_RechazaCombinacionesInvalidas(
        string estadoSeguimiento,
        bool incluirAsignacionReasignada,
        string? tipoDelegado)
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var (_, asignaciones) = await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);
        var asignacionReasignadaId = incluirAsignacionReasignada ? asignaciones[evaluadorA].Id : (Guid?)null;

        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => InsertarConflictoDirectoAsync(
            contextoSql,
            postulacionId,
            convocatoriaId,
            coordinadorId,
            "EVALUADOR",
            "Motivo suficientemente largo.",
            irreversible: true,
            estadoSeguimiento,
            asignacionReasignadaId,
            asignacionReemplazoId: null,
            usuarioDelegadoId: null,
            tipoDelegado,
            fechaDelegacion: null,
            delegadoPorId: null);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");
    }

    // HU 39.2 (RF-39): Restricción CHECK de coherencia rechaza COORDINADOR DELEGADO con tipo_delegado NULL (lógica trivaluada) y DELEGACION_PENDIENTE con delegado poblado.
    [Theory]
    [InlineData("DELEGADO", true)]
    [InlineData("DELEGACION_PENDIENTE", false)]
    public async Task RestriccionCheck_CoherenciaCoordinadorYNullTrivaluado_RechazaCombinacionesInvalidas(
        string estadoSeguimiento,
        bool poblarFechaYAutor)
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        await using var contextoSql = _fixture.CrearContexto();

        // Act
        var accion = () => InsertarConflictoDirectoAsync(
            contextoSql,
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            coordinadorId,
            "COORDINADOR",
            "Motivo suficientemente largo.",
            irreversible: true,
            estadoSeguimiento,
            asignacionReasignadaId: null,
            asignacionReemplazoId: null,
            usuarioDelegadoId: UuidV7.Nuevo(),
            tipoDelegado: null,
            fechaDelegacion: poblarFechaYAutor ? _fechaBaseUtc : null,
            delegadoPorId: poblarFechaYAutor ? coordinadorId : null);

        // Assert
        var ex = (await accion.Should().ThrowAsync<PostgresException>()).Which;
        ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        ex.ConstraintName.Should().Be("ck_conflictos_interes_coherencia");
    }

    // HU 39.1 (RF-39 / Concurrencia optimista): Fallo de versión en asignación antes del commit revierte atómicamente toda la declaración sin dejar datos parciales.
    [Fact]
    public async Task RegistrarConflicto_ConFalloDeConcurrenciaOptimistaPreCommit_RevierteTransaccionSinDatosParciales()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var evaluadorC = UuidV7.Nuevo();

        var (criterioId, rubricaId, asignaciones) = await SembrarRubricaComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, evaluadorC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);
        var asignacionAId = asignaciones[evaluadorA].Id;
        var evaluacionA = await SembrarEvaluacionDefinitivaAsync(
            asignacionAId,
            rubricaId,
            criterioId,
            evaluadorA,
            88.00m,
            _fechaBaseUtc.AddMinutes(10));

        var interceptor = new MutadorExternoPreCommitInterceptor(async () =>
        {
            await using var contextoExterno = _fixture.CrearContexto();
            await contextoExterno.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE postulaciones.asignaciones_evaluacion
                SET version = version + 1
                WHERE id = {asignacionAId}
                """);
        });

        await using var contextoHandler = CrearContextoConInterceptor(interceptor);
        var handler = CrearRegistrarHandler(
            contextoHandler,
            evaluadorA,
            [RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar],
            _fechaBaseUtc.AddMinutes(30));

        // Act
        var accion = () => handler.HandleAsync(new RegistrarConflictoInteresCommand(
            postulacionId,
            "Declaración que debe revertir por completo al fallar concurrencia optimista."));

        // Assert
        var ex = (await accion.Should().ThrowAsync<ExcepcionConflictoConcurrencia>()).Which;
        ex.EstadoHttp.Should().Be(409);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.CountAsync(c => c.PostulacionId == postulacionId)).Should().Be(0);
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionId)).Should().Be(2);
        var evalPers = await contextoVerificar.Evaluaciones.AsNoTracking().SingleAsync(e => e.Id == evaluacionA.Id);
        evalPers.Estado.Should().Be(EstadoEvaluacion.EnviadaDefinitiva);
    }

    // HU 39.1 (RF-39 / Concurrencia C1): Dos scopes simultáneos del mismo usuario sobre la misma postulación persisten solo una declaración y rechazan la otra con 409.
    [Fact]
    public async Task RegistrarConflicto_ConDosScopesSimultaneosMismoUsuarioC1_PersisteUnoYRechazaDuplicadoCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA],
            [evaluadorA],
            _fechaBaseUtc);

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, _fechaBaseUtc.AddMinutes(20));

        // Act
        var resultados = await Task.WhenAll(
            EjecutarRegistroEnScopeAsync(
                proveedor,
                coordinadorId,
                [RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar],
                postulacionId,
                "Declaración concurrente 1 del coordinador."),
            EjecutarRegistroEnScopeAsync(
                proveedor,
                coordinadorId,
                [RegistrarConflictoInteresCommandHandler.PermisoComitesGestionar],
                postulacionId,
                "Declaración concurrente 2 del coordinador."));

        // Assert
        resultados.Count(r => r.Exito).Should().Be(1);
        var fallo = resultados.Single(r => !r.Exito).Error.Should().BeOfType<ConflictoInteresYaDeclaradoException>().Subject;
        fallo.EstadoHttp.Should().Be(409);
        fallo.Codigo.Should().Be(ConflictoInteresYaDeclaradoException.CodigoError);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.CountAsync(
            c => c.PostulacionId == postulacionId && c.UsuarioDeclaranteId == coordinadorId)).Should().Be(1);
    }

    // HU 39.1 (RF-39 / Concurrencia C5): Dos evaluadores compitiendo por el mismo suplente resuelven un ganador REEMPLAZADO, rechazan al perdedor con 409 sin datos parciales y permiten reintento limpio.
    [Fact]
    public async Task RegistrarConflicto_ConDosEvaluadoresCompitiendoPorMismoSuplenteC5_RechazaPerdedorCon409YPermiteReintentoLimpio()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorA = UuidV7.Nuevo();
        var evaluadorB = UuidV7.Nuevo();
        var suplenteC = UuidV7.Nuevo();

        await SembrarComiteYAsignacionesAsync(
            convocatoriaId,
            postulacionId,
            coordinadorId,
            [evaluadorA, evaluadorB, suplenteC],
            [evaluadorA, evaluadorB],
            _fechaBaseUtc);

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, _fechaBaseUtc.AddMinutes(20));

        // Act
        var resultados = await Task.WhenAll(
            EjecutarRegistroEnScopeAsync(
                proveedor,
                evaluadorA,
                [RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar],
                postulacionId,
                "Declaración simultánea del evaluador A por el suplente C."),
            EjecutarRegistroEnScopeAsync(
                proveedor,
                evaluadorB,
                [RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar],
                postulacionId,
                "Declaración simultánea del evaluador B por el suplente C."));

        var ganador = resultados.Single(r => r.Exito);
        var perdedor = resultados.Single(r => !r.Exito);

        await using var contextoReintento = _fixture.CrearContexto();
        var handlerReintento = CrearRegistrarHandler(
            contextoReintento,
            perdedor.UsuarioId,
            [RegistrarConflictoInteresCommandHandler.PermisoEvaluacionesCalificar],
            _fechaBaseUtc.AddMinutes(25));
        var reintentoDto = await handlerReintento.HandleAsync(new RegistrarConflictoInteresCommand(
            postulacionId,
            "Reintento posterior de la declaración perdedora tras 409."));

        // Assert
        ganador.Resultado!.EstadoSeguimiento.Should().Be("REEMPLAZADO");
        var exConcurrencia = perdedor.Error.Should().BeOfType<ExcepcionConflictoConcurrencia>().Subject;
        exConcurrencia.EstadoHttp.Should().Be(409);
        exConcurrencia.Codigo.Should().Be(ExcepcionConflictoConcurrencia.CodigoError);

        reintentoDto.EstadoSeguimiento.Should().Be("REEMPLAZO_PENDIENTE");
        reintentoDto.AsignacionReemplazoId.Should().BeNull();

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ConflictosInteres.CountAsync(c => c.PostulacionId == postulacionId)).Should().Be(2);
        var asignacionSuplente = await contextoVerificar.AsignacionesEvaluacion
            .AsNoTracking()
            .SingleAsync(a => a.PostulacionId == postulacionId && a.UsuarioEvaluadorId == suplenteC);
        asignacionSuplente.Estado.Should().Be(EstadoAsignacionEvaluacion.Pendiente);
    }

    // HU 39.2 (RF-39 / Concurrencia C1): Dos scopes delegando simultáneamente el mismo conflicto persisten una sola delegación y rechazan la otra con 409 preservando inmutabilidad.
    [Fact]
    public async Task AsignarDelegado_ConDosScopesSimultaneosSobreMismoConflictoC1_PersisteUnaDelegacionYRechazaOtraCon409()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var coordinadorDeclarante = UuidV7.Nuevo();
        var direccionActor = UuidV7.Nuevo();
        var otroCoordinadorActor = UuidV7.Nuevo();
        var delegado1 = UuidV7.Nuevo();
        var delegado2 = UuidV7.Nuevo();

        var conflicto = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorDeclarante,
            RolConflicto.Coordinador,
            "Conflicto de coordinador sujeto a delegaciones concurrentes.",
            "203.0.113.77",
            _fechaBaseUtc);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ConflictosInteres.Add(conflicto);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var barrera = new BarreraPreCommitInterceptor(participantes: 2);
        using var proveedor = CrearProveedorScopesConcurrencia(barrera, _fechaBaseUtc.AddMinutes(10));

        // Act
        var resultados = await Task.WhenAll(
            EjecutarDelegacionEnScopeAsync(proveedor, direccionActor, postulacionId, conflicto.Id, delegado1, TipoDelegado.Direccion),
            EjecutarDelegacionEnScopeAsync(proveedor, otroCoordinadorActor, postulacionId, conflicto.Id, delegado2, TipoDelegado.Coordinador));

        // Assert
        var ganador = resultados.Single(r => r.Exito);
        var perdedor = resultados.Single(r => !r.Exito);

        ganador.Resultado!.EstadoSeguimiento.Should().Be("DELEGADO");
        var errorDominio = perdedor.Error.Should().BeAssignableTo<DomainException>().Subject;
        errorDominio.EstadoHttp.Should().Be(409);
        errorDominio.Codigo.Should().BeOneOf(
            ExcepcionConflictoConcurrencia.CodigoError,
            DelegacionYaAsignadaException.CodigoError);

        await using var contextoVerificar = _fixture.CrearContexto();
        var persistido = await new ConflictoInteresRepository(contextoVerificar).ObtenerPorIdAsync(conflicto.Id);
        persistido!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Delegado);
        persistido.Version.Should().Be(2);
        persistido.UsuarioReemplazoDelegadoId.Should().Be(ganador.Resultado.UsuarioReemplazoDelegadoId);
        persistido.MotivoJustificado.Should().Be("Conflicto de coordinador sujeto a delegaciones concurrentes.");
        persistido.IpOrigen.Should().Be("203.0.113.77");
    }

    // INT-05 / INT-16 (RF-06, RF-39 -> RF-31): ConsultaCodigoExpedientePostulacionRepository lee CodigoPostulacion con AsNoTracking y retorna el GUID canónico si la fila no existe.
    [Fact]
    public async Task ConsultaCodigoExpediente_ConPostulacionSembradaEInexistente_RetornaCodigoOFallbackCanonico()
    {
        // Arrange
        var convocatoriaId = UuidV7.Nuevo();
        var postulacionSembradaId = await SembrarPostulacionRealAsync(convocatoriaId);
        var postulacionInexistenteId = UuidV7.Nuevo();

        await using var contexto = _fixture.CrearContexto();
        var sut = new ConsultaCodigoExpedientePostulacionRepository(contexto);

        // Act
        var codigoExistente = await sut.ObtenerCodigoOAlternativoAsync(postulacionSembradaId);
        var codigoFallback = await sut.ObtenerCodigoOAlternativoAsync(postulacionInexistenteId);
        var accionVacio = () => sut.ObtenerCodigoOAlternativoAsync(Guid.Empty);

        // Assert
        codigoExistente.Should().StartWith("POST-");
        codigoExistente.Length.Should().BeLessThanOrEqualTo(40);
        codigoFallback.Should().Be(postulacionInexistenteId.ToString("D"));
        codigoFallback.Length.Should().Be(36);
        await accionVacio.Should().ThrowAsync<ArgumentException>();
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    private static Task InvocarGuardaIdentificadorVacioAsync(ConflictoInteresRepository repo, string caso)
        => caso switch
        {
            "ObtenerPorId" => repo.ObtenerPorIdAsync(Guid.Empty),
            "ObtenerParaActualizarPorId" => repo.ObtenerParaActualizarPorIdAsync(Guid.Empty),
            "ExisteDeclaranteVacio" => repo.ExisteAsync(Guid.Empty, UuidV7.Nuevo()),
            "ExistePostulacionVacia" => repo.ExisteAsync(UuidV7.Nuevo(), Guid.Empty),
            "ListarPorPostulacion" => repo.ListarPorPostulacionAsync(Guid.Empty),
            "ListarUsuariosConConflicto" => repo.ListarUsuariosConConflictoPorPostulacionAsync(Guid.Empty),
            "ListarPendientesReemplazo" => repo.ListarPendientesReemplazoPorPostulacionAsync(Guid.Empty),
            _ => throw new ArgumentOutOfRangeException(nameof(caso), caso, "Caso no soportado.")
        };

    private static Task<PaginaResultado<ConflictoInteres>> InvocarGuardaPaginadoInvalidoAsync(
        ConflictoInteresRepository repo,
        string caso)
        => caso switch
        {
            "ConvocatoriaVacia" => repo.ListarPaginadoAsync(Guid.Empty, null, 1, 20),
            "EstadoInvalido" => repo.ListarPaginadoAsync(null, (EstadoSeguimientoConflictoInteres)999, 1, 20),
            _ => throw new ArgumentOutOfRangeException(nameof(caso), caso, "Caso no soportado.")
        };

    private static Task<int> InsertarConflictoDirectoAsync(
        PostulacionesDbContext contexto,
        Guid postulacionId,
        Guid convocatoriaId,
        Guid usuarioAuditoriaId,
        string rolDeclarante,
        string motivoJustificado,
        bool irreversible,
        string estadoSeguimiento,
        Guid? asignacionReasignadaId,
        Guid? asignacionReemplazoId,
        Guid? usuarioDelegadoId,
        string? tipoDelegado,
        DateTimeOffset? fechaDelegacion,
        Guid? delegadoPorId)
        => contexto.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.conflictos_interes
                (id, postulacion_id, convocatoria_id, usuario_declarante_id, rol_declarante,
                 motivo_justificado, fecha_declaracion, ip_origen, irreversible, estado_seguimiento,
                 asignacion_reasignada_id, asignacion_reemplazo_id, usuario_reemplazo_delegado_id,
                 tipo_delegado, fecha_delegacion, delegado_por_usuario_id,
                 fecha_creacion, usuario_creacion_id, fecha_ultima_modificacion, usuario_modificacion_id, version)
            VALUES
                ({UuidV7.Nuevo()}, {postulacionId}, {convocatoriaId}, {UuidV7.Nuevo()}, {rolDeclarante},
                 {motivoJustificado}, {_fechaBaseUtc}, {"203.0.113.1"}, {irreversible}, {estadoSeguimiento},
                 {asignacionReasignadaId}, {asignacionReemplazoId}, {usuarioDelegadoId},
                 {tipoDelegado}, {fechaDelegacion}, {delegadoPorId},
                 {_fechaBaseUtc}, {usuarioAuditoriaId}, {_fechaBaseUtc}, {usuarioAuditoriaId}, {1})
            """);

    private async Task<Guid> SembrarPostulacionRealAsync(Guid convocatoriaId)
    {
        var usuarioPostulanteId = UuidV7.Nuevo();
        var programaId = UuidV7.Nuevo();
        var periodoId = UuidV7.Nuevo();
        var documentoRequeridoId = UuidV7.Nuevo();
        var documentoNumerico = ((uint)usuarioPostulanteId.GetHashCode() % 900_000_000u + 100_000_000u)
            .ToString(System.Globalization.CultureInfo.InvariantCulture);
        var documentoIdentidad = $"V-{documentoNumerico}";

        var postulante = Postulante.Crear(
            personaId: null,
            usuarioPostulanteId,
            documentoIdentidad,
            "Ana",
            "Pérez",
            new DatosContacto($"ana-{usuarioPostulanteId:N}@example.com", "+59170000000"),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _fechaBaseUtc.AddDays(-5));

        var borrador = BorradorPostulacion.Crear(
            postulante.Id,
            convocatoriaId,
            programaId,
            periodoId,
            usuarioPostulanteId,
            _fechaBaseUtc.AddHours(-2));
        borrador.RegistrarOReemplazarDocumento(
            documentoRequeridoId,
            "cedula.pdf",
            "application/pdf",
            1024,
            $"gs://ascenso/borradores/{usuarioPostulanteId:N}.pdf",
            new string('a', 64),
            usuarioPostulanteId,
            _fechaBaseUtc.AddHours(-1));

        var postulacion = Postulacion.CrearDesdeBorrador(
            borrador,
            [new DocumentoRequeridoConvocatoria(documentoRequeridoId, "CEDULA", "Cédula", null, true, ["application/pdf"], 5)],
            usuarioPostulanteId,
            _fechaBaseUtc);
        borrador.MarcarComoEnviado(usuarioPostulanteId, _fechaBaseUtc);

        await using var contexto = _fixture.CrearContexto();
        await new PostulanteRepository(contexto).AgregarAsync(postulante);
        await new BorradorPostulacionRepository(contexto).AgregarAsync(borrador);
        await new PostulacionRepository(contexto).AgregarAsync(postulacion);
        await contexto.GuardarCambiosAsync();

        return postulacion.Id;
    }

    private async Task<(ComiteEvaluador Comite, Dictionary<Guid, AsignacionEvaluacion> AsignacionesPorUsuario)>
        SembrarComiteYAsignacionesAsync(
            Guid convocatoriaId,
            Guid postulacionId,
            Guid coordinadorId,
            Guid[] usuariosComite,
            Guid[] usuariosAsignados,
            DateTimeOffset ahora)
    {
        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            convocatoriaId,
            $"Comité Persistencia Conflictos {Guid.NewGuid():N}",
            usuariosComite[0],
            ahora.AddHours(-2),
            coordinadorId);

        for (var i = 1; i < usuariosComite.Length; i++)
        {
            comite.AgregarMiembro(usuariosComite[i], TipoEvaluador.Interno, ahora.AddHours(-1).AddMinutes(i), coordinadorId);
        }

        var mapaAsignaciones = new Dictionary<Guid, AsignacionEvaluacion>();
        await using var contexto = _fixture.CrearContexto();
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuario in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuario);
            var asignacion = AsignacionEvaluacion.Crear(
                comite,
                miembro.Id,
                postulacionId,
                ahora.AddMinutes(-30),
                ahora.AddDays(5),
                coordinadorId);
            mapaAsignaciones[usuario] = asignacion;
            contexto.AsignacionesEvaluacion.Add(asignacion);
        }

        await contexto.GuardarCambiosAsync();
        return (comite, mapaAsignaciones);
    }

    private async Task<(Guid CriterioId, Guid RubricaId, Dictionary<Guid, AsignacionEvaluacion> AsignacionesPorUsuario)>
        SembrarRubricaComiteYAsignacionesAsync(
            Guid convocatoriaId,
            Guid postulacionId,
            Guid coordinadorId,
            Guid[] usuariosComite,
            Guid[] usuariosAsignados,
            DateTimeOffset ahora)
    {
        var programaId = UuidV7.Nuevo();
        var rubrica = RubricaEvaluacion.Crear(programaId, convocatoriaId, $"Rúbrica {Guid.NewGuid():N}", ahora.AddHours(-3), coordinadorId);
        var criterio = rubrica.AgregarCriterio("Evaluación integral", "Puntaje global", 100.00m, 0.00m, 100.00m, ahora.AddHours(-2), coordinadorId);
        rubrica.Publicar(ahora.AddHours(-2).AddMinutes(5), coordinadorId);

        var comite = ComiteEvaluador.Crear(programaId, convocatoriaId, $"Comité {Guid.NewGuid():N}", usuariosComite[0], ahora.AddHours(-2), coordinadorId);
        for (var i = 1; i < usuariosComite.Length; i++)
        {
            comite.AgregarMiembro(usuariosComite[i], TipoEvaluador.Interno, ahora.AddHours(-1).AddMinutes(i), coordinadorId);
        }

        var mapa = new Dictionary<Guid, AsignacionEvaluacion>();
        await using var contexto = _fixture.CrearContexto();
        contexto.Rubricas.Add(rubrica);
        contexto.ComitesEvaluadores.Add(comite);

        foreach (var usuario in usuariosAsignados)
        {
            var miembro = comite.Miembros.Single(m => m.UsuarioEvaluadorId == usuario);
            var asignacion = AsignacionEvaluacion.Crear(comite, miembro.Id, postulacionId, ahora.AddMinutes(-30), ahora.AddDays(5), coordinadorId);
            mapa[usuario] = asignacion;
            contexto.AsignacionesEvaluacion.Add(asignacion);
        }

        await contexto.GuardarCambiosAsync();
        return (criterio.Id, rubrica.Id, mapa);
    }

    private async Task<Evaluacion> SembrarEvaluacionDefinitivaAsync(
        Guid asignacionId,
        Guid rubricaId,
        Guid criterioId,
        Guid evaluadorId,
        decimal puntaje,
        DateTimeOffset fechaEnvio)
    {
        await using var contexto = _fixture.CrearContexto();
        var asignacion = await contexto.AsignacionesEvaluacion.SingleAsync(a => a.Id == asignacionId);
        var rubrica = await contexto.Rubricas.Include(r => r.Criterios).SingleAsync(r => r.Id == rubricaId);

        var evaluacion = Evaluacion.CrearBorrador(
            asignacion,
            rubrica,
            [new DatosCalificacionCriterio(criterioId, puntaje, "Calificación registrada para prueba.")],
            "Comentarios generales.",
            fechaEnvio.AddMinutes(-5),
            evaluadorId);
        asignacion.IniciarEvaluacion(fechaEnvio.AddMinutes(-5), evaluadorId);
        evaluacion.EnviarDefinitiva(rubrica, asignacion.FechaLimiteEvaluacion, fechaEnvio, evaluadorId);
        asignacion.CompletarEvaluacion(fechaEnvio, evaluadorId);

        contexto.Evaluaciones.Add(evaluacion);
        await contexto.GuardarCambiosAsync();
        return evaluacion;
    }

    private static ResultadoConsolidadoRanking CrearResultadoProvisional(
        Guid convocatoriaId,
        Guid postulacionId,
        decimal puntajeConsolidado,
        int cantidadEvaluaciones,
        DateTimeOffset fechaConsolidacion,
        Guid actorId)
        => ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId,
                postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: cantidadEvaluaciones,
                puntajeConsolidado: puntajeConsolidado,
                diferenciaEntreEvaluadores: 6.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            fechaConsolidacion,
            actorId);

    private PostulacionesDbContext CrearContextoConInterceptor(IInterceptor interceptor)
    {
        var opciones = new DbContextOptionsBuilder<PostulacionesDbContext>()
            .UseNpgsql(
                _fixture.CadenaConexion,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
            .AddInterceptors(interceptor)
            .Options;

        return new PostulacionesDbContext(opciones);
    }

    private ServiceProvider CrearProveedorScopesConcurrencia(
        IInterceptor interceptor,
        DateTimeOffset instanteUtc)
    {
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddDbContext<PostulacionesDbContext>(opciones =>
            opciones.UseNpgsql(
                    _fixture.CadenaConexion,
                    npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
                .AddInterceptors(interceptor));
        servicios.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PostulacionesDbContext>());
        servicios.AddScoped<IConflictoInteresRepository, ConflictoInteresRepository>();
        servicios.AddScoped<IConsultaContextoConflictoInteresRepository, ConsultaContextoConflictoInteresRepository>();
        servicios.AddScoped<IAsignacionEvaluacionRepository, AsignacionEvaluacionRepository>();
        servicios.AddScoped<IConsultaAsignacionParaEvaluacionRepository, ConsultaAsignacionParaEvaluacionRepository>();
        servicios.AddScoped<IEvaluacionRepository, EvaluacionRepository>();
        servicios.AddScoped<IComiteEvaluadorRepository, ComiteEvaluadorRepository>();
        servicios.AddScoped<IResultadoConsolidadoRepository, ResultadoConsolidadoRepository>();
        servicios.AddScoped<IVerificadorConflictoInteresDecisor, VerificadorConflictoInteresDecisor>();
        servicios.AddScoped<IPublicadorAuditoria, PublicadorAuditoriaSinOperacion>();
        servicios.AddScoped<IRegistradorFalloAuditoria, RegistradorFalloAuditoriaLogger>();
        servicios.AddScoped<IConsultaCodigoExpedientePostulacion, ConsultaCodigoExpedientePostulacionRepository>();
        servicios.AddScoped<IPublicadorEventosComite, PublicadorEventosComiteSinOperacion>();
        servicios.AddSingleton(Substitute.For<IConsolidadorPostulacionEvaluacion>());
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(instanteUtc));
        return servicios.BuildServiceProvider();
    }

    private static async Task<(Guid UsuarioId, bool Exito, ConflictoInteresDto? Resultado, Exception? Error)>
        EjecutarRegistroEnScopeAsync(
            IServiceProvider proveedor,
            Guid usuarioId,
            string[] permisos,
            Guid postulacionId,
            string motivo)
    {
        using var scope = proveedor.CreateScope();
        var sp = scope.ServiceProvider;
        var handler = new RegistrarConflictoInteresCommandHandler(
            new UsuarioActualFijo(usuarioId),
            new PermisosUsuarioActualFijo(permisos),
            sp.GetRequiredService<IConflictoInteresRepository>(),
            sp.GetRequiredService<IConsultaContextoConflictoInteresRepository>(),
            sp.GetRequiredService<IAsignacionEvaluacionRepository>(),
            sp.GetRequiredService<IConsultaAsignacionParaEvaluacionRepository>(),
            sp.GetRequiredService<IEvaluacionRepository>(),
            sp.GetRequiredService<IComiteEvaluadorRepository>(),
            sp.GetRequiredService<IResultadoConsolidadoRepository>(),
            sp.GetRequiredService<IConsolidadorPostulacionEvaluacion>(),
            sp.GetRequiredService<IPublicadorAuditoria>(),
            sp.GetRequiredService<IRegistradorFalloAuditoria>(),
            sp.GetRequiredService<IConsultaCodigoExpedientePostulacion>(),
            sp.GetRequiredService<IPublicadorEventosComite>(),
            sp.GetRequiredService<IUnitOfWork>(),
            new RegistrarConflictoInteresCommandValidator(),
            sp.GetRequiredService<TimeProvider>());

        try
        {
            var dto = await handler.HandleAsync(new RegistrarConflictoInteresCommand(postulacionId, motivo));
            return (usuarioId, true, dto, null);
        }
        catch (Exception ex)
        {
            return (usuarioId, false, null, ex);
        }
    }

    private static async Task<(Guid UsuarioId, bool Exito, ConflictoInteresDto? Resultado, Exception? Error)>
        EjecutarDelegacionEnScopeAsync(
            IServiceProvider proveedor,
            Guid actorId,
            Guid postulacionId,
            Guid conflictoId,
            Guid delegadoId,
            TipoDelegado tipoDelegado)
    {
        using var scope = proveedor.CreateScope();
        var sp = scope.ServiceProvider;
        var handler = new AsignarDelegadoConflictoInteresCommandHandler(
            new UsuarioActualFijo(actorId),
            sp.GetRequiredService<IConflictoInteresRepository>(),
            sp.GetRequiredService<IVerificadorConflictoInteresDecisor>(),
            sp.GetRequiredService<IPublicadorAuditoria>(),
            sp.GetRequiredService<IRegistradorFalloAuditoria>(),
            sp.GetRequiredService<IUnitOfWork>(),
            new AsignarDelegadoConflictoInteresCommandValidator(),
            sp.GetRequiredService<TimeProvider>());

        try
        {
            var dto = await handler.HandleAsync(new AsignarDelegadoConflictoInteresCommand(
                postulacionId,
                conflictoId,
                delegadoId,
                tipoDelegado));
            return (actorId, true, dto, null);
        }
        catch (Exception ex)
        {
            return (actorId, false, null, ex);
        }
    }

    private static RegistrarConflictoInteresCommandHandler CrearRegistrarHandler(
        PostulacionesDbContext contexto,
        Guid usuarioId,
        string[] permisos,
        DateTimeOffset instanteUtc)
        => new(
            new UsuarioActualFijo(usuarioId),
            new PermisosUsuarioActualFijo(permisos),
            new ConflictoInteresRepository(contexto),
            new ConsultaContextoConflictoInteresRepository(contexto),
            new AsignacionEvaluacionRepository(contexto),
            new ConsultaAsignacionParaEvaluacionRepository(contexto),
            new EvaluacionRepository(contexto),
            new ComiteEvaluadorRepository(contexto),
            new ResultadoConsolidadoRepository(contexto),
            Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            new PublicadorAuditoriaSinOperacion(),
            Substitute.For<IRegistradorFalloAuditoria>(),
            new ConsultaCodigoExpedientePostulacionRepository(contexto),
            new PublicadorEventosComiteSinOperacion(),
            contexto,
            new RegistrarConflictoInteresCommandValidator(),
            new FakeTimeProvider(instanteUtc));

    private sealed class BarreraPreCommitInterceptor : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _liberados = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _pendientes;

        public BarreraPreCommitInterceptor(int participantes)
        {
            _pendientes = participantes;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Decrement(ref _pendientes) <= 0)
            {
                _liberados.TrySetResult();
            }

            await _liberados.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class MutadorExternoPreCommitInterceptor(Func<Task> accionExterna) : SaveChangesInterceptor
    {
        private int _ejecutado;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref _ejecutado, 1) == 0)
            {
                await accionExterna();
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class UsuarioActualFijo(Guid usuarioId) : IUsuarioActual
    {
        public Guid UsuarioId { get; } = usuarioId;

        public bool EstaAutenticado => true;
    }

    private sealed class PermisosUsuarioActualFijo(string[] permisosActivos) : IPermisosUsuarioActual
    {
        public bool TienePermiso(string permiso)
            => permisosActivos.Any(p => string.Equals(p, permiso, StringComparison.OrdinalIgnoreCase));
    }
}

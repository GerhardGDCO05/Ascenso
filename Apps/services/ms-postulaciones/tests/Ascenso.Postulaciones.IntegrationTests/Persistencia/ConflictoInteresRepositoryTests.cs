using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Consolidacion.ObjetosValor;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Persistence;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.IntegrationTests.Persistencia;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ConflictoInteresRepositoryTests
{
    private readonly PostgreSqlFixture _fixture;

    public ConflictoInteresRepositoryTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Debe_PersistirConsultarYPaginarConflictosEnPostgreSqlReal_Cuando_SeUsanTodosLosMetodosDelRepositorio()
    {
        var convocatoriaId = Guid.CreateVersion7();
        var otraConvocatoriaId = Guid.CreateVersion7();
        var programaId = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluador1Id = Guid.CreateVersion7();
        var evaluador2Id = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        var comite = ComiteEvaluador.Crear(
            programaId,
            convocatoriaId,
            "Comité Repositorio Conflictos",
            evaluador1Id,
            ahora.AddHours(-2),
            coordinadorId);
        var miembro2 = comite.AgregarMiembro(evaluador2Id, TipoEvaluador.Externo, ahora.AddHours(-1), coordinadorId);
        var miembro1 = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluador1Id);

        var asignacion1 = AsignacionEvaluacion.Crear(
            comite,
            miembro1.Id,
            postulacionId,
            ahora.AddMinutes(-30),
            ahora.AddDays(5),
            coordinadorId);
        var asignacion2 = AsignacionEvaluacion.Crear(
            comite,
            miembro2.Id,
            postulacionId,
            ahora.AddMinutes(-30),
            ahora.AddDays(5),
            coordinadorId);

        var conflictoPendiente = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            evaluador1Id,
            RolConflicto.Evaluador,
            "Relación académica directa previa con el candidato.",
            "198.51.100.20",
            ahora.AddMinutes(-10),
            asignacionReasignadaId: asignacion1.Id);

        var conflictoCoordinador = ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            "Parentesco cercano declarado sobre la postulación.",
            "198.51.100.21",
            ahora.AddMinutes(-5));

        var conflictoOtraConvocatoria = ConflictoInteres.Registrar(
            Guid.CreateVersion7(),
            otraConvocatoriaId,
            coordinadorId,
            RolConflicto.Coordinador,
            "Conflicto en otra convocatoria para validar filtros.",
            null,
            ahora);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repo = new ConflictoInteresRepository(contextoSemilla);
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.AddRange(asignacion1, asignacion2);
            await repo.AgregarAsync(conflictoPendiente);
            await repo.AgregarAsync(conflictoCoordinador);
            await repo.AgregarAsync(conflictoOtraConvocatoria);
            await contextoSemilla.GuardarCambiosAsync();
        }

        await using (var contextoLectura = _fixture.CrearContexto())
        {
            var repo = new ConflictoInteresRepository(contextoLectura);

            var porId = await repo.ObtenerPorIdAsync(conflictoPendiente.Id);
            porId.Should().NotBeNull();
            porId!.IpOrigen.Should().Be("198.51.100.20");
            contextoLectura.Entry(porId).State.Should().Be(EntityState.Detached);

            (await repo.ExisteAsync(evaluador1Id, postulacionId)).Should().BeTrue();
            (await repo.ExisteAsync(evaluador2Id, postulacionId)).Should().BeFalse();

            var porPostulacion = await repo.ListarPorPostulacionAsync(postulacionId);
            porPostulacion.Select(c => c.Id).Should().Equal(conflictoPendiente.Id, conflictoCoordinador.Id);

            var usuariosConConflicto = await repo.ListarUsuariosConConflictoPorPostulacionAsync(postulacionId);
            usuariosConConflicto.Should().BeEquivalentTo([evaluador1Id, coordinadorId]);

            var paginaSoloPendientes = await repo.ListarPaginadoAsync(
                convocatoriaId,
                EstadoSeguimientoConflictoInteres.ReemplazoPendiente,
                pagina: 1,
                tamano: 10);
            paginaSoloPendientes.Total.Should().Be(1);
            paginaSoloPendientes.Items.Should().ContainSingle(c => c.Id == conflictoPendiente.Id);

            var paginaConvocatoria = await repo.ListarPaginadoAsync(
                convocatoriaId,
                estadoSeguimiento: null,
                pagina: 1,
                tamano: 1);
            paginaConvocatoria.Total.Should().Be(2);
            paginaConvocatoria.Items.Should().ContainSingle(c => c.Id == conflictoPendiente.Id);
        }

        // ListarPendientesReemplazoPorPostulacionAsync debe retornar entidades rastreadas para cierre RF-06
        await using (var contextoCierre = _fixture.CrearContexto())
        {
            var repo = new ConflictoInteresRepository(contextoCierre);
            var pendientes = await repo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId);
            pendientes.Should().ContainSingle(c => c.Id == conflictoPendiente.Id);
            contextoCierre.Entry(pendientes[0]).State.Should().Be(EntityState.Unchanged);

            pendientes[0].MarcarReemplazado(asignacion2.Id, ahora.AddMinutes(5), coordinadorId);
            await contextoCierre.GuardarCambiosAsync();
        }

        await using (var contextoVerificacion = _fixture.CrearContexto())
        {
            var repo = new ConflictoInteresRepository(contextoVerificacion);
            var actualizado = await repo.ObtenerPorIdAsync(conflictoPendiente.Id);
            actualizado!.EstadoSeguimiento.Should().Be(EstadoSeguimientoConflictoInteres.Reemplazado);
            actualizado.AsignacionReemplazoId.Should().Be(asignacion2.Id);
            actualizado.Version.Should().Be(2);

            (await repo.ListarPendientesReemplazoPorPostulacionAsync(postulacionId)).Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Debe_DerivarConvocatoriaDesdeAsignacionesOResultadosConsolidados_Cuando_SeConsultaContextoEnPostgreSqlReal()
    {
        var convocatoriaPorAsignacion = Guid.CreateVersion7();
        var convocatoriaPorConsolidado = Guid.CreateVersion7();
        var postulacionConAsignacion = Guid.CreateVersion7();
        var postulacionSoloConsolidado = Guid.CreateVersion7();
        var postulacionSinContexto = Guid.CreateVersion7();
        var coordinadorId = Guid.CreateVersion7();
        var evaluadorId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 29, 13, 0, 0, TimeSpan.Zero);

        var comite = ComiteEvaluador.Crear(
            Guid.CreateVersion7(),
            convocatoriaPorAsignacion,
            "Comité Contexto Conflicto",
            evaluadorId,
            ahora.AddHours(-1),
            coordinadorId);
        var miembro = comite.Miembros.Single();

        var asignacion = AsignacionEvaluacion.Crear(
            comite,
            miembro.Id,
            postulacionConAsignacion,
            ahora.AddMinutes(-30),
            ahora.AddDays(3),
            coordinadorId);

        var consolidado = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaPorConsolidado,
                postulacionSoloConsolidado,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: 84.00m,
                diferenciaEntreEvaluadores: 4.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            ahora,
            coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            contextoSemilla.AsignacionesEvaluacion.Add(asignacion);
            contextoSemilla.ResultadosConsolidadosRanking.Add(consolidado);
            await contextoSemilla.GuardarCambiosAsync();
        }

        await using var contextoConsulta = _fixture.CrearContexto();
        var repoContexto = new ConsultaContextoConflictoInteresRepository(contextoConsulta);

        (await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionConAsignacion))
            .Should().Be(convocatoriaPorAsignacion);
        (await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionSoloConsolidado))
            .Should().Be(convocatoriaPorConsolidado);
        (await repoContexto.ObtenerConvocatoriaIdPorPostulacionAsync(postulacionSinContexto))
            .Should().BeNull();
    }

    [Fact]
    public async Task Debe_TraducirViolacionDeIndiceUnicoEnPostgreSqlRealAConflictoInteresYaDeclarado()
    {
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

        await using (var contexto1 = _fixture.CrearContexto())
        {
            contexto1.ConflictosInteres.Add(ConflictoInteres.Registrar(
                postulacionId,
                convocatoriaId,
                usuarioId,
                RolConflicto.Coordinador,
                "Primera declaración irreversible del coordinador.",
                null,
                ahora));
            await contexto1.GuardarCambiosAsync();
        }

        await using var contexto2 = _fixture.CrearContexto();
        contexto2.ConflictosInteres.Add(ConflictoInteres.Registrar(
            postulacionId,
            convocatoriaId,
            usuarioId,
            RolConflicto.Coordinador,
            "Segunda declaración duplicada que debe chocar contra el índice único.",
            null,
            ahora.AddMinutes(1)));

        var guardarDuplicado = () => contexto2.GuardarCambiosAsync();

        var ex = (await guardarDuplicado.Should().ThrowAsync<ConflictoInteresYaDeclaradoException>()).Which;
        ex.Codigo.Should().Be(ConflictoInteresYaDeclaradoException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
    }

    [Fact]
    public async Task Debe_EliminarResultadoConsolidadoProvisionalTransaccionalmenteSinErroresDeTrackingNiVersion_EnPostgreSqlReal()
    {
        var convocatoriaId = Guid.CreateVersion7();
        var postulacionId = Guid.CreateVersion7();
        var actorId = Guid.CreateVersion7();
        var ahora = new DateTimeOffset(2026, 11, 29, 14, 30, 0, TimeSpan.Zero);

        var provisional = ResultadoConsolidadoRanking.Crear(
            new ResultadoCalculoConsolidacion(
                convocatoriaId,
                postulacionId,
                excepcionEvaluadorUnico: false,
                justificacionEvaluadorUnico: null,
                autorizadorExcepcionId: null,
                cantidadEvaluacionesValidas: 2,
                puntajeConsolidado: 82.00m,
                diferenciaEntreEvaluadores: 6.00m,
                umbralDiscrepanciaAplicado: 20.00m,
                alertaDiscrepancia: false),
            ahora,
            actorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ResultadosConsolidadosRanking.Add(provisional);
            await contextoSemilla.GuardarCambiosAsync();
        }

        await using (var contextoEliminar = _fixture.CrearContexto())
        {
            var repo = new ResultadoConsolidadoRepository(contextoEliminar);
            var rastreado = await repo.ObtenerParaActualizarPorPostulacionAsync(postulacionId);
            rastreado.Should().NotBeNull();

            repo.Eliminar(rastreado!);
            await contextoEliminar.GuardarCambiosAsync();
        }

        await using var contextoVerificar = _fixture.CrearContexto();
        var restante = await new ResultadoConsolidadoRepository(contextoVerificar)
            .ObtenerPorPostulacionAsync(postulacionId);
        restante.Should().BeNull();
    }

    [Fact]
    public void Debe_RegistrarRepositoriosDeConflictosEnDi_Cuando_SeConfiguraInfraestructura()
    {
        var servicios = new ServiceCollection();
        servicios.AgregarInfraestructuraPostulaciones(
            PostulacionesDbContextFactory.CadenaConexionPorDefecto);

        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IConflictoInteresRepository)
            && d.ImplementationType == typeof(ConflictoInteresRepository)
            && d.Lifetime == ServiceLifetime.Scoped);

        servicios.Should().Contain(d =>
            d.ServiceType == typeof(IConsultaContextoConflictoInteresRepository)
            && d.ImplementationType == typeof(ConsultaContextoConflictoInteresRepository)
            && d.Lifetime == ServiceLifetime.Scoped);
    }
}

using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence.Repositorios;
using Ascenso.Postulaciones.IntegrationTests.Compartido;
using Ascenso.Postulaciones.IntegrationTests.Persistencia;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NSubstitute;

namespace Ascenso.Postulaciones.IntegrationTests.RF06_Comites;

// RF-06 (HU 6.3): Persistencia real en PostgreSQL (Testcontainers), contrato de ExcepcionEvaluadorUnicoRepository, CHECK, trigger inmutable y concurrencia.
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class ExcepcionEvaluadorUnicoPostgreSqlTests
{
    private static readonly DateTimeOffset _fechaBaseUtc = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlFixture _fixture;

    public ExcepcionEvaluadorUnicoPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    // HU 6.3 (RF-06): Persiste y recarga la autorización de excepción con justificación recortada y fecha normalizada a UTC.
    [Fact]
    public async Task CicloVidaPersistencia_PersistirYRecargarExcepcionEvaluadorUnico_ConservaTodosLosCamposEnUtc()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var correlacionId = UuidV7.Nuevo();
        var fechaOffsetLocal = new DateTimeOffset(2026, 11, 24, 15, 30, 0, TimeSpan.FromHours(-4));
        var fechaUtcEsperada = new DateTimeOffset(2026, 11, 24, 19, 30, 0, TimeSpan.Zero);
        const string justificacion = "Único especialista certificado disponible en el área de energía nuclear.";

        Guid autorizacionId;

        // Act
        await using (var contextoEscritura = _fixture.CrearContexto())
        {
            var repositorio = new ExcepcionEvaluadorUnicoRepository(contextoEscritura);
            var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
                postulacionId,
                $"  {justificacion}  ",
                fechaOffsetLocal,
                coordinadorId,
                correlacionId);
            autorizacionId = autorizacion.Id;

            await repositorio.AgregarAsync(autorizacion);
            await contextoEscritura.GuardarCambiosAsync();
        }

        // Assert
        await using var contextoLectura = _fixture.CrearContexto();
        var repoLectura = new ExcepcionEvaluadorUnicoRepository(contextoLectura);
        var recargada = await repoLectura.ObtenerPorPostulacionAsync(postulacionId);
        var inexistente = await repoLectura.ObtenerPorPostulacionAsync(UuidV7.Nuevo());

        recargada.Should().NotBeNull();
        recargada!.Id.Should().Be(autorizacionId);
        recargada.PostulacionId.Should().Be(postulacionId);
        recargada.Justificacion.Should().Be(justificacion);
        recargada.UsuarioAutorId.Should().Be(coordinadorId);
        recargada.FechaCreacion.Should().Be(fechaUtcEsperada);
        recargada.FechaCreacion.Offset.Should().Be(TimeSpan.Zero);
        recargada.CorrelacionId.Should().Be(correlacionId);
        inexistente.Should().BeNull();
    }

    // HU 6.3 (RF-06): ExcepcionEvaluadorUnicoRepository rechaza contexto nulo, entidad nula y Guid.Empty.
    [Fact]
    public async Task ConstructorYGuardas_ConParametrosNulosOVacios_LanzaExcepcionDeArgumento()
    {
        // Arrange
        await using var contexto = _fixture.CrearContexto();
        var repositorio = new ExcepcionEvaluadorUnicoRepository(contexto);

        // Act
        var ctorNulo = () => new ExcepcionEvaluadorUnicoRepository(null!);
        var agregarNulo = () => repositorio.AgregarAsync(null!);
        var porPostulacionVacio = () => repositorio.ObtenerPorPostulacionAsync(Guid.Empty);

        // Assert
        ctorNulo.Should().Throw<ArgumentNullException>();
        await agregarNulo.Should().ThrowAsync<ArgumentNullException>();
        await porPostulacionVacio.Should().ThrowAsync<ArgumentException>();
    }

    // HU 6.3 (RF-06): El índice único ux_excepciones_evaluador_unico_postulacion traduce duplicados a 409 EXCEPCION_EVALUADOR_UNICO_YA_AUTORIZADA.
    [Fact]
    public async Task AutorizarExcepcion_ConPostulacionDuplicada_TraduceIndiceUnicoA409ExcepcionYaAutorizada()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();

        await using (var contexto1 = _fixture.CrearContexto())
        {
            var repo1 = new ExcepcionEvaluadorUnicoRepository(contexto1);
            await repo1.AgregarAsync(AutorizacionExcepcionEvaluadorUnico.Crear(
                postulacionId,
                "Primera autorización legítima registrada para la postulación.",
                _fechaBaseUtc,
                coordinadorId,
                UuidV7.Nuevo()));
            await contexto1.GuardarCambiosAsync();
        }

        // Act
        await using var contexto2 = _fixture.CrearContexto();
        var repo2 = new ExcepcionEvaluadorUnicoRepository(contexto2);
        await repo2.AgregarAsync(AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            "Segunda autorización duplicada para la misma postulación.",
            _fechaBaseUtc.AddMinutes(5),
            coordinadorId,
            UuidV7.Nuevo()));
        var guardarDuplicada = () => contexto2.GuardarCambiosAsync();

        // Assert
        var ex = (await guardarDuplicada.Should().ThrowAsync<ExcepcionEvaluadorUnicoYaAutorizadaException>()).Which;
        ex.Codigo.Should().Be(ExcepcionEvaluadorUnicoYaAutorizadaException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
    }

    // HU 6.3 (RF-06): PostgreSQL impide justificación corta por CHECK y rechaza UPDATE y DELETE por trigger append-only dejando la fila intacta.
    [Fact]
    public async Task ExcepcionPersistencia_ConJustificacionCortaYModificacionOEliminacion_RechazaPorCheckYTriggerManteniendoFilaIntacta()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var correlacionId = UuidV7.Nuevo();
        const string justificacionOriginal = "Justificación inmutable protegida por trigger en PostgreSQL.";

        Guid autorizacionId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repo = new ExcepcionEvaluadorUnicoRepository(contextoSemilla);
            var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
                postulacionId,
                justificacionOriginal,
                _fechaBaseUtc,
                coordinadorId,
                correlacionId);
            autorizacionId = autorizacion.Id;

            await repo.AgregarAsync(autorizacion);
            await contextoSemilla.GuardarCambiosAsync();
        }

        // Act
        await using var contextoSql = _fixture.CrearContexto();
        var insertarJustificacionCorta = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.excepciones_evaluador_unico
                (id, postulacion_id, justificacion, fecha_autorizacion, usuario_autorizador_id, correlacion_id)
            VALUES
                ({UuidV7.Nuevo()}, {UuidV7.Nuevo()}, {"   corta   "}, {_fechaBaseUtc}, {coordinadorId}, {UuidV7.Nuevo()})
            """);

        var intentarUpdate = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE postulaciones.excepciones_evaluador_unico
            SET justificacion = 'Intento de edición silenciosa de la justificación.'
            WHERE id = {autorizacionId}
            """);

        var intentarDelete = () => contextoSql.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM postulaciones.excepciones_evaluador_unico
            WHERE id = {autorizacionId}
            """);

        // Assert
        var exCheck = (await insertarJustificacionCorta.Should().ThrowAsync<PostgresException>()).Which;
        exCheck.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        exCheck.ConstraintName.Should().Be("ck_excepciones_justificacion_no_vacia");

        var exUpdate = (await intentarUpdate.Should().ThrowAsync<PostgresException>()).Which;
        exUpdate.SqlState.Should().Be(PostgresErrorCodes.RaiseException);

        var exDelete = (await intentarDelete.Should().ThrowAsync<PostgresException>()).Which;
        exDelete.SqlState.Should().Be(PostgresErrorCodes.RaiseException);

        await using var contextoVerificacion = _fixture.CrearContexto();
        var filaIntacta = await new ExcepcionEvaluadorUnicoRepository(contextoVerificacion)
            .ObtenerPorPostulacionAsync(postulacionId);

        filaIntacta.Should().NotBeNull();
        filaIntacta!.Id.Should().Be(autorizacionId);
        filaIntacta.PostulacionId.Should().Be(postulacionId);
        filaIntacta.Justificacion.Should().Be(justificacionOriginal);
        filaIntacta.UsuarioAutorId.Should().Be(coordinadorId);
        filaIntacta.FechaCreacion.Should().Be(_fechaBaseUtc);
        filaIntacta.CorrelacionId.Should().Be(correlacionId);
    }

    // HU 6.3 (RF-06 / Concurrencia): Dos autorizaciones simultáneas para la misma postulación confirman una y rechazan la otra con 409.
    [Fact]
    public async Task AutorizarExcepcion_ConDosScopesConcurrentesParaMismaPostulacion_ConfirmaUnaYRechazaOtraCon409()
    {
        // Arrange
        var postulacionId = UuidV7.Nuevo();
        var coordinadorId = UuidV7.Nuevo();
        var listo1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var listo2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var barrera = Task.WhenAll(listo1.Task, listo2.Task);

        // Act
        var resultados = await Task.WhenAll(
            Task.Run(() => EjecutarAutorizacionConcurrenteAsync(
                postulacionId,
                coordinadorId,
                "Autorización concurrente 1 para excepción de evaluador único.",
                listo1,
                barrera)),
            Task.Run(() => EjecutarAutorizacionConcurrenteAsync(
                postulacionId,
                coordinadorId,
                "Autorización concurrente 2 para excepción de evaluador único.",
                listo2,
                barrera)));

        // Assert
        resultados.Count(resultado => resultado.Exito).Should().Be(1);
        resultados.Count(resultado => resultado.Excepcion is not null).Should().Be(1);

        var conflicto = resultados.Single(resultado => resultado.Excepcion is not null).Excepcion
            .Should().BeOfType<ExcepcionEvaluadorUnicoYaAutorizadaException>().Subject;
        conflicto.Codigo.Should().Be(ExcepcionEvaluadorUnicoYaAutorizadaException.CodigoError);
        conflicto.EstadoHttp.Should().Be(409);

        await using var contextoFinal = _fixture.CrearContexto();
        var totalFilas = await contextoFinal.ExcepcionesEvaluadorUnico
            .CountAsync(e => e.PostulacionId == postulacionId);
        totalFilas.Should().Be(1);
    }

    // HU 6.3 (RF-06 / RN-POS-04): Sin excepción rechaza 1 evaluador (422) sin guardar; tras persistir excepción, confirma 1 evaluador en PostgreSQL.
    [Fact]
    public async Task FlujoIntegralExcepcion_SinExcepcionRechaza422YLuegoAutorizaYConfirmaAsignacionEnPostgreSql()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var evaluadorUnicoId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var fechaLimite = _fechaBaseUtc.AddDays(7);
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        Guid comiteId;

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var repoComite = new ComiteEvaluadorRepository(contextoSemilla);
            var comite = ComiteEvaluador.Crear(
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                "Comité Flujo Integral Excepción PostgreSQL",
                evaluadorUnicoId,
                _fechaBaseUtc,
                coordinadorId);
            comiteId = comite.Id;

            await repoComite.AgregarAsync(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(coordinadorId);

        var comandoUnEvaluador = new AsignarEvaluadoresPostulacionCommand(
            comiteId,
            postulacionId,
            fechaLimite,
            UsuariosEvaluadoresIds: [evaluadorUnicoId]);

        // Act
        EvaluadoresInsuficientesException excepcionSinAutorizacion;
        await using (var contextoSinExcepcion = _fixture.CrearContexto())
        {
            var handlerAsignar = new AsignarEvaluadoresPostulacionCommandHandler(
                usuarioActual,
                new ComiteEvaluadorRepository(contextoSinExcepcion),
                new AsignacionEvaluacionRepository(contextoSinExcepcion),
                new ExcepcionEvaluadorUnicoRepository(contextoSinExcepcion),
                new ConflictoInteresRepository(contextoSinExcepcion),
                new ConsultaCodigoExpedientePostulacionRepository(contextoSinExcepcion),
                Substitute.For<IPublicadorEventosComite>(),
                contextoSinExcepcion,
                new AsignarEvaluadoresPostulacionCommandValidator(),
                reloj);

            var intentoSinExcepcion = () => handlerAsignar.HandleAsync(comandoUnEvaluador);
            excepcionSinAutorizacion = (await intentoSinExcepcion.Should().ThrowAsync<EvaluadoresInsuficientesException>()).Which;
        }

        int asignacionesTrasRechazo;
        await using (var contextoVerificacionVacio = _fixture.CrearContexto())
        {
            asignacionesTrasRechazo = (await new AsignacionEvaluacionRepository(contextoVerificacionVacio)
                .ListarPorPostulacionAsync(postulacionId)).Count;
        }

        Guid autorizadorResultado;
        await using (var contextoAutorizar = _fixture.CrearContexto())
        {
            var handlerAutorizar = new AutorizarExcepcionEvaluadorUnicoCommandHandler(
                usuarioActual,
                new ExcepcionEvaluadorUnicoRepository(contextoAutorizar),
                new AsignacionEvaluacionRepository(contextoAutorizar),
                Substitute.For<IConsolidadorPostulacionEvaluacion>(),
                new VerificadorConflictoInteresDecisor(contextoAutorizar),
                new ConsultaContextoConflictoInteresRepository(contextoAutorizar),
                contextoAutorizar,
                new AutorizarExcepcionEvaluadorUnicoCommandValidator(),
                reloj);

            var dtoExcepcion = await handlerAutorizar.HandleAsync(
                new AutorizarExcepcionEvaluadorUnicoCommand(
                    postulacionId,
                    "Único evaluador disponible en el comité para esta línea temática."));
            autorizadorResultado = dtoExcepcion.UsuarioAutorizadorId;
        }

        await using (var contextoConExcepcion = _fixture.CrearContexto())
        {
            var handlerAsignar = new AsignarEvaluadoresPostulacionCommandHandler(
                usuarioActual,
                new ComiteEvaluadorRepository(contextoConExcepcion),
                new AsignacionEvaluacionRepository(contextoConExcepcion),
                new ExcepcionEvaluadorUnicoRepository(contextoConExcepcion),
                new ConflictoInteresRepository(contextoConExcepcion),
                new ConsultaCodigoExpedientePostulacionRepository(contextoConExcepcion),
                Substitute.For<IPublicadorEventosComite>(),
                contextoConExcepcion,
                new AsignarEvaluadoresPostulacionCommandValidator(),
                reloj);

            await handlerAsignar.HandleAsync(comandoUnEvaluador);
        }

        // Assert
        excepcionSinAutorizacion.Codigo.Should().Be(EvaluadoresInsuficientesException.CodigoError);
        excepcionSinAutorizacion.EstadoHttp.Should().Be(422);
        asignacionesTrasRechazo.Should().Be(0);
        autorizadorResultado.Should().Be(coordinadorId);

        await using var contextoVerificacionFinal = _fixture.CrearContexto();
        var vigentes = await new AsignacionEvaluacionRepository(contextoVerificacionFinal)
            .ListarVigentesPorPostulacionAsync(postulacionId);
        vigentes.Should().ContainSingle(a => a.UsuarioEvaluadorId == evaluadorUnicoId);
    }

    private async Task<(bool Exito, Exception? Excepcion)> EjecutarAutorizacionConcurrenteAsync(
        Guid postulacionId,
        Guid coordinadorId,
        string justificacion,
        TaskCompletionSource senalPropia,
        Task barrera)
    {
        await using var contexto = _fixture.CrearContexto();
        var repo = new ExcepcionEvaluadorUnicoRepository(contexto);
        var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            justificacion,
            _fechaBaseUtc,
            coordinadorId,
            UuidV7.Nuevo());

        await repo.AgregarAsync(autorizacion);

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

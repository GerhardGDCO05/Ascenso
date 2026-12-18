using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AsignarEvaluadoresPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Comandos.AutorizarExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Consolidacion.Interfaces;
using Ascenso.Postulaciones.Application.IntegracionEventos;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Infrastructure.Adapters;
using Ascenso.Postulaciones.Infrastructure.Persistence;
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
        var fechaLimite = _fechaBaseUtc.AddDays(7);
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        Guid comiteId;
        Guid postulacionId;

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

            var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                comite.ConvocatoriaId,
                comite.ProgramaBecaId,
                EstadoPostulacion.EnEvaluacion,
                _fechaBaseUtc.AddMinutes(-10));
            postulacionId = postulacion.Id;
        }

        var usuarioActual = CrearUsuarioAutenticado(coordinadorId);

        var comandoUnEvaluador = new AsignarEvaluadoresPostulacionCommand(
            comiteId,
            postulacionId,
            fechaLimite,
            UsuariosEvaluadoresIds: [evaluadorUnicoId]);

        // Act
        EvaluadoresInsuficientesException excepcionSinAutorizacion;
        await using (var contextoSinExcepcion = _fixture.CrearContexto())
        {
            var handlerAsignar = CrearAsignarEvaluadoresHandler(contextoSinExcepcion, usuarioActual, reloj);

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
            var handlerAutorizar = CrearAutorizarExcepcionHandler(contextoAutorizar, usuarioActual, reloj);

            var dtoExcepcion = await handlerAutorizar.HandleAsync(
                new AutorizarExcepcionEvaluadorUnicoCommand(
                    postulacionId,
                    "Único evaluador disponible en el comité para esta línea temática."));
            autorizadorResultado = dtoExcepcion.UsuarioAutorizadorId;
        }

        await using (var contextoConExcepcion = _fixture.CrearContexto())
        {
            var handlerAsignar = CrearAsignarEvaluadoresHandler(contextoConExcepcion, usuarioActual, reloj);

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

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Contra PostgreSQL real, asignar evaluadores a una postulación inexistente responde 404 POSTULACION_NO_ENCONTRADA sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_ConPostulacionInexistenteEnPostgreSql_Lanza404YNoPersiste()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionInexistenteId = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité INT-12 Inexistente",
            eval1,
            _fechaBaseUtc,
            coordinadorId);
        comite.AgregarMiembro(eval2, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);

        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();
        }

        var publicador = Substitute.For<IPublicadorEventosComite>();

        // Act
        PostulacionNoEncontradaException excepcion;
        await using (var contexto = _fixture.CrearContexto())
        {
            var handler = CrearAsignarEvaluadoresHandler(contexto, CrearUsuarioAutenticado(coordinadorId), reloj, publicador);
            var accion = () => handler.HandleAsync(new AsignarEvaluadoresPostulacionCommand(
                comite.Id,
                postulacionInexistenteId,
                _fechaBaseUtc.AddDays(7),
                [eval1, eval2]));
            excepcion = (await accion.Should().ThrowAsync<PostulacionNoEncontradaException>()).Which;
        }

        // Assert
        excepcion.Codigo.Should().Be(PostulacionNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
        await publicador.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionInexistenteId))
            .Should().Be(0);
    }

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Contra PostgreSQL real, asignar evaluadores cuando la postulación pertenece a otra convocatoria responde 422 ASIGNACION_INVALIDA sin persistir.
    [Fact]
    public async Task AsignarEvaluadores_ConPostulacionEnOtraConvocatoriaEnPostgreSql_Lanza422YNoPersiste()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            "Comité INT-12 Otra Convocatoria",
            eval1,
            _fechaBaseUtc,
            coordinadorId);
        comite.AgregarMiembro(eval2, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);

        Guid postulacionOtraConvocatoriaId;
        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();

            var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                UuidV7.Nuevo(),
                comite.ProgramaBecaId,
                EstadoPostulacion.EnEvaluacion,
                _fechaBaseUtc.AddMinutes(-10));
            postulacionOtraConvocatoriaId = postulacion.Id;
        }

        var publicador = Substitute.For<IPublicadorEventosComite>();

        // Act
        AsignacionEvaluacionInvalidaException excepcion;
        await using (var contexto = _fixture.CrearContexto())
        {
            var handler = CrearAsignarEvaluadoresHandler(contexto, CrearUsuarioAutenticado(coordinadorId), reloj, publicador);
            var accion = () => handler.HandleAsync(new AsignarEvaluadoresPostulacionCommand(
                comite.Id,
                postulacionOtraConvocatoriaId,
                _fechaBaseUtc.AddDays(7),
                [eval1, eval2]));
            excepcion = (await accion.Should().ThrowAsync<AsignacionEvaluacionInvalidaException>()).Which;
        }

        // Assert
        excepcion.Codigo.Should().Be(AsignacionEvaluacionInvalidaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(422);
        await publicador.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionOtraConvocatoriaId))
            .Should().Be(0);
    }

    // HU 6.2 (RF-06 / INT-12 / RN-POS-04): Contra PostgreSQL real, asignar evaluadores sobre una postulación fuera de EN_EVALUACION responde 409 POSTULACION_NO_EN_EVALUACION sin persistir.
    [Theory]
    [InlineData(EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.NoElegible)]
    public async Task AsignarEvaluadores_ConPostulacionNoEnEvaluacionEnPostgreSql_Lanza409YNoPersiste(
        EstadoPostulacion estadoInvalido)
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        var comite = ComiteEvaluador.Crear(
            UuidV7.Nuevo(),
            UuidV7.Nuevo(),
            $"Comité INT-12 {estadoInvalido}",
            eval1,
            _fechaBaseUtc,
            coordinadorId);
        comite.AgregarMiembro(eval2, TipoEvaluador.Externo, _fechaBaseUtc.AddMinutes(1), coordinadorId);

        Guid postulacionId;
        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            contextoSemilla.ComitesEvaluadores.Add(comite);
            await contextoSemilla.GuardarCambiosAsync();

            var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                comite.ConvocatoriaId,
                comite.ProgramaBecaId,
                estadoInvalido,
                _fechaBaseUtc.AddMinutes(-10));
            postulacionId = postulacion.Id;
        }

        var publicador = Substitute.For<IPublicadorEventosComite>();

        // Act
        PostulacionNoEnEvaluacionException excepcion;
        await using (var contexto = _fixture.CrearContexto())
        {
            var handler = CrearAsignarEvaluadoresHandler(contexto, CrearUsuarioAutenticado(coordinadorId), reloj, publicador);
            var accion = () => handler.HandleAsync(new AsignarEvaluadoresPostulacionCommand(
                comite.Id,
                postulacionId,
                _fechaBaseUtc.AddDays(7),
                [eval1, eval2]));
            excepcion = (await accion.Should().ThrowAsync<PostulacionNoEnEvaluacionException>()).Which;
        }

        // Assert
        excepcion.Codigo.Should().Be(PostulacionNoEnEvaluacionException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);
        await publicador.DidNotReceiveWithAnyArgs().PublicarEvaluadoresAsignadosAsync(default!, default);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.AsignacionesEvaluacion.CountAsync(a => a.PostulacionId == postulacionId))
            .Should().Be(0);
    }

    // HU 6.3 (RF-06 / INT-12 / RN-POS-04): Contra PostgreSQL real, autorizar excepción sobre una postulación inexistente responde 404 POSTULACION_NO_ENCONTRADA sin persistir.
    [Fact]
    public async Task AutorizarExcepcion_ConPostulacionInexistenteEnPostgreSql_Lanza404YNoPersiste()
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var postulacionInexistenteId = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        // Act
        PostulacionNoEncontradaException excepcion;
        await using (var contexto = _fixture.CrearContexto())
        {
            var handler = CrearAutorizarExcepcionHandler(contexto, CrearUsuarioAutenticado(coordinadorId), reloj);
            var accion = () => handler.HandleAsync(new AutorizarExcepcionEvaluadorUnicoCommand(
                postulacionInexistenteId,
                "Justificación válida para intentar excepción sobre postulación inexistente."));
            excepcion = (await accion.Should().ThrowAsync<PostulacionNoEncontradaException>()).Which;
        }

        // Assert
        excepcion.Codigo.Should().Be(PostulacionNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.CountAsync(e => e.PostulacionId == postulacionInexistenteId))
            .Should().Be(0);
    }

    // HU 6.3 (RF-06 / INT-12 / RN-POS-04): Contra PostgreSQL real, autorizar excepción sobre una postulación fuera de EN_EVALUACION responde 409 POSTULACION_NO_EN_EVALUACION sin persistir.
    [Theory]
    [InlineData(EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.NoElegible)]
    public async Task AutorizarExcepcion_ConPostulacionNoEnEvaluacionEnPostgreSql_Lanza409YNoPersiste(
        EstadoPostulacion estadoInvalido)
    {
        // Arrange
        var coordinadorId = UuidV7.Nuevo();
        var reloj = new FakeTimeProvider(_fechaBaseUtc.AddMinutes(5));

        Guid postulacionId;
        await using (var contextoSemilla = _fixture.CrearContexto())
        {
            var postulacion = await SemillaPostulacionEvaluacionHelper.SembrarAsync(
                contextoSemilla,
                UuidV7.Nuevo(),
                UuidV7.Nuevo(),
                estadoInvalido,
                _fechaBaseUtc.AddMinutes(-10));
            postulacionId = postulacion.Id;
        }

        // Act
        PostulacionNoEnEvaluacionException excepcion;
        await using (var contexto = _fixture.CrearContexto())
        {
            var handler = CrearAutorizarExcepcionHandler(contexto, CrearUsuarioAutenticado(coordinadorId), reloj);
            var accion = () => handler.HandleAsync(new AutorizarExcepcionEvaluadorUnicoCommand(
                postulacionId,
                "Justificación válida para intentar excepción fuera de evaluación."));
            excepcion = (await accion.Should().ThrowAsync<PostulacionNoEnEvaluacionException>()).Which;
        }

        // Assert
        excepcion.Codigo.Should().Be(PostulacionNoEnEvaluacionException.CodigoError);
        excepcion.EstadoHttp.Should().Be(409);

        await using var contextoVerificar = _fixture.CrearContexto();
        (await contextoVerificar.ExcepcionesEvaluadorUnico.CountAsync(e => e.PostulacionId == postulacionId))
            .Should().Be(0);
    }

    private static IUsuarioActual CrearUsuarioAutenticado(Guid usuarioId)
    {
        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioId);
        return usuarioActual;
    }

    private static AsignarEvaluadoresPostulacionCommandHandler CrearAsignarEvaluadoresHandler(
        PostulacionesDbContext contexto,
        IUsuarioActual usuarioActual,
        TimeProvider reloj,
        IPublicadorEventosComite? publicadorEventosComite = null)
        => new(
            usuarioActual,
            new ComiteEvaluadorRepository(contexto),
            new PostulacionRepository(contexto),
            new AsignacionEvaluacionRepository(contexto),
            new ExcepcionEvaluadorUnicoRepository(contexto),
            new ConflictoInteresRepository(contexto),
            publicadorEventosComite ?? Substitute.For<IPublicadorEventosComite>(),
            contexto,
            new AsignarEvaluadoresPostulacionCommandValidator(),
            reloj);

    private static AutorizarExcepcionEvaluadorUnicoCommandHandler CrearAutorizarExcepcionHandler(
        PostulacionesDbContext contexto,
        IUsuarioActual usuarioActual,
        TimeProvider reloj)
        => new(
            usuarioActual,
            new PostulacionRepository(contexto),
            new ExcepcionEvaluadorUnicoRepository(contexto),
            new AsignacionEvaluacionRepository(contexto),
            Substitute.For<IConsolidadorPostulacionEvaluacion>(),
            new VerificadorConflictoInteresDecisor(contexto),
            contexto,
            new AutorizarExcepcionEvaluadorUnicoCommandValidator(),
            reloj);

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

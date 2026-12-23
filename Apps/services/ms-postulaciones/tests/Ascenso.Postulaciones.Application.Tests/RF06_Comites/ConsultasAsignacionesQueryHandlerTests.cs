using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerAsignacionesPostulacion;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerCargaEvaluadoresComite;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerExcepcionEvaluadorUnico;
using Ascenso.Postulaciones.Application.Asignaciones.Consultas.ObtenerMisAsignaciones;
using Ascenso.Postulaciones.Application.Asignaciones.DTOs;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Asignaciones.Agregados;
using Ascenso.Postulaciones.Domain.Asignaciones.Entidades;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.2 y HU 6.3): Handlers de consultas de asignaciones por postulación, carga del comité, mis asignaciones (evaluación ciega) y excepción de evaluador único.
public sealed class ConsultasAsignacionesQueryHandlerTests
{
    private static readonly DateTimeOffset _fechaBase = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static ObtenerAsignacionesPostulacionQueryHandler CrearSutPorPostulacion(
        IUsuarioActual? usuario = null,
        IAsignacionEvaluacionRepository? repo = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            new ObtenerAsignacionesPostulacionQueryValidator());

    private static ObtenerCargaEvaluadoresComiteQueryHandler CrearSutCarga(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repoComites = null,
        IAsignacionEvaluacionRepository? repoAsignaciones = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repoComites ?? Substitute.For<IComiteEvaluadorRepository>(),
            repoAsignaciones ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            new ObtenerCargaEvaluadoresComiteQueryValidator());

    private static ObtenerMisAsignacionesQueryHandler CrearSutMisAsignaciones(
        IUsuarioActual? usuario = null,
        IAsignacionEvaluacionRepository? repo = null,
        IComiteEvaluadorRepository? repoComites = null,
        IConsultaRubricaParaEvaluacionRepository? repoRubricas = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IAsignacionEvaluacionRepository>(),
            repoComites ?? Substitute.For<IComiteEvaluadorRepository>(),
            repoRubricas ?? Substitute.For<IConsultaRubricaParaEvaluacionRepository>(),
            new ObtenerMisAsignacionesQueryValidator());

    private static ObtenerExcepcionEvaluadorUnicoQueryHandler CrearSutExcepcion(
        IUsuarioActual? usuario = null,
        IExcepcionEvaluadorUnicoRepository? repo = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IExcepcionEvaluadorUnicoRepository>(),
            new ObtenerExcepcionEvaluadorUnicoQueryValidator());

    // HU 6.2 (RF-06): Consultar asignaciones por postulación las devuelve ordenadas cronológicamente con estados en mayúsculas.
    [Fact]
    public async Task ObtenerAsignacionesPostulacion_ConAsignaciones_RetornaOrdenadasPorFechaAsignacion()
    {
        // Arrange (Stub de repositorio con asignaciones desordenadas)
        var eval1 = UuidV7.Nuevo();
        var eval2 = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: eval1,
            evaluadoresAdicionalesIds: [eval2]);
        var primera = AsignacionEvaluacionMother.Pendiente(
            comite, eval1, postulacionId, fechaAsignacion: _fechaBase);
        var segunda = AsignacionEvaluacionMother.EnProgreso(
            comite, eval2, postulacionId, fechaAsignacion: _fechaBase.AddMinutes(30));
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ListarPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns([segunda, primera]);
        var sut = CrearSutPorPostulacion(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerAsignacionesPostulacionQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.Asignaciones.Select(a => a.Id).Should().Equal(primera.Id, segunda.Id);
        resultado.Asignaciones.Select(a => a.Estado).Should().Equal("PENDIENTE", "EN_PROGRESO");
    }

    // HU 6.2 (RF-06): Consultar asignaciones con PostulacionId vacío falla con VALIDACION_FALLIDA sin invocar puertos.
    [Fact]
    public async Task ObtenerAsignacionesPostulacion_ConPostulacionVacia_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var sut = CrearSutPorPostulacion(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerAsignacionesPostulacionQuery(Guid.Empty), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.2 (RF-06): Consultar carga del comité devuelve solo miembros activos ordenados por menor carga (incluidos carga 0).
    [Fact]
    public async Task ObtenerCargaComite_ConMiembrosActivosYDesvinculado_ExcluyeDesvinculadoYOrdenaPorCarga()
    {
        // Arrange (Stubs de comité con 3 miembros donde 1 está desvinculado + cargas)
        var evalJefatura = UuidV7.Nuevo();
        var evalLibre = UuidV7.Nuevo();
        var evalDesvinculado = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            jefaturaUsuarioId: evalJefatura,
            evaluadoresAdicionalesIds: [evalLibre, evalDesvinculado]);
        var miembroJefatura = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalJefatura);
        var miembroLibre = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalLibre);
        var miembroDesvinculado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evalDesvinculado);
        comite.DesvincularMiembro(miembroDesvinculado.Id, _fechaBase, UuidV7.Nuevo());
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoAsignaciones = Substitute.For<IAsignacionEvaluacionRepository>();
        repoAsignaciones.ObtenerCargaPorMiembroAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, int> { [miembroJefatura.Id] = 3 });
        var sut = CrearSutCarga(repoComites: repoComites, repoAsignaciones: repoAsignaciones);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerCargaEvaluadoresComiteQuery(comite.Id),
            CancellationToken.None);

        // Assert
        resultado.Should().HaveCount(2);
        resultado[0].MiembroComiteId.Should().Be(miembroLibre.Id);
        resultado[0].AsignacionesAbiertas.Should().Be(0);
        resultado[0].Tipo.Should().Be("EXTERNO");
        resultado[0].Rol.Should().Be("EVALUADOR");
        resultado[1].MiembroComiteId.Should().Be(miembroJefatura.Id);
        resultado[1].AsignacionesAbiertas.Should().Be(3);
        resultado[1].Tipo.Should().Be("INTERNO");
        resultado[1].Rol.Should().Be("JEFATURA");
    }

    // HU 6.2 (RF-06): Consultar carga de comité inexistente lanza 404 COMITE_NO_ENCONTRADO.
    [Fact]
    public async Task ObtenerCargaComite_CuandoComiteNoExiste_LanzaComiteNoEncontrado()
    {
        // Arrange (Stub nulo de comité + Dummy de asignaciones)
        var comiteId = UuidV7.Nuevo();
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteId, Arg.Any<CancellationToken>()).Returns((ComiteEvaluador?)null);
        var asignacionesDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var sut = CrearSutCarga(repoComites: repoComites, repoAsignaciones: asignacionesDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerCargaEvaluadoresComiteQuery(comiteId), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>();
        asignacionesDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.2 (RF-06): Consultar carga con ComiteId vacío falla con VALIDACION_FALLIDA sin invocar puertos.
    [Fact]
    public async Task ObtenerCargaComite_ConComiteIdVacio_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorios)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var comitesDummy = Substitute.For<IComiteEvaluadorRepository>();
        var sut = CrearSutCarga(usuario: usuarioDummy, repoComites: comitesDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerCargaEvaluadoresComiteQuery(Guid.Empty), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        comitesDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.2 (RF-06 / RN-POS-04): Mis asignaciones usa el usuario del token, aplica filtro de estado, resuelve RubricaEvaluacionId y expone únicamente campos de evaluación ciega.
    [Fact]
    public async Task ObtenerMisAsignaciones_ConFiltroEstadoValidoYRubricaAsociada_RetornaPaginaDeEvaluacionCiegaConRubrica()
    {
        // Arrange (Stubs de usuario autenticado, asignaciones, comité y rúbrica asociada)
        var evaluadorId = UuidV7.Nuevo();
        var postulacionId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var rubrica = RubricaEvaluacionMother.Publicada(comite.ProgramaBecaId, comite.ConvocatoriaId);
        var asignacion = AsignacionEvaluacionMother.Pendiente(comite, evaluadorId, postulacionId);
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ListarPorEvaluadorAsync(
                evaluadorId,
                EstadoAsignacionEvaluacion.Pendiente,
                2,
                10,
                Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([asignacion], 15));
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>()).Returns(comite);
        var repoRubricas = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comite.ProgramaBecaId,
                comite.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubrica);
        var sut = CrearSutMisAsignaciones(
            usuario: CrearUsuarioAutenticado(evaluadorId),
            repo: repo,
            repoComites: repoComites,
            repoRubricas: repoRubricas);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerMisAsignacionesQuery("PENDIENTE", Pagina: 2, Tamano: 10),
            CancellationToken.None);

        // Assert
        resultado.Pagina.Should().Be(2);
        resultado.Tamano.Should().Be(10);
        resultado.Total.Should().Be(15);
        resultado.Items.Should().ContainSingle();
        resultado.Items[0].Should().BeEquivalentTo(new MiAsignacionDto(
            asignacion.Id,
            postulacionId,
            comite.ConvocatoriaId,
            "PENDIENTE",
            asignacion.FechaAsignacion,
            asignacion.FechaLimiteEvaluacion,
            rubrica.Id));
    }

    // HU 6.2 (RF-06 / RF-08): Si la convocatoria no tiene comité recuperable o no tiene rúbrica, retorna RubricaEvaluacionId nulo sin fallar.
    [Fact]
    public async Task ObtenerMisAsignaciones_SinComiteOSinRubrica_RetornaRubricaEvaluacionIdNuloSinFallar()
    {
        // Arrange (Stubs con una asignación sin comité y otra con comité pero sin rúbrica)
        var evaluadorId = UuidV7.Nuevo();
        var comiteSinRegistro = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var comiteSinRubrica = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var asignacionSinComite = AsignacionEvaluacionMother.Pendiente(comiteSinRegistro, evaluadorId, UuidV7.Nuevo());
        var asignacionSinRubrica = AsignacionEvaluacionMother.EnProgreso(comiteSinRubrica, evaluadorId, UuidV7.Nuevo());
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ListarPorEvaluadorAsync(evaluadorId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([asignacionSinComite, asignacionSinRubrica], 2));
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteSinRegistro.Id, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        repoComites.ObtenerPorIdAsync(comiteSinRubrica.Id, Arg.Any<CancellationToken>())
            .Returns(comiteSinRubrica);
        var repoRubricas = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comiteSinRubrica.ProgramaBecaId,
                comiteSinRubrica.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var sut = CrearSutMisAsignaciones(
            usuario: CrearUsuarioAutenticado(evaluadorId),
            repo: repo,
            repoComites: repoComites,
            repoRubricas: repoRubricas);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerMisAsignacionesQuery(), CancellationToken.None);

        // Assert
        resultado.Total.Should().Be(2);
        resultado.Items.Should().HaveCount(2);
        resultado.Items[0].AsignacionEvaluacionId.Should().Be(asignacionSinComite.Id);
        resultado.Items[0].RubricaEvaluacionId.Should().BeNull();
        resultado.Items[1].AsignacionEvaluacionId.Should().Be(asignacionSinRubrica.Id);
        resultado.Items[1].RubricaEvaluacionId.Should().BeNull();
    }

    // HU 6.2 (RF-06 / RF-08): Múltiples asignaciones de la misma convocatoria en la página reutilizan la resolución de rúbrica una sola vez por convocatoriaId distinto.
    [Fact]
    public async Task ObtenerMisAsignaciones_ConMultiplesAsignacionesDeMismaConvocatoria_ResuelveRubricaUnaVezPorConvocatoriaDistinta()
    {
        // Arrange (Stubs con respuesta única por convocatoria: una segunda lectura devolvería null y fallaría el assert)
        var evaluadorId = UuidV7.Nuevo();
        var comiteA = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var comiteB = ComiteEvaluadorMother.ActivoConMiembros(jefaturaUsuarioId: evaluadorId);
        var rubricaA = RubricaEvaluacionMother.Publicada(comiteA.ProgramaBecaId, comiteA.ConvocatoriaId);
        var rubricaB = RubricaEvaluacionMother.Publicada(comiteB.ProgramaBecaId, comiteB.ConvocatoriaId);
        var asignacionA1 = AsignacionEvaluacionMother.Pendiente(comiteA, evaluadorId, UuidV7.Nuevo());
        var asignacionA2 = AsignacionEvaluacionMother.EnProgreso(comiteA, evaluadorId, UuidV7.Nuevo());
        var asignacionB1 = AsignacionEvaluacionMother.Pendiente(comiteB, evaluadorId, UuidV7.Nuevo());
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ListarPorEvaluadorAsync(evaluadorId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([asignacionA1, asignacionA2, asignacionB1], 3));
        var repoComites = Substitute.For<IComiteEvaluadorRepository>();
        repoComites.ObtenerPorIdAsync(comiteA.Id, Arg.Any<CancellationToken>())
            .Returns(comiteA, (ComiteEvaluador?)null);
        repoComites.ObtenerPorIdAsync(comiteB.Id, Arg.Any<CancellationToken>())
            .Returns(comiteB, (ComiteEvaluador?)null);
        var repoRubricas = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comiteA.ProgramaBecaId,
                comiteA.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubricaA, (RubricaEvaluacion?)null);
        repoRubricas.ObtenerPorProgramaYConvocatoriaAsync(
                comiteB.ProgramaBecaId,
                comiteB.ConvocatoriaId,
                Arg.Any<CancellationToken>())
            .Returns(rubricaB, (RubricaEvaluacion?)null);
        var sut = CrearSutMisAsignaciones(
            usuario: CrearUsuarioAutenticado(evaluadorId),
            repo: repo,
            repoComites: repoComites,
            repoRubricas: repoRubricas);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerMisAsignacionesQuery(), CancellationToken.None);

        // Assert
        resultado.Items.Should().HaveCount(3);
        resultado.Items[0].AsignacionEvaluacionId.Should().Be(asignacionA1.Id);
        resultado.Items[0].RubricaEvaluacionId.Should().Be(rubricaA.Id);
        resultado.Items[1].AsignacionEvaluacionId.Should().Be(asignacionA2.Id);
        resultado.Items[1].RubricaEvaluacionId.Should().Be(rubricaA.Id);
        resultado.Items[2].AsignacionEvaluacionId.Should().Be(asignacionB1.Id);
        resultado.Items[2].RubricaEvaluacionId.Should().Be(rubricaB.Id);
    }

    // HU 6.2 (RF-06 / RF-08): Página vacía de mis asignaciones retorna lista vacía sin invocar repositorios de comité ni rúbrica.
    [Fact]
    public async Task ObtenerMisAsignaciones_SinFiltroEstadoConPaginaVacia_RetornaVacioYNoInvocaComiteNiRubrica()
    {
        // Arrange (Stub de asignaciones vacío + Dummies de comité y rúbrica)
        var evaluadorId = UuidV7.Nuevo();
        var repo = Substitute.For<IAsignacionEvaluacionRepository>();
        repo.ListarPorEvaluadorAsync(evaluadorId, null, 1, 20, Arg.Any<CancellationToken>())
            .Returns(new PaginaResultado<AsignacionEvaluacion>([], 0));
        var comitesDummy = Substitute.For<IComiteEvaluadorRepository>();
        var rubricasDummy = Substitute.For<IConsultaRubricaParaEvaluacionRepository>();
        var sut = CrearSutMisAsignaciones(
            usuario: CrearUsuarioAutenticado(evaluadorId),
            repo: repo,
            repoComites: comitesDummy,
            repoRubricas: rubricasDummy);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerMisAsignacionesQuery(), CancellationToken.None);

        // Assert
        resultado.Items.Should().BeEmpty();
        resultado.Total.Should().Be(0);
        resultado.Pagina.Should().Be(1);
        resultado.Tamano.Should().Be(20);
        comitesDummy.ReceivedCalls().Should().BeEmpty();
        rubricasDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.2 (RF-06): Mis asignaciones con estado inválido o paginación fuera de rango falla con VALIDACION_FALLIDA sin invocar puertos.
    [Theory]
    [InlineData("INVALIDO", 1, 20)]
    [InlineData(null, 0, 20)]
    [InlineData(null, 1, 101)]
    public async Task ObtenerMisAsignaciones_ConParametrosInvalidos_LanzaValidacionFallidaYNoInvocaPuertos(
        string? estado,
        int pagina,
        int tamano)
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var sut = CrearSutMisAsignaciones(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerMisAsignacionesQuery(estado, pagina, tamano),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.3 (RF-06): Consultar la excepción de evaluador único cuando existe devuelve todos sus datos de trazabilidad.
    [Fact]
    public async Task ObtenerExcepcionEvaluadorUnico_CuandoExiste_RetornaDtoConTrazabilidad()
    {
        // Arrange (Stub de excepción persistida)
        var postulacionId = UuidV7.Nuevo();
        var autorizadorId = UuidV7.Nuevo();
        var autorizacion = AutorizacionExcepcionEvaluadorUnico.Crear(
            postulacionId,
            "Único evaluador disponible para el área solicitada.",
            _fechaBase,
            autorizadorId,
            UuidV7.Nuevo());
        var repo = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns(autorizacion);
        var sut = CrearSutExcepcion(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerExcepcionEvaluadorUnicoQuery(postulacionId),
            CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(autorizacion.Id);
        resultado.PostulacionId.Should().Be(postulacionId);
        resultado.Justificacion.Should().Be("Único evaluador disponible para el área solicitada.");
        resultado.UsuarioAutorizadorId.Should().Be(autorizadorId);
        resultado.FechaAutorizacion.Should().Be(_fechaBase);
    }

    // HU 6.3 (RF-06): Consultar excepción inexistente lanza 404 EXCEPCION_NO_ENCONTRADA; PostulacionId vacío falla con VALIDACION_FALLIDA.
    [Fact]
    public async Task ObtenerExcepcionEvaluadorUnico_CuandoNoExiste_LanzaExcepcionNoEncontrada()
    {
        // Arrange (Stub nulo)
        var postulacionId = UuidV7.Nuevo();
        var repo = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        repo.ObtenerPorPostulacionAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((AutorizacionExcepcionEvaluadorUnico?)null);
        var sut = CrearSutExcepcion(repo: repo);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerExcepcionEvaluadorUnicoQuery(postulacionId),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ExcepcionEvaluadorUnicoNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(ExcepcionEvaluadorUnicoNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
    }

    // HU 6.3 (RF-06): Consultar excepción con PostulacionId vacío falla con VALIDACION_FALLIDA sin invocar puertos.
    [Fact]
    public async Task ObtenerExcepcionEvaluadorUnico_ConPostulacionVacia_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IExcepcionEvaluadorUnicoRepository>();
        var sut = CrearSutExcepcion(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerExcepcionEvaluadorUnicoQuery(Guid.Empty),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.2 y HU 6.3 (RF-06): Sin usuario autenticado, las consultas de asignaciones y excepción rechazan con 401 NO_AUTENTICADO.
    [Fact]
    public async Task ConsultasAsignaciones_SinUsuarioAutenticado_LanzanNoAutenticadoSinInvocarRepositorios()
    {
        // Arrange (Stub no autenticado + Dummies de repositorios)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoAsignacionesDummy = Substitute.For<IAsignacionEvaluacionRepository>();
        var repoComitesDummy = Substitute.For<IComiteEvaluadorRepository>();
        var repoExcepcionesDummy = Substitute.For<IExcepcionEvaluadorUnicoRepository>();

        // Act
        var accionPostulacion = () => CrearSutPorPostulacion(usuario, repoAsignacionesDummy)
            .HandleAsync(new ObtenerAsignacionesPostulacionQuery(UuidV7.Nuevo()), CancellationToken.None);
        var accionCarga = () => CrearSutCarga(usuario, repoComitesDummy, repoAsignacionesDummy)
            .HandleAsync(new ObtenerCargaEvaluadoresComiteQuery(UuidV7.Nuevo()), CancellationToken.None);
        var accionMis = () => CrearSutMisAsignaciones(usuario, repoAsignacionesDummy)
            .HandleAsync(new ObtenerMisAsignacionesQuery(), CancellationToken.None);
        var accionExcepcion = () => CrearSutExcepcion(usuario, repoExcepcionesDummy)
            .HandleAsync(new ObtenerExcepcionEvaluadorUnicoQuery(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        await accionPostulacion.Should().ThrowAsync<NoAutenticadoException>();
        await accionCarga.Should().ThrowAsync<NoAutenticadoException>();
        await accionMis.Should().ThrowAsync<NoAutenticadoException>();
        await accionExcepcion.Should().ThrowAsync<NoAutenticadoException>();
        repoAsignacionesDummy.ReceivedCalls().Should().BeEmpty();
        repoComitesDummy.ReceivedCalls().Should().BeEmpty();
        repoExcepcionesDummy.ReceivedCalls().Should().BeEmpty();
    }
}

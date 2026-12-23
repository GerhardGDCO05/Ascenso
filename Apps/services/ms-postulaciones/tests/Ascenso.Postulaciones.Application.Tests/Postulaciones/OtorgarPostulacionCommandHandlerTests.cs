using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Postulaciones.Comandos.OtorgarPostulacion;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Consolidacion.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.ListaEspera.Agregados;
using Ascenso.Postulaciones.Domain.Postulaciones.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

// RF-15 (Tabla 3.1 / §6.2 B ítem 8): Orquestación del caso de uso interno OtorgarPostulacionCommandHandler.
public sealed class OtorgarPostulacionCommandHandlerTests
{
    private static readonly DateTimeOffset _fechaFija = new(2026, 12, 22, 16, 0, 0, TimeSpan.Zero);

    private static OtorgarPostulacionCommandHandler CrearSut(
        IPostulacionRepository? postulacionRepo = null,
        IResultadoConsolidadoRepository? resultadoRepo = null,
        IEntradaListaEsperaRepository? listaEsperaRepo = null,
        IUnitOfWork? unitOfWork = null,
        IUsuarioActual? usuarioActual = null,
        DateTimeOffset? ahora = null) =>
        new(
            postulacionRepo ?? Substitute.For<IPostulacionRepository>(),
            resultadoRepo ?? Substitute.For<IResultadoConsolidadoRepository>(),
            listaEsperaRepo ?? Substitute.For<IEntradaListaEsperaRepository>(),
            unitOfWork ?? Substitute.For<IUnitOfWork>(),
            usuarioActual ?? ResultadoConsolidadoMother.UsuarioNoAutenticado(),
            new RelojFijo(ahora ?? _fechaFija),
            new OtorgarPostulacionCommandValidator());

    // RF-15: Postulación adjudicable dentro de cupo con actor y correlación explícita transiciona y guarda cambios.
    [Fact]
    public async Task OtorgarPostulacion_ConfirmadaDentroDeCupoConActorYCorrelacion_TransicionaYPersiste()
    {
        // Arrange (Stubs de lectura + Mock de salida IUnitOfWork)
        var actorId = Guid.Parse("01900000-0000-7000-8000-000000004001");
        var correlacionId = Guid.Parse("01900000-0000-7000-8000-000000004002");
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        var resultado = ResultadoConsolidadoMother.Confirmado(postulacion.ConvocatoriaId, postulacion.Id);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var listaEsperaDummy = Substitute.For<IEntradaListaEsperaRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoRepo,
            listaEsperaRepo: listaEsperaDummy,
            unitOfWork: uow,
            usuarioActual: ResultadoConsolidadoMother.UsuarioAutenticado(actorId));

        // Act
        await sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-10", correlacionId));

        // Assert
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.EstadoAnterior == EstadoPostulacion.EnEvaluacion
            && h.EstadoNuevo == EstadoPostulacion.Otorgada
            && h.Motivo == "Otorgamiento confirmado por MS-BEC [Idempotency-Key: otorgar-oferta-10]"
            && h.UsuarioAutorId == actorId
            && h.CorrelacionId == correlacionId
            && h.FechaCambio == _fechaFija);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        listaEsperaDummy.ReceivedCalls().Should().BeEmpty();
    }

    // RF-15 / RF-10: Promovida desde lista de espera sin actor GUID ni correlación usa UsuarioSistema.Id y postulacionId.
    [Fact]
    public async Task OtorgarPostulacion_PromovidaDeListaEsperaSinSubNiCorrelacion_UsaUsuarioSistemaYPostulacionId()
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        var resultado = ResultadoConsolidadoMother.ConfirmadoConDetalle(
            postulacion.ConvocatoriaId,
            postulacion.Id,
            clasificacion: ClasificacionRanking.ListaDeEspera);
        var entradaPromovida = EntradaListaEsperaMother.Promovida(
            postulacion.ConvocatoriaId,
            postulacion.ProgramaBecaId,
            postulacion.Id);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        listaEsperaRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(entradaPromovida);

        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoRepo,
            listaEsperaRepo: listaEsperaRepo,
            unitOfWork: uow,
            usuarioActual: ResultadoConsolidadoMother.UsuarioNoAutenticado());

        // Act
        await sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-20", CorrelacionId: null));

        // Assert
        postulacion.Estado.Should().Be(EstadoPostulacion.Otorgada);
        postulacion.HistorialEstados.Should().ContainSingle(h =>
            h.UsuarioAutorId == UsuarioSistema.Id
            && h.CorrelacionId == postulacion.Id);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // RF-15: Reintento idempotente con la misma Idempotency-Key completa sin consultar ranking ni guardar cambios.
    [Fact]
    public async Task OtorgarPostulacion_ReintentoIdempotenteConMismaClave_NoPersisteNiIncrementaVersion()
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        postulacion.Otorgar(UsuarioSistema.Id, postulacion.Id, "otorgar-oferta-30", _fechaFija.AddMinutes(-5));
        var versionOriginal = postulacion.Version;

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoDummy = Substitute.For<IResultadoConsolidadoRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoDummy,
            unitOfWork: uow);

        // Act
        await sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-30"));

        // Assert
        postulacion.Version.Should().Be(versionOriginal);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        resultadoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // RF-15: Postulación ya otorgada con otra clave lanza 409 POSTULACION_YA_OTORGADA sin guardar cambios.
    [Fact]
    public async Task OtorgarPostulacion_YaOtorgadaConClaveDistinta_LanzaPostulacionYaOtorgadaYNoPersiste()
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        postulacion.Otorgar(UsuarioSistema.Id, postulacion.Id, "otorgar-oferta-30", _fechaFija.AddMinutes(-5));

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(postulacionRepo: postulacionRepo, unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-99"));

        // Assert
        await accion.Should().ThrowAsync<PostulacionYaOtorgadaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RF-15: Si la postulación no existe lanza 404 POSTULACION_NO_ENCONTRADA sin persistir.
    [Fact]
    public async Task OtorgarPostulacion_CuandoPostulacionNoExiste_LanzaNoEncontradaYNoPersiste()
    {
        // Arrange
        var postulacionId = Guid.Parse("01900000-0000-7000-8000-000000004099");
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacionId, Arg.Any<CancellationToken>())
            .Returns((Postulacion?)null);

        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(postulacionRepo: postulacionRepo, unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(postulacionId, "otorgar-oferta-404"));

        // Assert
        await accion.Should().ThrowAsync<PostulacionNoEncontradaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RF-15: Estado distinto de EN_EVALUACION y OTORGADA lanza 409 TRANSICION_INVALIDA sin consultar ranking ni persistir.
    [Fact]
    public async Task OtorgarPostulacion_DesdeEnVerificacion_LanzaTransicionInvalidaYNoPersiste()
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEstado(EstadoPostulacion.EnVerificacion);
        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoDummy = Substitute.For<IResultadoConsolidadoRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoDummy,
            unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-409"));

        // Assert
        await accion.Should().ThrowAsync<TransicionPostulacionInvalidaException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        resultadoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // RF-15: En evaluación sin resultado, con ranking provisional o en lista de espera sin promover lanza 422 POSTULACION_NO_OTORGABLE.
    [Theory]
    [InlineData("sin_resultado")]
    [InlineData("provisional")]
    [InlineData("lista_espera_no_promovida")]
    public async Task OtorgarPostulacion_EnEvaluacionNoAdjudicable_LanzaNoOtorgable422YNoPersiste(string escenario)
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        ResultadoConsolidadoRanking? resultado = escenario switch
        {
            "sin_resultado" => null,
            "provisional" => ResultadoConsolidadoMother.Provisional(postulacion.ConvocatoriaId, postulacion.Id),
            "lista_espera_no_promovida" => ResultadoConsolidadoMother.ConfirmadoConDetalle(
                postulacion.ConvocatoriaId,
                postulacion.Id,
                clasificacion: ClasificacionRanking.ListaDeEspera),
            _ => throw new ArgumentOutOfRangeException(nameof(escenario))
        };
        EntradaListaEspera? entrada = escenario == "lista_espera_no_promovida"
            ? EntradaListaEsperaMother.EnEspera(postulacion.ConvocatoriaId, postulacion.ProgramaBecaId, postulacion.Id)
            : null;

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var listaEsperaRepo = Substitute.For<IEntradaListaEsperaRepository>();
        listaEsperaRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(entrada);

        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoRepo,
            listaEsperaRepo: listaEsperaRepo,
            unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-422"));

        // Assert
        await accion.Should()
            .ThrowAsync<PostulacionNoOtorgableException>()
            .Where(ex => ex.EstadoHttp == 422 && ex.Codigo == PostulacionNoOtorgableException.CodigoError);
        postulacion.Estado.Should().Be(EstadoPostulacion.EnEvaluacion);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RF-15: Clave de idempotencia ausente rechaza en validación antes de consultar repositorios.
    [Fact]
    public async Task OtorgarPostulacion_SinClaveIdempotencia_LanzaValidationExceptionYNoConsultaRepositorios()
    {
        // Arrange
        var postulacionDummy = Substitute.For<IPostulacionRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(postulacionRepo: postulacionDummy, unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(Guid.CreateVersion7(), "   "));

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        postulacionDummy.ReceivedCalls().Should().BeEmpty();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
    }

    // RF-15: Colisión optimista en GuardarCambiosAsync propaga ExcepcionConflictoConcurrencia (409 CONFLICTO_CONCURRENCIA).
    [Fact]
    public async Task OtorgarPostulacion_CuandoOcurreColisionDeVersion_PropagaConflictoConcurrencia()
    {
        // Arrange
        var postulacion = PostulacionEvaluacionMother.EnEvaluacion();
        var resultado = ResultadoConsolidadoMother.Confirmado(postulacion.ConvocatoriaId, postulacion.Id);

        var postulacionRepo = Substitute.For<IPostulacionRepository>();
        postulacionRepo.ObtenerParaActualizarPorIdAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(postulacion);

        var resultadoRepo = Substitute.For<IResultadoConsolidadoRepository>();
        resultadoRepo.ObtenerPorPostulacionAsync(postulacion.Id, Arg.Any<CancellationToken>())
            .Returns(resultado);

        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ExcepcionConflictoConcurrencia());

        var sut = CrearSut(
            postulacionRepo: postulacionRepo,
            resultadoRepo: resultadoRepo,
            unitOfWork: uow);

        // Act
        var accion = () => sut.HandleAsync(new OtorgarPostulacionCommand(postulacion.Id, "otorgar-oferta-concurrencia"));

        // Assert
        await accion.Should()
            .ThrowAsync<ExcepcionConflictoConcurrencia>()
            .Where(ex => ex.EstadoHttp == 409 && ex.Codigo == ExcepcionConflictoConcurrencia.CodigoError);
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahoraUtc;
    }
}

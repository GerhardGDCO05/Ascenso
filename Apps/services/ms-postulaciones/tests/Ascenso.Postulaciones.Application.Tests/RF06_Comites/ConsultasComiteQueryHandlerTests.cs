using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComiteEvaluador;
using Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComitePorPrograma;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comites.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF06_Comites;

// RF-06 (HU 6.1): Consultas ObtenerComiteEvaluadorQueryHandler y ObtenerComitePorProgramaQueryHandler.
public sealed class ConsultasComiteQueryHandlerTests
{
    private static IUsuarioActual CrearUsuarioAutenticado()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(UuidV7.Nuevo());
        return usuario;
    }

    private static ObtenerComiteEvaluadorQueryHandler CrearSutPorId(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repo = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IComiteEvaluadorRepository>(),
            new ObtenerComiteEvaluadorQueryValidator());

    private static ObtenerComitePorProgramaQueryHandler CrearSutPorPrograma(
        IUsuarioActual? usuario = null,
        IComiteEvaluadorRepository? repo = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IComiteEvaluadorRepository>(),
            new ObtenerComitePorProgramaQueryValidator());

    // HU 6.1 (RF-06): Consultar un comité por ID devuelve todos sus miembros (activos y desvinculados) con códigos en mayúsculas.
    [Fact]
    public async Task ObtenerComitePorId_CuandoExiste_RetornaDtoConMiembrosActivosYDesvinculados()
    {
        // Arrange (Stub de lectura de comité)
        var evaluadorDesvinculadoId = UuidV7.Nuevo();
        var evaluadorActivoId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            evaluadoresAdicionalesIds: [evaluadorDesvinculadoId, evaluadorActivoId]);
        var miembroDesvinculado = comite.Miembros.Single(m => m.UsuarioEvaluadorId == evaluadorDesvinculadoId);
        comite.DesvincularMiembro(
            miembroDesvinculado.Id,
            new DateTimeOffset(2026, 11, 21, 10, 0, 0, TimeSpan.Zero),
            UuidV7.Nuevo());
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerPorIdAsync(comite.Id, Arg.Any<CancellationToken>())
            .Returns(comite);
        var sut = CrearSutPorId(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerComiteEvaluadorQuery(comite.Id), CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(comite.Id);
        resultado.ProgramaBecaId.Should().Be(comite.ProgramaBecaId);
        resultado.ConvocatoriaId.Should().Be(comite.ConvocatoriaId);
        resultado.Miembros.Should().HaveCount(3);
        resultado.Miembros.Should().Contain(m => m.Rol == "JEFATURA" && m.Tipo == "INTERNO" && m.Activo);
        resultado.Miembros.Should().Contain(m =>
            m.Id == miembroDesvinculado.Id
            && m.Rol == "EVALUADOR"
            && m.Tipo == "EXTERNO"
            && !m.Activo
            && m.FechaDesvinculacion == new DateOnly(2026, 11, 21));
        resultado.Miembros.Should().Contain(m =>
            m.UsuarioEvaluadorId == evaluadorActivoId && m.Rol == "EVALUADOR" && m.Activo);
    }

    // HU 6.1 (RF-06): Consultar un comité inexistente por ID lanza 404 COMITE_NO_ENCONTRADO.
    [Fact]
    public async Task ObtenerComitePorId_CuandoNoExiste_LanzaComiteNoEncontrado()
    {
        // Arrange (Stub nulo)
        var comiteId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerPorIdAsync(comiteId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var sut = CrearSutPorId(repo: repo);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerComiteEvaluadorQuery(comiteId), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ComiteNoEncontradoException>()).Which;
        excepcion.Codigo.Should().Be(ComiteNoEncontradoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
    }

    // HU 6.1 (RF-06): Consultar comité con ComiteId vacío falla con VALIDACION_FALLIDA sin tocar identidad ni repositorio.
    [Fact]
    public async Task ObtenerComitePorId_ConComiteIdVacio_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var sut = CrearSutPorId(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerComiteEvaluadorQuery(Guid.Empty), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.1 (RF-06): Consultar comité por ID sin usuario autenticado lanza 401 NO_AUTENTICADO.
    [Fact]
    public async Task ObtenerComitePorId_SinUsuarioAutenticado_LanzaNoAutenticadoYNoConsultaRepositorio()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var sut = CrearSutPorId(usuario: usuario, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerComiteEvaluadorQuery(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.1 (RF-06): Consultar comité por programa y convocatoria devuelve el DTO correspondiente cuando existe.
    [Fact]
    public async Task ObtenerComitePorPrograma_CuandoExiste_RetornaDtoDelComite()
    {
        // Arrange (Stub de lectura por programa y convocatoria)
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var comite = ComiteEvaluadorMother.ActivoConMiembros(
            convocatoriaId: convocatoriaId,
            programaBecaId: programaId);
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerPorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns(comite);
        var sut = CrearSutPorPrograma(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(
            new ObtenerComitePorProgramaQuery(programaId, convocatoriaId),
            CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(comite.Id);
        resultado.ProgramaBecaId.Should().Be(programaId);
        resultado.ConvocatoriaId.Should().Be(convocatoriaId);
    }

    // HU 6.1 (RF-06): Consultar por programa y convocatoria inexistente lanza 404 COMITE_NO_ENCONTRADO.
    [Fact]
    public async Task ObtenerComitePorPrograma_CuandoNoExiste_LanzaComiteNoEncontrado()
    {
        // Arrange (Stub nulo)
        var programaId = UuidV7.Nuevo();
        var convocatoriaId = UuidV7.Nuevo();
        var repo = Substitute.For<IComiteEvaluadorRepository>();
        repo.ObtenerPorProgramaYConvocatoriaAsync(programaId, convocatoriaId, Arg.Any<CancellationToken>())
            .Returns((ComiteEvaluador?)null);
        var sut = CrearSutPorPrograma(repo: repo);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerComitePorProgramaQuery(programaId, convocatoriaId),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ComiteNoEncontradoException>();
    }

    // HU 6.1 (RF-06): Consultar por programa con algún identificador vacío falla con VALIDACION_FALLIDA sin tocar puertos.
    [Fact]
    public async Task ObtenerComitePorPrograma_ConIdentificadorVacio_LanzaValidacionFallidaYNoInvocaPuertos()
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var sut = CrearSutPorPrograma(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerComitePorProgramaQuery(Guid.Empty, Guid.Empty),
            CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().HaveCount(2);
        excepcion.Errors.Should().OnlyContain(error => error.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 6.1 (RF-06): Consultar comité por programa sin usuario autenticado lanza 401 NO_AUTENTICADO.
    [Fact]
    public async Task ObtenerComitePorPrograma_SinUsuarioAutenticado_LanzaNoAutenticadoYNoConsultaRepositorio()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IComiteEvaluadorRepository>();
        var sut = CrearSutPorPrograma(usuario: usuario, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(
            new ObtenerComitePorProgramaQuery(UuidV7.Nuevo(), UuidV7.Nuevo()),
            CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<NoAutenticadoException>();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }
}

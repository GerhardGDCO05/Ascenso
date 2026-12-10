using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Rubricas.Consultas.ObtenerRubrica;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Rubricas.Agregados;
using FluentAssertions;
using FluentValidation;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.RF07_Rubricas;

// RF-07 (HU 7.1, HU 7.2 y HU 7.3): Consulta ObtenerRubricaQueryHandler — mapeo de DTO, orden de criterios, trazabilidad y cálculo de soloLectura.
public sealed class ObtenerRubricaQueryHandlerTests
{
    private static IUsuarioActual CrearUsuarioAutenticado(Guid? usuarioId = null)
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(true);
        usuario.UsuarioId.Returns(usuarioId ?? UuidV7.Nuevo());
        return usuario;
    }

    private static ObtenerRubricaQueryHandler CrearSut(
        IUsuarioActual? usuario = null,
        IRubricaRepository? repo = null) =>
        new(
            usuario ?? CrearUsuarioAutenticado(),
            repo ?? Substitute.For<IRubricaRepository>());

    // HU 7.1 y HU 7.2 (RF-07): Consultar una rúbrica en BORRADOR devuelve soloLectura = false y criterios ordenados.
    [Fact]
    public async Task ObtenerRubrica_EnBorrador_RetornaDtoConSoloLecturaFalseYCriteriosOrdenados()
    {
        // Arrange (Stub de lectura)
        var rubrica = RubricaEvaluacionMother.EnBorrador();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>()).Returns(rubrica);
        var sut = CrearSut(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerRubricaQuery(rubrica.Id), CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(rubrica.Id);
        resultado.Estado.Should().Be("BORRADOR");
        resultado.SoloLectura.Should().BeFalse();
        resultado.FechaPublicacion.Should().BeNull();
        resultado.MotivoBloqueo.Should().BeNull();
        resultado.FechaBloqueo.Should().BeNull();
        resultado.RubricaOrigenClonadaId.Should().BeNull();
        resultado.SumaPesos.Should().Be(100.00m);
        resultado.DiferenciaPara100.Should().Be(0.00m);
        resultado.Criterios.Select(c => c.Orden).Should().Equal(1, 2);
    }

    // HU 7.1 y HU 7.2 (RF-07): Consultar una rúbrica PUBLICADA devuelve soloLectura = true y metadatos de bloqueo nulos.
    [Fact]
    public async Task ObtenerRubrica_Publicada_RetornaDtoConSoloLecturaTrueSinDatosDeBloqueo()
    {
        // Arrange (Stub de lectura)
        var rubrica = RubricaEvaluacionMother.Publicada();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>()).Returns(rubrica);
        var sut = CrearSut(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerRubricaQuery(rubrica.Id), CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(rubrica.Id);
        resultado.Estado.Should().Be("PUBLICADA");
        resultado.SoloLectura.Should().BeTrue();
        resultado.FechaPublicacion.Should().Be(rubrica.FechaPublicacion);
        resultado.MotivoBloqueo.Should().BeNull();
        resultado.FechaBloqueo.Should().BeNull();
        resultado.Criterios.Select(c => c.Orden).Should().Equal(1, 2);
    }

    // HU 7.2 (RF-07): Consultar una rúbrica BLOQUEADA expone soloLectura = true junto con motivoBloqueo y fechaBloqueo.
    [Fact]
    public async Task ObtenerRubrica_Bloqueada_RetornaDtoConSoloLecturaTrueYMetadatosDeBloqueo()
    {
        // Arrange (Stub de lectura)
        var fechaBloqueo = new DateTimeOffset(2026, 11, 22, 18, 0, 0, TimeSpan.Zero);
        var rubrica = RubricaEvaluacionMother.Bloqueada(
            motivo: MotivoBloqueoRubrica.PrimeraCalificacion,
            fechaBloqueo: fechaBloqueo);
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubrica.Id, Arg.Any<CancellationToken>()).Returns(rubrica);
        var sut = CrearSut(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerRubricaQuery(rubrica.Id), CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(rubrica.Id);
        resultado.Estado.Should().Be("BLOQUEADA");
        resultado.SoloLectura.Should().BeTrue();
        resultado.MotivoBloqueo.Should().Be("PRIMERA_CALIFICACION");
        resultado.FechaBloqueo.Should().Be(fechaBloqueo);
    }

    // HU 7.3 (RF-07): Consultar una rúbrica clonada expone RubricaOrigenClonadaId y soloLectura = false.
    [Fact]
    public async Task ObtenerRubrica_ClonadaEnBorrador_RetornaDtoConRubricaOrigenClonadaId()
    {
        // Arrange (Stub de lectura)
        var clon = RubricaEvaluacionMother.ClonadaDesdePublicada();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(clon.Id, Arg.Any<CancellationToken>()).Returns(clon);
        var sut = CrearSut(repo: repo);

        // Act
        var resultado = await sut.HandleAsync(new ObtenerRubricaQuery(clon.Id), CancellationToken.None);

        // Assert
        resultado.Id.Should().Be(clon.Id);
        resultado.Estado.Should().Be("BORRADOR");
        resultado.SoloLectura.Should().BeFalse();
        resultado.RubricaOrigenClonadaId.Should().Be(clon.RubricaOrigenClonadaId);
        resultado.RubricaOrigenClonadaId.Should().NotBeNull();
    }

    // HU 7.1 (RF-07): Consultar con RubricaId vacío falla con VALIDACION_FALLIDA sin tocar usuario ni repositorio.
    [Fact]
    public async Task ObtenerRubrica_ConRubricaIdVacio_LanzaValidacionFallidaSinConsultarRepositorio()
    {
        // Arrange (Dummies de usuario y repositorio)
        var usuarioDummy = Substitute.For<IUsuarioActual>();
        var repoDummy = Substitute.For<IRubricaRepository>();
        var sut = CrearSut(usuario: usuarioDummy, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRubricaQuery(Guid.Empty), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<ValidationException>()).Which;
        excepcion.Errors.Should().ContainSingle(e =>
            e.PropertyName == nameof(ObtenerRubricaQuery.RubricaId)
            && e.ErrorCode == "VALIDACION_FALLIDA");
        usuarioDummy.ReceivedCalls().Should().BeEmpty();
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 7.1 (RF-07): Consultar sin usuario autenticado rechaza con 401 sin invocar repositorio.
    [Fact]
    public async Task ObtenerRubrica_SinUsuarioAutenticado_LanzaNoAutenticadoSinConsultarRepositorio()
    {
        // Arrange (Stub no autenticado + Dummy de repositorio)
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.EstaAutenticado.Returns(false);
        var repoDummy = Substitute.For<IRubricaRepository>();
        var sut = CrearSut(usuario: usuario, repo: repoDummy);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRubricaQuery(UuidV7.Nuevo()), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<NoAutenticadoException>()).Which;
        excepcion.Codigo.Should().Be(NoAutenticadoException.CodigoError);
        excepcion.EstadoHttp.Should().Be(401);
        repoDummy.ReceivedCalls().Should().BeEmpty();
    }

    // HU 7.1 (RF-07): Consultar una rúbrica inexistente lanza 404 RUBRICA_NO_ENCONTRADA.
    [Fact]
    public async Task ObtenerRubrica_CuandoRubricaNoExiste_LanzaRubricaNoEncontrada()
    {
        // Arrange (Stub nulo tipado)
        var rubricaId = UuidV7.Nuevo();
        var repo = Substitute.For<IRubricaRepository>();
        repo.ObtenerPorIdAsync(rubricaId, Arg.Any<CancellationToken>())
            .Returns((RubricaEvaluacion?)null);
        var sut = CrearSut(repo: repo);

        // Act
        var accion = () => sut.HandleAsync(new ObtenerRubricaQuery(rubricaId), CancellationToken.None);

        // Assert
        var excepcion = (await accion.Should().ThrowAsync<RubricaNoEncontradaException>()).Which;
        excepcion.Codigo.Should().Be(RubricaNoEncontradaException.CodigoError);
        excepcion.EstadoHttp.Should().Be(404);
    }
}

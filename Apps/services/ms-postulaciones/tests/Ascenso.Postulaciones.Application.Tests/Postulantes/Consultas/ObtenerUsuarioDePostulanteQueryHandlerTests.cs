using Ascenso.Postulaciones.Application.Postulantes.Consultas.ObtenerUsuarioDePostulante;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Postulantes.Agregados;
using Ascenso.Postulaciones.Domain.Postulantes.ObjetosValor;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Postulaciones.Application.Tests.Postulantes.Consultas;

public sealed class ObtenerUsuarioDePostulanteQueryHandlerTests
{
    private static readonly Guid _usuarioId = Guid.Parse("01966000-0000-7000-8000-000000000021");
    private static readonly DateTimeOffset _fechaRegistro = new(2026, 11, 14, 13, 0, 0, TimeSpan.Zero);

    private readonly IPostulanteRepository _postulanteRepository = Substitute.For<IPostulanteRepository>();
    private readonly ObtenerUsuarioDePostulanteQueryHandler _handler;

    public ObtenerUsuarioDePostulanteQueryHandlerTests()
    {
        _handler = new ObtenerUsuarioDePostulanteQueryHandler(_postulanteRepository);
    }

    [Fact]
    public async Task Debe_DevolverElUsuarioDeIdentidad_Cuando_ElPostulanteExiste()
    {
        // Arrange
        var postulante = CrearPostulante();
        _postulanteRepository
            .ObtenerPorIdAsync(postulante.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Postulante?>(postulante));

        // Act
        var resultado = await _handler.HandleAsync(new ObtenerUsuarioDePostulanteQuery(postulante.Id));

        // Assert
        resultado.Should().Be(new UsuarioDePostulanteDto(postulante.Id, _usuarioId));
        postulante.Id.Should().NotBe(_usuarioId, "el expediente y el usuario de identidad son identificadores distintos");
    }

    [Fact]
    public async Task Debe_LanzarPostulanteNoEncontrado_Cuando_ElPostulanteNoExiste()
    {
        // Arrange
        var postulanteId = Guid.NewGuid();
        _postulanteRepository
            .ObtenerPorIdAsync(postulanteId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Postulante?>(null));

        // Act
        var accion = () => _handler.HandleAsync(new ObtenerUsuarioDePostulanteQuery(postulanteId));

        // Assert
        await accion.Should().ThrowAsync<PostulanteNoEncontradoException>();
    }

    [Fact]
    public async Task Debe_LanzarPostulanteNoEncontrado_SinConsultarRepositorio_Cuando_ElIdEstaVacio()
    {
        // Act
        var accion = () => _handler.HandleAsync(new ObtenerUsuarioDePostulanteQuery(Guid.Empty));

        // Assert
        await accion.Should().ThrowAsync<PostulanteNoEncontradoException>();
        await _postulanteRepository.DidNotReceiveWithAnyArgs().ObtenerPorIdAsync(default, default);
    }

    private static Postulante CrearPostulante()
        => Postulante.Crear(
            personaId: null,
            _usuarioId,
            "12345678",
            "Ana",
            "Pérez Gómez",
            new DatosContacto("ana.perez@example.com", "+51 999 888 777"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            CondicionAcademicaIngreso.Admitido,
            aceptaTratamientoDatos: true,
            _fechaRegistro);
}

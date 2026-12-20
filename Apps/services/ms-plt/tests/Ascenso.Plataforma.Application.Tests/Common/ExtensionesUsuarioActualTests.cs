using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentAssertions;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.Common;

public sealed class ExtensionesUsuarioActualTests
{
    [Fact]
    public void ObtenerUsuarioIdRequerido_CuandoEstaAutenticado_RetornaUsuarioId()
    {
        // Arrange
        var usuarioId = Guid.Parse("01900000-0000-7000-8000-000000000201");
        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(true);
        usuarioActual.UsuarioId.Returns(usuarioId);

        // Act
        var resultado = usuarioActual.ObtenerUsuarioIdRequerido();

        // Assert
        resultado.Should().Be(usuarioId);
    }

    [Theory]
    [InlineData(false, "01900000-0000-7000-8000-000000000201")]
    [InlineData(true, "00000000-0000-0000-0000-000000000000")]
    public void ObtenerUsuarioIdRequerido_CuandoNoEstaAutenticadoOSinId_LanzaNoAutenticado401(
        bool estaAutenticado,
        string usuarioIdTexto)
    {
        // Arrange
        var usuarioActual = Substitute.For<IUsuarioActual>();
        usuarioActual.EstaAutenticado.Returns(estaAutenticado);
        usuarioActual.UsuarioId.Returns(Guid.Parse(usuarioIdTexto));

        // Act
        var accion = () => usuarioActual.ObtenerUsuarioIdRequerido();

        // Assert
        accion.Should()
            .Throw<NoAutenticadoException>()
            .Where(ex => ex.EstadoHttp == 401 && ex.Codigo == "NO_AUTENTICADO");
    }
}

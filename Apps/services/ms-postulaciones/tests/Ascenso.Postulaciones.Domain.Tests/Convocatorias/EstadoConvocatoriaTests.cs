using Ascenso.Postulaciones.Domain.Enums;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Convocatorias;

public sealed class EstadoConvocatoriaTests
{
    [Theory]
    [InlineData(EstadoConvocatoria.Borrador, "BORRADOR")]
    [InlineData(EstadoConvocatoria.Publicada, "PUBLICADA")]
    [InlineData(EstadoConvocatoria.Cerrada, "CERRADA")]
    [InlineData(EstadoConvocatoria.Cancelada, "CANCELADA")]
    public void Debe_TraducirBidireccionalmente_Cuando_CodigoEsValido(
        EstadoConvocatoria estado,
        string codigoEsperado)
    {
        estado.ACodigo().Should().Be(codigoEsperado);
        CodigoEnum.DesdeCodigo<EstadoConvocatoria>(codigoEsperado).Should().Be(estado);
    }

    [Fact]
    public void Debe_LanzarArgumentException_Cuando_CodigoEsDesconocido()
    {
        var accion = () => CodigoEnum.DesdeCodigo<EstadoConvocatoria>("DESCONOCIDA");

        accion.Should().Throw<ArgumentException>();
    }
}

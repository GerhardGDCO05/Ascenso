using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Convocatorias;

public sealed class ConvocatoriaNoEncontradaExceptionTests
{
    [Fact]
    public void Debe_ExponerCodigoYEstado404_Cuando_SeInstancia()
    {
        var excepcion = new ConvocatoriaNoEncontradaException();

        excepcion.Codigo.Should().Be("CONVOCATORIA_NO_ENCONTRADA");
        excepcion.EstadoHttp.Should().Be(404);
        excepcion.Message.Should().NotBeNullOrWhiteSpace();
    }
}

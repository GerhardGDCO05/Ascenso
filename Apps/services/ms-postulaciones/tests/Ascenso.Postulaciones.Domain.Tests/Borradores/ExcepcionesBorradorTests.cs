using Ascenso.Postulaciones.Domain.Excepciones;
using FluentAssertions;

namespace Ascenso.Postulaciones.Domain.Tests.Borradores;

public sealed class ExcepcionesBorradorTests
{
    [Fact]
    public void Debe_ExponerCodigosYEstatusHttpEsperados()
    {
        var perfil = new PerfilIncompletoException();
        perfil.Codigo.Should().Be("PERFIL_INCOMPLETO");
        perfil.EstadoHttp.Should().Be(422);

        var cerrada = new ConvocatoriaCerradaException();
        cerrada.Codigo.Should().Be("CONVOCATORIA_CERRADA");
        cerrada.EstadoHttp.Should().Be(422);

        var doble = new DobleBeneficioException();
        doble.Codigo.Should().Be("DOBLE_BENEFICIO");
        doble.EstadoHttp.Should().Be(422);

        var duplicada = new PostulacionDuplicadaException();
        duplicada.Codigo.Should().Be("POSTULACION_DUPLICADA");
        duplicada.EstadoHttp.Should().Be(409);

        var noEncontrado = new BorradorNoEncontradoException();
        noEncontrado.Codigo.Should().Be("BORRADOR_NO_ENCONTRADO");
        noEncontrado.EstadoHttp.Should().Be(404);
    }
}

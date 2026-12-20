using Ascenso.Postulaciones.Application.Convocatorias.Consultas.ObtenerConvocatoriaPublica;
using FluentAssertions;

namespace Ascenso.Postulaciones.Application.Tests.Convocatorias.Consultas;

public sealed class ObtenerConvocatoriaPublicaQueryValidatorTests
{
    private readonly ObtenerConvocatoriaPublicaQueryValidator _validator = new();

    [Fact]
    public void Debe_FallarConCodigoEsperado_Cuando_ConvocatoriaIdEsVacio()
    {
        var resultado = _validator.Validate(new ObtenerConvocatoriaPublicaQuery(Guid.Empty));

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().ContainSingle(error => error.ErrorCode == "CONVOCATORIA_ID_REQUERIDO");
    }

    [Fact]
    public void Debe_SerValido_Cuando_ConvocatoriaIdEsValido()
    {
        var resultado = _validator.Validate(new ObtenerConvocatoriaPublicaQuery(Guid.NewGuid()));

        resultado.IsValid.Should().BeTrue();
    }
}

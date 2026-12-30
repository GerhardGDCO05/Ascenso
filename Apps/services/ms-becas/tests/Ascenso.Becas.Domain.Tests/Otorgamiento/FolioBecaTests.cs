using Ascenso.Becas.Domain.Otorgamiento.Servicios;

namespace Ascenso.Becas.Domain.Tests.Otorgamiento;

public sealed class FolioBecaTests
{
    [Theory]
    [InlineData("01a2c3c1-5013-780a-9050-000000000001", "BECA-5GAG-9MYA-YSW1")]
    [InlineData("01a2c3c1-5013-780a-9050-000000000002", "BECA-B6A5-Q1W6-9GJF")]
    public void GeneraFoliosEstablesParaBecasConElMismoPrefijo(string id, string esperado)
    {
        Assert.Equal(esperado, FolioBeca.Crear(Guid.Parse(id)));
    }
}

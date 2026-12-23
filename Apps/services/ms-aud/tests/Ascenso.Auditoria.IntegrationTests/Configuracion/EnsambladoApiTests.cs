using System.Reflection;

namespace Ascenso.Auditoria.IntegrationTests.Configuracion;

public sealed class EnsambladoApiTests
{
    [Fact]
    public void Debe_ExponerUnPuntoDeEntrada_Cuando_SeInspeccionaElEnsambladoDeLaApi()
    {
        var ensamblado = Assembly.Load("Ascenso.Auditoria.Api");

        Assert.NotNull(ensamblado.EntryPoint);
    }
}


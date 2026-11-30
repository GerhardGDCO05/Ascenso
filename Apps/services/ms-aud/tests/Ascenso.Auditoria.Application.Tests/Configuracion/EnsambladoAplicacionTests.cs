using System.Reflection;

namespace Ascenso.Auditoria.Application.Tests.Configuracion;

public sealed class EnsambladoAplicacionTests
{
    [Fact]
    public void Debe_CargarElEnsambladoDeAplicacion_Cuando_SeEjecutanLasPruebas()
    {
        var ensamblado = Assembly.Load("Ascenso.Auditoria.Application");

        Assert.Equal("Ascenso.Auditoria.Application", ensamblado.GetName().Name);
    }
}


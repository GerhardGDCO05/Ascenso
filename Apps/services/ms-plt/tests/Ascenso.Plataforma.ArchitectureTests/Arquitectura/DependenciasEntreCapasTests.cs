using System.Reflection;
using Ascenso.Plataforma.Domain.Comun;
using NetArchTest.Rules;

namespace Ascenso.Plataforma.ArchitectureTests.Arquitectura;

public sealed class DependenciasEntreCapasTests
{
    private const string Dominio = "Ascenso.Plataforma.Domain";
    private const string Aplicacion = "Ascenso.Plataforma.Application";
    private const string Infraestructura = "Ascenso.Plataforma.Infrastructure";
    private const string Api = "Ascenso.Plataforma.Api";

    private static readonly string[] _prefijosProhibidosAplicacion =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "MassTransit",
        "Hangfire",
        "Npgsql"
    ];

    [Theory]
    [InlineData(Dominio, Aplicacion)]
    [InlineData(Dominio, Infraestructura)]
    [InlineData(Dominio, Api)]
    [InlineData(Aplicacion, Infraestructura)]
    [InlineData(Aplicacion, Api)]
    [InlineData(Infraestructura, Api)]
    public void Debe_NoReferenciarUnaCapaExterior_Cuando_SeInspeccionanLasReferencias(
        string capa,
        string capaProhibida)
    {
        var referencias = Assembly.Load(capa).GetReferencedAssemblies();

        Assert.DoesNotContain(
            referencias,
            referencia => string.Equals(referencia.Name, capaProhibida, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Debe_NoReferenciarFrameworksDeInfraestructura_Cuando_SeInspeccionaElEnsambladoDeAplicacion()
    {
        var referencias = typeof(Ascenso.Plataforma.Application.DependencyInjection)
            .Assembly
            .GetReferencedAssemblies();

        foreach (var prefijo in _prefijosProhibidosAplicacion)
        {
            Assert.DoesNotContain(
                referencias,
                referencia => referencia.Name?.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase) == true);
        }
    }

    [Fact]
    public void Debe_CumplirReglaNetArchTestDeDominio_Cuando_SeEvaluaLaArquitecturaHexagonal()
    {
        var resultado = Types.InAssembly(typeof(EntidadAuditable).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(Aplicacion, Infraestructura, Api)
            .GetResult();

        Assert.True(resultado.IsSuccessful);
    }
}

using System.Security.Cryptography;
using System.Text;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Domain.Excepciones;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.IntegrationTests.Api;

public sealed class CifradorCuentaInstitucionalTests
{
    [Fact]
    public void Genera_sobres_autenticados_distintos_para_la_misma_cuenta()
    {
        const string numero = "09990000000000000001";
        var clave = RandomNumberGenerator.GetBytes(32);
        var cifrador = new CifradorCuentaInstitucionalAesGcm(Convert.ToBase64String(clave));
        var sobre = cifrador.CifrarSiEsNecesario(numero);
        sobre.Should().NotBe(cifrador.CifrarSiEsNecesario(numero)).And.NotContain(numero);
        var partes = sobre.Split(':');
        partes.Should().HaveCount(4);
        partes[0].Should().Be("v1");
        var plano = new byte[numero.Length];
        using var aes = new AesGcm(clave, 16);
        aes.Decrypt(Convert.FromBase64String(partes[1]), Convert.FromBase64String(partes[3]),
            Convert.FromBase64String(partes[2]), plano);
        Encoding.UTF8.GetString(plano).Should().Be(numero);
    }

    [Theory]
    [InlineData("AQA=")]
    [InlineData("AQID")]
    [InlineData("invalida!")]
    public void Rechaza_clave_invalida_sin_devolver_el_numero(string clave)
    {
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [CifradorCuentaInstitucionalAesGcm.ClaveConfiguracion] = clave
        }).Build();
        using var servicios = new ServiceCollection().AgregarCifradoCuentasProgramas(configuracion).BuildServiceProvider();
        var cifrador = servicios.GetRequiredService<ICifradorCuentaInstitucional>();
        var cifrar = () => cifrador.CifrarSiEsNecesario("09990000000000000001");
        cifrar.Should().Throw<CifradoInstitucionalNoDisponibleException>();
    }
}

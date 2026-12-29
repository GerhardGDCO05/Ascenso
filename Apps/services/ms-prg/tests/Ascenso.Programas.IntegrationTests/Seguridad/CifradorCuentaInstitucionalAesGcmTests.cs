using System.Security.Cryptography;
using System.Text;
using Ascenso.Programas.Application.Universidades.Abstracciones;
using Ascenso.Programas.Infrastructure.Adapters.Seguridad;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.IntegrationTests.Seguridad;

public sealed class CifradorCuentaInstitucionalAesGcmTests
{
    private static readonly string _claveValidaBase64 = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());

    [Fact]
    public void Debe_CifrarCuentaPlanaEnFormatoV1CompatibleYDescifrableConLaMismaClave()
    {
        var cifrador = new CifradorCuentaInstitucionalAesGcm(_claveValidaBase64);
        const string cuentaPlana = "01050012345678901234";

        var sobre = cifrador.CifrarSiEsNecesario(cuentaPlana);

        FormatoSobreCuentaInstitucional.EsCompatible(sobre).Should().BeTrue();
        sobre.Should().NotContain(cuentaPlana);
        sobre.Length.Should().BeLessThanOrEqualTo(200);

        var partes = sobre.Split(':');
        var nonce = Convert.FromBase64String(partes[1]);
        var tag = Convert.FromBase64String(partes[2]);
        var ciphertext = Convert.FromBase64String(partes[3]);
        var descifrado = new byte[ciphertext.Length];

        using var aes = new AesGcm(Convert.FromBase64String(_claveValidaBase64), 16);
        aes.Decrypt(nonce, ciphertext, tag, descifrado);

        Encoding.UTF8.GetString(descifrado).Should().Be(cuentaPlana);
    }

    [Fact]
    public void Debe_ConservarSobreYaCifradoSinDobleCifrado()
    {
        var cifrador = new CifradorCuentaInstitucionalAesGcm(_claveValidaBase64);
        const string sobreExistente = "v1:AAAAAAAAAAAAAAAA:AAAAAAAAAAAAAAAAAAAAAA==:AQID";

        var resultado = cifrador.CifrarSiEsNecesario(sobreExistente);

        resultado.Should().Be(sobreExistente);
    }

    [Fact]
    public void Debe_FallarCerradoEnProduccion_Cuando_NoExisteClaveConfigurada()
    {
        var configuracionVacia = new ConfigurationBuilder().Build();
        var variablePrevia = Environment.GetEnvironmentVariable(CifradorCuentaInstitucionalAesGcm.VariableEntornoClave);
        try
        {
            Environment.SetEnvironmentVariable(CifradorCuentaInstitucionalAesGcm.VariableEntornoClave, null);

            var accion = () => CifradorCuentaInstitucionalAesGcm.CrearDesdeConfiguracion(
                configuracionVacia,
                permitirClaveEfimeraSiFalta: false);

            accion.Should().Throw<InvalidOperationException>()
                .WithMessage($"*{CifradorCuentaInstitucionalAesGcm.VariableEntornoClave}*");
        }
        finally
        {
            Environment.SetEnvironmentVariable(CifradorCuentaInstitucionalAesGcm.VariableEntornoClave, variablePrevia);
        }
    }

    [Fact]
    public void Debe_PermitirClaveEfimeraEnDesarrollo_Cuando_NoExisteClaveConfigurada()
    {
        var configuracionVacia = new ConfigurationBuilder().Build();
        var cifrador = CifradorCuentaInstitucionalAesGcm.CrearDesdeConfiguracion(
            configuracionVacia,
            permitirClaveEfimeraSiFalta: true);

        var sobre = cifrador.CifrarSiEsNecesario("01050012345678901234");

        FormatoSobreCuentaInstitucional.EsCompatible(sobre).Should().BeTrue();
    }

    [Fact]
    public void Debe_RechazarClaveConLongitudInvalida()
    {
        var claveCorta = Convert.ToBase64String(new byte[16]);

        var accion = () => new CifradorCuentaInstitucionalAesGcm(claveCorta);

        accion.Should().Throw<ArgumentException>();
    }
}

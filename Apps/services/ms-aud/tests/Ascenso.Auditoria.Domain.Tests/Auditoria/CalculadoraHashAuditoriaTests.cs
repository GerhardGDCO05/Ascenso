using Ascenso.Auditoria.Domain.Auditoria.Servicios;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

public sealed class CalculadoraHashAuditoriaTests
{
    [Fact]
    public void Debe_ProducirElMismoHash_Cuando_SeCalculaDosVecesConLosMismosDatos()
    {
        var datos = DecisionesDePrueba.Suspension();

        var primero = CalculadoraHashAuditoria.Calcular(1, datos, CalculadoraHashAuditoria.HashGenesis);
        var segundo = CalculadoraHashAuditoria.Calcular(1, datos, CalculadoraHashAuditoria.HashGenesis);

        Assert.Equal(primero, segundo);
        Assert.True(CalculadoraHashAuditoria.EsHashValido(primero));
    }

    [Fact]
    public void Debe_CambiarElHash_Cuando_SeAlteraLaJustificacion()
    {
        var eventoOrigenId = Guid.NewGuid();
        var original = DecisionesDePrueba.Suspension(eventoOrigenId);
        var manipulado = DecisionesDePrueba.Suspension(eventoOrigenId, "Justificación alterada.");

        var hashOriginal = CalculadoraHashAuditoria.Calcular(1, original, CalculadoraHashAuditoria.HashGenesis);
        var hashManipulado = CalculadoraHashAuditoria.Calcular(1, manipulado, CalculadoraHashAuditoria.HashGenesis);

        Assert.NotEqual(hashOriginal, hashManipulado);
    }

    [Fact]
    public void Debe_CambiarElHash_Cuando_CambiaElHashAnteriorOLaSecuencia()
    {
        var datos = DecisionesDePrueba.Suspension();
        var otroHashAnterior = new string('a', 64);

        var hashBase = CalculadoraHashAuditoria.Calcular(1, datos, CalculadoraHashAuditoria.HashGenesis);

        Assert.NotEqual(hashBase, CalculadoraHashAuditoria.Calcular(1, datos, otroHashAnterior));
        Assert.NotEqual(hashBase, CalculadoraHashAuditoria.Calcular(2, datos, CalculadoraHashAuditoria.HashGenesis));
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    public void Debe_RechazarElCalculo_Cuando_ElHashAnteriorEsInvalido(string hashAnterior)
    {
        Assert.Throws<ArgumentException>(
            () => CalculadoraHashAuditoria.Calcular(1, DecisionesDePrueba.Suspension(), hashAnterior));
    }

    [Fact]
    public void Debe_TenerSesentaYCuatroCeros_Cuando_SeUsaElHashGenesis()
    {
        Assert.Equal(new string('0', 64), CalculadoraHashAuditoria.HashGenesis);
    }
}

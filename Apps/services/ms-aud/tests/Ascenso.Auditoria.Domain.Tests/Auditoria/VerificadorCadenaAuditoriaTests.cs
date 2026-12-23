using System.Reflection;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

public sealed class VerificadorCadenaAuditoriaTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_ReportarCadenaIntegra_Cuando_NingunEslabonFueAlterado()
    {
        var cadena = CrearCadena(5);
        var verificador = new VerificadorCadenaAuditoria();

        var continuar = verificador.VerificarTramo(cadena);

        Assert.True(continuar);
        Assert.True(verificador.EsIntegra);
        Assert.Equal(5, verificador.RegistrosVerificados);
        Assert.Null(verificador.SecuenciaComprometida);
    }

    [Fact]
    public void Debe_IdentificarLaSecuencia_Cuando_SeAlteraElContenidoDeUnEslabon()
    {
        var cadena = CrearCadena(5);
        AlterarJustificacion(cadena[2]);
        var verificador = new VerificadorCadenaAuditoria();

        verificador.VerificarTramo(cadena);

        Assert.False(verificador.EsIntegra);
        Assert.Equal(3, verificador.SecuenciaComprometida);
        Assert.Equal(2, verificador.RegistrosVerificados);
    }

    [Fact]
    public void Debe_DetectarUnEslabonFaltante_Cuando_SeEliminaUnRegistroDeLaCadena()
    {
        var cadena = CrearCadena(4);
        cadena.RemoveAt(1);
        var verificador = new VerificadorCadenaAuditoria();

        verificador.VerificarTramo(cadena);

        Assert.False(verificador.EsIntegra);
        Assert.Equal(2, verificador.SecuenciaComprometida);
    }

    [Fact]
    public void Debe_VerificarPorTramos_Cuando_LaCadenaSeLeeEnPartes()
    {
        var cadena = CrearCadena(6);
        var verificador = new VerificadorCadenaAuditoria();

        Assert.True(verificador.VerificarTramo(cadena.Take(3)));
        Assert.True(verificador.VerificarTramo(cadena.Skip(3)));

        Assert.True(verificador.EsIntegra);
        Assert.Equal(6, verificador.RegistrosVerificados);
    }

    private static List<RegistroAuditoria> CrearCadena(int cantidad)
    {
        var cadena = new List<RegistroAuditoria>();
        RegistroAuditoria? anterior = null;
        for (var i = 0; i < cantidad; i++)
        {
            anterior = RegistroAuditoria.Registrar(DecisionesDePrueba.Suspension(), anterior, _fecha.AddMinutes(i));
            cadena.Add(anterior);
        }

        return cadena;
    }

    private static void AlterarJustificacion(RegistroAuditoria registro)
        => typeof(RegistroAuditoria)
            .GetField("<MotivoJustificado>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(registro, "Justificación alterada.");
}

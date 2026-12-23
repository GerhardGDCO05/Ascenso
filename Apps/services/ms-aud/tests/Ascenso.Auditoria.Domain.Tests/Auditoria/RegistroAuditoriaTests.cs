using System.Reflection;
using Ascenso.Auditoria.Domain.Auditoria.Agregados;
using Ascenso.Auditoria.Domain.Auditoria.Enums;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;
using Ascenso.Auditoria.Domain.Auditoria.Servicios;
using Ascenso.Auditoria.Domain.Comun;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

public sealed class RegistroAuditoriaTests
{
    private static readonly DateTimeOffset _fechaRegistro = new(2026, 11, 30, 14, 20, 0, TimeSpan.Zero);

    [Fact]
    public void Debe_IniciarLaCadenaConSecuenciaUnoYHashGenesis_Cuando_NoExisteEslabonPrevio()
    {
        var datos = DecisionesDePrueba.Suspension();

        var registro = RegistroAuditoria.Registrar(datos, ultimoEslabon: null, _fechaRegistro);

        Assert.Equal(1, registro.Secuencia);
        Assert.Equal(CalculadoraHashAuditoria.HashGenesis, registro.HashAnterior);
        Assert.True(CalculadoraHashAuditoria.EsHashValido(registro.HashRegistro));
        Assert.True(UuidV7.EsVersion7(registro.Id));
    }

    [Fact]
    public void Debe_EncadenarConElEslabonAnterior_Cuando_SeRegistraUnaNuevaDecision()
    {
        var primero = RegistroAuditoria.Registrar(DecisionesDePrueba.Suspension(), null, _fechaRegistro);

        var segundo = RegistroAuditoria.Registrar(DecisionesDePrueba.Suspension(), primero, _fechaRegistro.AddMinutes(1));

        Assert.Equal(2, segundo.Secuencia);
        Assert.Equal(primero.HashRegistro, segundo.HashAnterior);
        Assert.NotEqual(primero.HashRegistro, segundo.HashRegistro);
    }

    [Fact]
    public void Debe_CapturarLosDatosObligatorios_Cuando_SeRegistraLaSuspensionDeUnaBeca()
    {
        var datos = DecisionesDePrueba.Suspension();

        var registro = RegistroAuditoria.Registrar(datos, null, _fechaRegistro);

        Assert.Equal(TipoAccionAuditoria.Suspension, registro.TipoAccion);
        Assert.Equal(datos.UsuarioAutorId, registro.UsuarioAutorId);
        Assert.Equal(datos.FechaHoraExacta, registro.FechaHoraExacta);
        Assert.Equal("SUSPENDIDA", registro.EstadoNuevo);
        Assert.Equal(datos.MotivoJustificado, registro.MotivoJustificado);
        Assert.Equal(datos.EventoOrigenId, registro.EventoOrigenId);
        Assert.Equal(datos.CorrelacionId, registro.CorrelacionId);
        Assert.Equal(_fechaRegistro, registro.FechaCreacion);
    }

    [Fact]
    public void Debe_RegistrarComoCierreDeOferta_Cuando_LaOfertaExpira()
    {
        var datos = new DatosDecisionAuditada(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ms-bec",
            DecisionesDePrueba.Fecha,
            Guid.NewGuid(),
            "SISTEMA",
            "ExpirarOfertaBecaJob",
            TipoAccionAuditoria.CierreOferta,
            "OfertaBeca",
            Guid.NewGuid(),
            "PENDIENTE_RESPUESTA",
            "EXPIRADA",
            "OFERTA_EXPIRADA: vencieron los 15 días sin respuesta del postulante.");

        var registro = RegistroAuditoria.Registrar(datos, null, _fechaRegistro);

        Assert.Equal(TipoAccionAuditoria.CierreOferta, registro.TipoAccion);
        Assert.NotEqual(TipoAccionAuditoria.Revocacion, registro.TipoAccion);
    }

    [Fact]
    public void Debe_ConservarElHashIntegro_Cuando_ElRegistroNoFueAlterado()
    {
        var registro = RegistroAuditoria.Registrar(DecisionesDePrueba.Suspension(), null, _fechaRegistro);

        Assert.True(registro.TieneHashIntegro());
    }

    [Fact]
    public void Debe_DetectarLaManipulacion_Cuando_SeAlteraLaJustificacionAlmacenada()
    {
        var registro = RegistroAuditoria.Registrar(DecisionesDePrueba.Suspension(), null, _fechaRegistro);

        // Simula una edición directa en el almacenamiento, saltándose el dominio.
        var campo = typeof(RegistroAuditoria).GetField(
            "<MotivoJustificado>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        campo.SetValue(registro, "Justificación reescrita después de registrada.");

        Assert.False(registro.TieneHashIntegro());
    }

    [Fact]
    public void Debe_NoExponerOperacionesDeModificacion_Cuando_SeInspeccionaElAgregado()
    {
        var metodosPublicos = typeof(RegistroAuditoria)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name)
            .Where(n => !n.StartsWith("get_", StringComparison.Ordinal));

        Assert.Equal(["ADatosDecision", "TieneHashIntegro"], metodosPublicos.Order());
        Assert.All(
            typeof(RegistroAuditoria).GetProperties(),
            propiedad => Assert.False(propiedad.SetMethod?.IsPublic ?? false));
    }
}

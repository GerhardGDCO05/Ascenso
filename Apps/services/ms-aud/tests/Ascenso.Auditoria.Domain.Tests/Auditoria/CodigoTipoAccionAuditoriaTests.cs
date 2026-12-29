using Ascenso.Auditoria.Domain.Auditoria.Enums;

namespace Ascenso.Auditoria.Domain.Tests.Auditoria;

public sealed class CodigoTipoAccionAuditoriaTests
{
    [Theory]
    [InlineData(TipoAccionAuditoria.Suspension, "SUSPENSION")]
    [InlineData(TipoAccionAuditoria.CierreOferta, "CIERRE_OFERTA")]
    [InlineData(TipoAccionAuditoria.Revocacion, "REVOCACION")]
    [InlineData(TipoAccionAuditoria.Administracion, "ADMINISTRACION")]
    [InlineData(TipoAccionAuditoria.SeguridadOtp, "SEGURIDAD_OTP")]
    public void Debe_TraducirEnAmbosSentidos_Cuando_ElCodigoEsValido(TipoAccionAuditoria tipo, string codigo)
    {
        Assert.Equal(codigo, tipo.ACodigo());
        Assert.Equal(tipo, CodigoTipoAccionAuditoria.DesdeCodigo(codigo));
        Assert.True(CodigoTipoAccionAuditoria.TryDesdeCodigo($" {codigo.ToLowerInvariant()} ", out var normalizado));
        Assert.Equal(tipo, normalizado);
    }

    [Fact]
    public void Debe_RechazarElCodigo_Cuando_NoCorrespondeANingunTipo()
    {
        Assert.False(CodigoTipoAccionAuditoria.TryDesdeCodigo("BORRAR_TODO", out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => CodigoTipoAccionAuditoria.DesdeCodigo("BORRAR_TODO"));
    }
}

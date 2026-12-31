using Ascenso.Auditoria.Domain.Comun;

namespace Ascenso.Auditoria.Domain.Tests.Comun;

public sealed class ReferenciaPublicaTests
{
    [Theory]
    [InlineData("01a2c3c1-5013-780a-9050-000000000001", "BECA-5GAG-9MYA-YSW1")]
    [InlineData("01a2c3c1-5013-780a-9050-000000000002", "BECA-B6A5-Q1W6-9GJF")]
    public void Beca_CoincideConElFolioQueImprimeMsBec(string id, string esperado)
    {
        Assert.Equal(esperado, ReferenciaPublica.Beca(Guid.Parse(id)));
    }

    [Fact]
    public void Folios_NoContienenElUuidYDistinguenEntidades()
    {
        var id = Guid.Parse("01a2c3c1-5013-780a-9050-000000000001");

        var donante = ReferenciaPublica.Donante(id);

        Assert.Matches("^DON-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$", donante);
        Assert.DoesNotContain(id.ToString(), donante, StringComparison.OrdinalIgnoreCase);
        Assert.StartsWith("PRG-", ReferenciaPublica.Programa(id), StringComparison.Ordinal);
        Assert.StartsWith("UNI-", ReferenciaPublica.Universidad(id), StringComparison.Ordinal);
        Assert.StartsWith("CAR-", ReferenciaPublica.Carrera(id), StringComparison.Ordinal);
        Assert.StartsWith("PER-", ReferenciaPublica.Periodo(id), StringComparison.Ordinal);
    }

    [Fact]
    public void CodigoVerificacion_TieneFormatoLegibleYSeRecuperaElUuid()
    {
        var id = UuidV7.Nuevo(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

        var codigo = ReferenciaPublica.CodigoVerificacion(id);

        Assert.Matches("^VER-[0-7][0-9A-HJKMNP-TV-Z]{5}(-[0-9A-HJKMNP-TV-Z]{5}){4}$", codigo);
        Assert.True(ReferenciaPublica.IntentarLeerCodigoVerificacion(codigo, out var leido));
        Assert.Equal(id, leido);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000001")]
    [InlineData("ffffffff-ffff-ffff-ffff-ffffffffffff")]
    [InlineData("01a2c3c1-5013-780a-9050-000000000001")]
    public void CodigoVerificacion_EsReversibleEnLosExtremos(string texto)
    {
        var id = Guid.Parse(texto);

        Assert.True(ReferenciaPublica.IntentarLeerCodigoVerificacion(ReferenciaPublica.CodigoVerificacion(id), out var leido));
        Assert.Equal(id, leido);
    }

    [Fact]
    public void IntentarLeer_AceptaMinusculasSinGuionesYConfusionesHabituales()
    {
        var id = Guid.Parse("01a2c3c1-5013-780a-9050-000000000001");
        var codigo = ReferenciaPublica.CodigoVerificacion(id);
        var escrito = codigo.Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant().Replace('0', 'o').Replace('1', 'l');

        Assert.True(ReferenciaPublica.IntentarLeerCodigoVerificacion(escrito, out var leido));
        Assert.Equal(id, leido);
    }

    [Fact]
    public void IntentarLeer_AceptaElUuidDeConstanciasAnteriores()
    {
        var id = Guid.Parse("01a2c3c1-5013-780a-9050-000000000001");

        Assert.True(ReferenciaPublica.IntentarLeerCodigoVerificacion(id.ToString(), out var leido));
        Assert.Equal(id, leido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("VER-123")]
    [InlineData("ABC-01JH2K-8M4QX-7RT9V-C2NPB-6WZ3D")]
    [InlineData("VER-81JH2K-8M4QX-7RT9V-C2NPB-6WZ3D")]
    [InlineData("VER-01JH2K-8M4QX-7RT9V-C2NPB-6WZ3U")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void IntentarLeer_RechazaCodigosInvalidos(string? texto)
    {
        Assert.False(ReferenciaPublica.IntentarLeerCodigoVerificacion(texto, out _));
    }
}

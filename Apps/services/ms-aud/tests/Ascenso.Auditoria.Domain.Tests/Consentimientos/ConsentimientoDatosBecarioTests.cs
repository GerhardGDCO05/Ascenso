using Ascenso.Auditoria.Domain.Consentimientos.Agregados;
using Ascenso.Auditoria.Domain.Excepciones;

namespace Ascenso.Auditoria.Domain.Tests.Consentimientos;

public sealed class ConsentimientoDatosBecarioTests
{
    private static readonly DateTimeOffset _fecha = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid _postulante = Guid.NewGuid();
    private static readonly Guid _usuario = Guid.NewGuid();

    [Fact]
    public void Debe_QuedarVigente_Cuando_ElBecarioOtorgaElConsentimiento()
    {
        var consentimiento = Otorgar();

        Assert.True(consentimiento.EstaVigente);
        Assert.Equal(_fecha, consentimiento.FechaConsentimiento);
        Assert.Equal("Mostrar mi caso al donante", consentimiento.AlcanceConsentimiento);
        Assert.Equal(1, consentimiento.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Debe_Rechazar_Cuando_NoSeIndicaElAlcance(string? alcance)
    {
        var excepcion = Assert.Throws<ConsentimientoInvalidoException>(
            () => ConsentimientoDatosBecario.Otorgar(_postulante, Guid.NewGuid(), Guid.NewGuid(), alcance, _usuario, _fecha));

        Assert.Equal("alcanceConsentimiento", excepcion.Campo);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_ElAlcanceEsDemasiadoLargo()
    {
        Assert.Throws<ConsentimientoInvalidoException>(() => ConsentimientoDatosBecario.Otorgar(
            _postulante, Guid.NewGuid(), Guid.NewGuid(), new string('a', ConsentimientoDatosBecario.LongitudMaximaAlcance + 1), _usuario, _fecha));
    }

    [Fact]
    public void Debe_Rechazar_Cuando_FaltaElDonante()
    {
        var excepcion = Assert.Throws<ConsentimientoInvalidoException>(
            () => ConsentimientoDatosBecario.Otorgar(_postulante, Guid.NewGuid(), Guid.Empty, "alcance", _usuario, _fecha));

        Assert.Equal("donanteId", excepcion.Campo);
    }

    [Fact]
    public void Debe_DejarDeEstarVigente_Cuando_ElTitularLoRevoca()
    {
        var consentimiento = Otorgar();

        consentimiento.Revocar(_postulante, _usuario, _fecha.AddDays(1));

        Assert.False(consentimiento.EstaVigente);
        Assert.Equal(_fecha.AddDays(1), consentimiento.FechaRevocacion);
        Assert.Equal(2, consentimiento.Version);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_OtraPersonaIntentaRevocar()
    {
        var consentimiento = Otorgar();

        Assert.Throws<ConsentimientoAjenoException>(() => consentimiento.Revocar(Guid.NewGuid(), _usuario, _fecha));
        Assert.True(consentimiento.EstaVigente);
    }

    [Fact]
    public void Debe_Rechazar_Cuando_YaFueRevocado()
    {
        var consentimiento = Otorgar();
        consentimiento.Revocar(_postulante, _usuario, _fecha);

        Assert.Throws<ConsentimientoYaRevocadoException>(() => consentimiento.Revocar(_postulante, _usuario, _fecha));
    }

    private static ConsentimientoDatosBecario Otorgar()
        => ConsentimientoDatosBecario.Otorgar(_postulante, Guid.NewGuid(), Guid.NewGuid(), "  Mostrar mi caso al donante ", _usuario, _fecha);
}

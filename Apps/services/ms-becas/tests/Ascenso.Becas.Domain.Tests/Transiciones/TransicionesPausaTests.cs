using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Excepciones;
using Ascenso.Becas.Domain.Transiciones;

namespace Ascenso.Becas.Domain.Tests.Transiciones;

public sealed class TransicionesPausaTests
{
    [Fact]
    public void Debe_UsarLosCodigosDeTipoYEstadoDefinidosParaRf27()
    {
        Assert.Equal(["PAUSA", "APLAZAMIENTO"],
            Enum.GetValues<TipoPausa>().Select(tipo => tipo.ACodigo()));
        Assert.Equal(["SOLICITADA", "EN_REVISION", "APROBADA_ACTIVA", "RECHAZADA", "REACTIVADA"],
            Enum.GetValues<EstadoPausa>().Select(estado => estado.ACodigo()));
    }

    [Fact]
    public void Debe_PermitirSoloLasTransicionesDelDdd()
    {
        var esperadas = new HashSet<(EstadoPausa Origen, EstadoPausa Destino)>
        {
            (EstadoPausa.Solicitada, EstadoPausa.EnRevision),
            (EstadoPausa.EnRevision, EstadoPausa.AprobadaActiva),
            (EstadoPausa.EnRevision, EstadoPausa.Rechazada),
            (EstadoPausa.AprobadaActiva, EstadoPausa.Reactivada)
        };

        foreach (var origen in Enum.GetValues<EstadoPausa>())
        {
            foreach (var destino in Enum.GetValues<EstadoPausa>())
            {
                Assert.Equal(esperadas.Contains((origen, destino)),
                    TransicionesPausa.Tabla.EsPermitida(origen, destino));
            }
        }

        Assert.Equal(esperadas.Count, TransicionesPausa.Tabla.Permitidas.Count);
    }

    [Fact]
    public void Debe_RechazarTransicionesNoPermitidas_YReconocerTerminales()
    {
        Assert.Throws<TransicionEstadoInvalidaException>(() =>
            TransicionesPausa.Tabla.Validar(EstadoPausa.Solicitada, EstadoPausa.AprobadaActiva));
        Assert.Throws<TransicionEstadoInvalidaException>(() =>
            TransicionesPausa.Tabla.Validar(EstadoPausa.Rechazada, EstadoPausa.EnRevision));

        Assert.Equal([EstadoPausa.Rechazada, EstadoPausa.Reactivada],
            TransicionesPausa.Tabla.Terminales.Order());
        Assert.False(TransicionesPausa.Tabla.EsTerminal(EstadoPausa.AprobadaActiva));
    }
}

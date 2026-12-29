namespace Ascenso.Becas.Domain.Ports;

/// <summary>Lectura protegida de cartas sin URL pública en almacenamiento local.</summary>
public interface ILecturaCartaLocal
{
    Stream AbrirCarta(Guid becaId, Guid ofertaId);
}

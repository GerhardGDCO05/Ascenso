namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>Verificación de referencias antes de eliminar un periodo programado (RF-38).</summary>
public interface IConsultaUsoPeriodo
{
    Task<bool> EstaEnUsoAsync(Guid periodoId, CancellationToken ct);
}

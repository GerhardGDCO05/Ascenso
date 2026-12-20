namespace Ascenso.Becas.Application.Pausas.Puertos;

public sealed record ConfiguracionPausaPrograma(int DuracionMaximaPeriodos);

public interface IConfiguracionPausaPrograma
{
    Task<ConfiguracionPausaPrograma?> ObtenerAsync(Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);
}

namespace Ascenso.Programas.Domain.Excepciones;

public sealed class VentanaRenovacionNoEncontradaException : DomainException
{
    public const string CodigoError = "VENTANA_RENOVACION_NO_ENCONTRADA";

    public VentanaRenovacionNoEncontradaException(Guid programaBecaId, Guid periodoAcademicoId)
        : base(
            CodigoError,
            404,
            $"No existe una ventana de renovación configurada para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

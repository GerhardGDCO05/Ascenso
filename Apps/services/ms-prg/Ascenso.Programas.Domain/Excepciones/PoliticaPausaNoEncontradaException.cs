namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PoliticaPausaNoEncontradaException : DomainException
{
    public const string CodigoError = "POLITICA_PAUSA_NO_ENCONTRADA";

    public PoliticaPausaNoEncontradaException(Guid programaBecaId, Guid periodoAcademicoId)
        : base(
            CodigoError,
            404,
            $"No existe una política de pausa vigente para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

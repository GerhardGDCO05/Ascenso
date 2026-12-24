namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PlanDesembolsosNoEncontradoException : DomainException
{
    public const string CodigoError = "PLAN_DESEMBOLSOS_NO_ENCONTRADO";

    public PlanDesembolsosNoEncontradoException(Guid programaBecaId, Guid periodoAcademicoId)
        : base(
            CodigoError,
            404,
            $"No existe un plan de desembolsos activo para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

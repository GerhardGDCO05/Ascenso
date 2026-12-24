namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PlanRenovacionNoEncontradoException : DomainException
{
    public const string CodigoError = "PLAN_RENOVACION_NO_ENCONTRADO";

    public PlanRenovacionNoEncontradoException(Guid programaBecaId, Guid periodoAcademicoId)
        : base(
            CodigoError,
            404,
            $"No existe un plan de renovación vigente y consistente para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

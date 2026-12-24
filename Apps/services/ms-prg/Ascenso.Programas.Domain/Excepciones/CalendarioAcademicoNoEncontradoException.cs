namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CalendarioAcademicoNoEncontradoException : DomainException
{
    public const string CodigoError = "CALENDARIO_ACADEMICO_NO_ENCONTRADO";

    public CalendarioAcademicoNoEncontradoException(Guid programaBecaId, Guid periodoAcademicoId)
        : base(
            CodigoError,
            404,
            $"No existe un calendario académico activo para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PoliticaPausaNoEncontradaException : DomainException
{
    public const string CodigoError = "POLITICA_PAUSA_NO_ENCONTRADA";

    public PoliticaPausaNoEncontradaException(Guid programaBecaId, Guid periodoAcademicoId, bool sinCalendario = false)
        : base(
            CodigoError,
            404,
            $"No existe una política de pausa vigente para el programa '{programaBecaId}' en el período '{periodoAcademicoId}'.")
    {
        Causa = sinCalendario ? CalendarioAcademicoNoEncontradoException.CodigoError : "POLITICA_PAUSA_NO_CONFIGURADA";
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
    }

    public string Causa { get; }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoAcademicoId { get; }
}

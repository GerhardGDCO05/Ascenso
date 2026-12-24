namespace Ascenso.Programas.Domain.Excepciones;

public sealed class PeriodoSiguienteNoEncontradoException : DomainException
{
    public const string CodigoError = "PERIODO_SIGUIENTE_NO_ENCONTRADO";

    public PeriodoSiguienteNoEncontradoException(Guid programaBecaId, Guid periodoOrigenId)
        : base(
            CodigoError,
            404,
            $"No existe un período siguiente configurado para el programa '{programaBecaId}' desde el período '{periodoOrigenId}'.")
    {
        ProgramaBecaId = programaBecaId;
        PeriodoOrigenId = periodoOrigenId;
    }

    public Guid ProgramaBecaId { get; }

    public Guid PeriodoOrigenId { get; }
}

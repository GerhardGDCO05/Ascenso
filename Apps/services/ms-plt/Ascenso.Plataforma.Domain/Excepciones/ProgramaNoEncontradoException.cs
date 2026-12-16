namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando alguno de los identificadores de programa asignados no existe en MS-PRG.
/// </summary>
public sealed class ProgramaNoEncontradoException : DomainException
{
    public const string CodigoError = "PROGRAMA_NO_ENCONTRADO";

    public ProgramaNoEncontradoException(IReadOnlyCollection<Guid> programasFaltantes)
        : base(
            CodigoError,
            400,
            $"Los siguientes identificadores de programa no existen o no están disponibles en MS-PRG: {string.Join(", ", programasFaltantes)}.")
    {
        ProgramasFaltantes = programasFaltantes?.ToArray().AsReadOnly()
            ?? Array.AsReadOnly(Array.Empty<Guid>());
    }

    public IReadOnlyCollection<Guid> ProgramasFaltantes { get; }
}

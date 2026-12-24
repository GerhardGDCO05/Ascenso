using Ascenso.Programas.Domain.Enums;

namespace Ascenso.Programas.Domain.Excepciones;

public sealed class ProgramaBecaInactivoException : DomainException
{
    public const string CodigoError = "PROGRAMA_BECA_INACTIVO";

    public ProgramaBecaInactivoException(Guid programaBecaId, EstadoProgramaBeca estadoActual)
        : base(
            CodigoError,
            404,
            $"El programa de becas '{programaBecaId}' se encuentra en estado '{estadoActual.ACodigo()}' y no está operativo para consultas internas.")
    {
        ProgramaBecaId = programaBecaId;
        EstadoActual = estadoActual;
    }

    public Guid ProgramaBecaId { get; }

    public EstadoProgramaBeca EstadoActual { get; }
}

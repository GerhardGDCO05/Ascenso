namespace Ascenso.Becas.Application.Excepciones;

/// <summary>
/// MS-PRG rechazó la consulta de política de pausa con una causa conocida.
/// El código se conserva para que el consumidor pueda distinguir programa
/// inexistente, programa inactivo y política/periodo no disponible.
/// </summary>
public sealed class PoliticaPausaNoDisponibleException : AplicacionException
{
    public PoliticaPausaNoDisponibleException(Guid programaBecaId, string codigo,
        string detalle)
        : base(codigo, 422, detalle)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(detalle);
        ProgramaBecaId = programaBecaId;
        CausaProveedor = codigo;
    }

    public Guid ProgramaBecaId { get; }

    public string CausaProveedor { get; }
}

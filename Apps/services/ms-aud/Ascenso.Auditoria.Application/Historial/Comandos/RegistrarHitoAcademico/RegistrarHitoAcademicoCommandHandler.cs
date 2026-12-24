using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;

namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoAcademico;

/// <summary>
/// Agrega a la línea de tiempo del becario los hitos de seguimiento académico de MS-BEC.
/// Correlaciona por <c>becaId</c> con el último hecho de la beca y reutiliza el registro
/// idempotente por <c>eventId</c> del historial.
/// </summary>
public sealed class RegistrarHitoAcademicoCommandHandler
{
    private readonly IContextoBecaHistorial _contexto;
    private readonly RegistrarHechoHistorialCommandHandler _registrar;

    public RegistrarHitoAcademicoCommandHandler(
        IContextoBecaHistorial contexto,
        RegistrarHechoHistorialCommandHandler registrar)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _registrar = registrar ?? throw new ArgumentNullException(nameof(registrar));
    }

    /// <returns><c>true</c> si se agregó el hito; <c>false</c> si era un duplicado.</returns>
    /// <exception cref="ContextoBecaNoDisponibleException">La beca aún no tiene hechos.</exception>
    public async Task<bool> HandleAsync(RegistrarHitoAcademicoCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.BecaId == Guid.Empty)
        {
            throw new HechoHistorialInvalidoException("becaId", "es obligatorio");
        }

        if (command.EntidadReferenciaId == Guid.Empty)
        {
            throw new HechoHistorialInvalidoException("entidadReferenciaId", "es obligatorio");
        }

        var beca = await _contexto.ObtenerAsync(command.BecaId, cancellationToken)
            ?? throw new ContextoBecaNoDisponibleException(command.BecaId);

        return await _registrar.HandleAsync(
            new RegistrarHechoHistorialCommand(
                command.EventoOrigenId,
                command.CorrelacionId,
                command.FechaHecho,
                command.EventoOrigenId,
                beca.PostulanteEstudianteId,
                beca.CadenaBecaId,
                command.BecaId,
                beca.ProgramaBecaId,
                command.PeriodoAcademicoId is { } periodo && periodo != Guid.Empty ? periodo : beca.PeriodoAcademicoId,
                command.TipoEntidad,
                command.EntidadReferenciaId,
                command.EstadoAnterior,
                command.EstadoNuevo,
                HitosPausaBeca.AutorSistemaMsBec,
                command.MotivoJustificado,
                false,
                null,
                false),
            cancellationToken);
    }
}

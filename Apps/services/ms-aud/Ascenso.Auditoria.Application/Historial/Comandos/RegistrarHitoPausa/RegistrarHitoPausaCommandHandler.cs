using Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHechoHistorial;
using Ascenso.Auditoria.Application.Historial.Puertos;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Historial.ObjetosValor;

namespace Ascenso.Auditoria.Application.Historial.Comandos.RegistrarHitoPausa;

/// <summary>
/// Agrega el hito de pausa a la línea de tiempo del becario (RF-27 en MS-AUD). Correlaciona
/// por <c>becaId</c> con el último hecho de la beca y reutiliza el registro idempotente por
/// <c>eventId</c> del historial.
/// </summary>
public sealed class RegistrarHitoPausaCommandHandler
{
    private readonly IContextoBecaHistorial _contexto;
    private readonly RegistrarHechoHistorialCommandHandler _registrar;

    public RegistrarHitoPausaCommandHandler(
        IContextoBecaHistorial contexto,
        RegistrarHechoHistorialCommandHandler registrar)
    {
        _contexto = contexto ?? throw new ArgumentNullException(nameof(contexto));
        _registrar = registrar ?? throw new ArgumentNullException(nameof(registrar));
    }

    /// <returns><c>true</c> si se agregó el hito; <c>false</c> si era un duplicado.</returns>
    /// <exception cref="ContextoBecaNoDisponibleException">La beca aún no tiene hechos.</exception>
    public async Task<bool> HandleAsync(RegistrarHitoPausaCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.BecaId == Guid.Empty)
        {
            throw new HechoHistorialInvalidoException("becaId", "es obligatorio");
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
                beca.PeriodoAcademicoId,
                HitosPausaBeca.TipoEntidad,
                command.PausaId,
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

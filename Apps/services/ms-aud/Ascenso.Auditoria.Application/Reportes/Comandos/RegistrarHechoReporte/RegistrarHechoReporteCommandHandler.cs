using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;

namespace Ascenso.Auditoria.Application.Reportes.Comandos.RegistrarHechoReporte;

/// <summary>
/// Agrega el hecho a la proyección de reportería, una sola vez por <c>eventId</c>.
/// </summary>
public sealed class RegistrarHechoReporteCommandHandler
{
    private readonly IHechoReporteRepository _repositorio;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RegistrarHechoReporteCommandHandler(
        IHechoReporteRepository repositorio,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <returns><c>true</c> si se agregó; <c>false</c> si era un duplicado.</returns>
    public async Task<bool> HandleAsync(RegistrarHechoReporteCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var hecho = HechoReporteInstitucional.Registrar(
            command.EventoOrigenId,
            command.CorrelacionId,
            command.MicroservicioOrigen,
            command.TipoHecho,
            command.FechaHecho,
            command.ProgramaBecaId,
            command.PeriodoAcademicoId,
            command.UniversidadAliadaId,
            command.CarreraId,
            command.PostulanteEstudianteId,
            command.BecaId,
            command.Monto,
            command.Moneda,
            _timeProvider.GetUtcNow(),
            command.DonanteId,
            command.RangoIngresoFamiliar,
            command.PromedioAcademico);

        var registrado = false;
        await _unitOfWork.EjecutarEnTransaccionAsync(
            async token =>
            {
                if (await _repositorio.ExistePorEventoOrigenAsync(hecho.EventoOrigenId, token))
                {
                    return;
                }

                await _repositorio.AgregarAsync(hecho, token);
                registrado = true;
            },
            cancellationToken);

        return registrado;
    }
}

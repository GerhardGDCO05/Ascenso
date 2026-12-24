using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Calendario.Servicios;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.EliminarPeriodoAcademico;

public sealed class EliminarPeriodoAcademicoCommandHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;
    private readonly IVerificadorUsoPeriodoAcademico _verificadorUso;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly TimeProvider _timeProvider;

    public EliminarPeriodoAcademicoCommandHandler(
        IPeriodoAcademicoRepository periodoRepository,
        IVerificadorUsoPeriodoAcademico verificadorUso,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFallos,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        ArgumentNullException.ThrowIfNull(verificadorUso);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _periodoRepository = periodoRepository;
        _verificadorUso = verificadorUso;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorAuditoria = publicadorAuditoria;
        _registradorFallos = registradorFallos;
        _timeProvider = timeProvider;
    }

    public async Task EjecutarAsync(
        EliminarPeriodoAcademicoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        if (command.PeriodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del periodo académico es obligatorio.", nameof(command));
        }

        var periodo = await _periodoRepository.ObtenerPorIdAsync(command.PeriodoAcademicoId, ct)
            ?? throw new PeriodoAcademicoNoEncontradoException();

        if (command.VersionEsperada.HasValue && command.VersionEsperada.Value != periodo.Version)
        {
            throw new ExcepcionConflictoConcurrencia(
                $"El periodo académico '{periodo.Codigo}' fue modificado por otro usuario (versión actual: {periodo.Version}, esperada: {command.VersionEsperada.Value}).");
        }

        periodo.AsegurarEliminable();

        var tieneRegistros = await _verificadorUso.TieneRegistrosAsociadosAsync(periodo.Id, ct);
        if (tieneRegistros)
        {
            throw new PeriodoEnUsoException(
                $"No se puede eliminar el periodo académico '{periodo.Codigo}' porque posee registros asociados en el ecosistema.");
        }

        var codigo = periodo.Codigo;
        var periodoId = periodo.Id;

        _periodoRepository.Eliminar(periodo);
        await _unitOfWork.GuardarCambiosAsync(ct);

        await CalendarioAplicacionHelper.PublicarEliminadoPostCommitAsync(
            periodoId,
            codigo,
            actorId,
            _timeProvider.GetUtcNow(),
            _publicadorAuditoria,
            _registradorFallos,
            ct);
    }
}

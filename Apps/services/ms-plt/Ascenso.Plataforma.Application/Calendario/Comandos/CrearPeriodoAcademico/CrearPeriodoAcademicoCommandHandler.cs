using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Application.Calendario.Servicios;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.CrearPeriodoAcademico;

public sealed class CrearPeriodoAcademicoCommandHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<CrearPeriodoAcademicoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public CrearPeriodoAcademicoCommandHandler(
        IPeriodoAcademicoRepository periodoRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<CrearPeriodoAcademicoCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(periodoRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _periodoRepository = periodoRepository;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorAuditoria = publicadorAuditoria;
        _publicadorEventos = publicadorEventos;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<PeriodoAcademicoDto> EjecutarAsync(
        CrearPeriodoAcademicoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        if (command.FechaInicio >= command.FechaFin)
        {
            throw new RangoFechasPeriodoInvalidoException();
        }

        var codigoNormalizado = PeriodoAcademico.NormalizarCodigo(command.Codigo);

        if (await _periodoRepository.ExisteCodigoAsync(codigoNormalizado, excluirId: null, ct))
        {
            throw new CodigoPeriodoDuplicadoException(
                $"Ya existe un periodo académico registrado con el código '{codigoNormalizado}'.");
        }

        if (await _periodoRepository.ExisteOrdenSecuenciaAsync(command.OrdenSecuencia, excluirId: null, ct))
        {
            throw new OrdenSecuenciaPeriodoDuplicadoException(
                $"Ya existe un periodo académico registrado con el orden de secuencia {command.OrdenSecuencia}.");
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var periodo = PeriodoAcademico.Crear(
            UuidV7.Nuevo(ahoraUtc),
            codigoNormalizado,
            command.Nombre,
            command.OrdenSecuencia,
            command.FechaInicio,
            command.FechaFin,
            ahoraUtc,
            actorId);

        await _periodoRepository.AgregarAsync(periodo, ct);
        await _unitOfWork.GuardarCambiosAsync(ct);

        var eventoCreado = periodo.EventosDominio
            .OfType<PeriodoAcademicoCreadoEvento>()
            .Single();

        await CalendarioAplicacionHelper.PublicarCreadoPostCommitAsync(
            eventoCreado,
            _publicadorAuditoria,
            _publicadorEventos,
            _registradorFallos,
            ct);

        return PeriodoAcademicoMapeador.ADto(periodo);
    }
}

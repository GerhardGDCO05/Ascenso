using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Application.Calendario.Servicios;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActualizarPeriodoAcademico;

public sealed class ActualizarPeriodoAcademicoCommandHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<ActualizarPeriodoAcademicoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ActualizarPeriodoAcademicoCommandHandler(
        IPeriodoAcademicoRepository periodoRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<ActualizarPeriodoAcademicoCommand> validator,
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
        ActualizarPeriodoAcademicoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var periodo = await _periodoRepository.ObtenerPorIdAsync(command.PeriodoAcademicoId, ct)
            ?? throw new PeriodoAcademicoNoEncontradoException(
                $"El periodo académico '{command.PeriodoAcademicoId}' no existe.");

        // Prioridad de negocio: un periodo FINALIZADO es siempre inmutable (409 PERIODO_INMUTABLE).
        if (periodo.Estado == EstadoPeriodo.Finalizado)
        {
            throw new PeriodoInmutableException(
                $"El periodo académico '{periodo.Codigo}' se encuentra en estado FINALIZADO y no puede modificarse.");
        }

        if (periodo.Version != command.Version)
        {
            throw new ExcepcionConflictoConcurrencia(
                $"El periodo académico '{periodo.Codigo}' fue modificado por otro usuario (versión actual: {periodo.Version}, esperada: {command.Version}).");
        }

        var eraProgramado = periodo.Estado == EstadoPeriodo.Programado;
        if (eraProgramado)
        {
            if (command.OrdenSecuencia < 1)
            {
                throw new ArgumentException(
                    "El orden de secuencia del periodo académico debe ser un entero positivo mayor o igual a 1.",
                    nameof(command));
            }

            if (command.FechaInicio >= command.FechaFin)
            {
                throw new RangoFechasPeriodoInvalidoException();
            }

            var codigoNormalizado = PeriodoAcademico.NormalizarCodigo(command.Codigo);

            if (!string.Equals(codigoNormalizado, periodo.Codigo, StringComparison.Ordinal)
                && await _periodoRepository.ExisteCodigoAsync(codigoNormalizado, periodo.Id, ct))
            {
                throw new CodigoPeriodoDuplicadoException(
                    $"Ya existe otro periodo académico registrado con el código '{codigoNormalizado}'.");
            }

            if (command.OrdenSecuencia != periodo.OrdenSecuencia
                && await _periodoRepository.ExisteOrdenSecuenciaAsync(command.OrdenSecuencia, periodo.Id, ct))
            {
                throw new OrdenSecuenciaPeriodoDuplicadoException(
                    $"Ya existe otro periodo académico registrado con el orden de secuencia {command.OrdenSecuencia}.");
            }
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        periodo.Actualizar(
            command.Codigo,
            command.Nombre,
            command.OrdenSecuencia,
            command.FechaInicio,
            command.FechaFin,
            command.Motivo,
            ahoraUtc,
            actorId);

        await _unitOfWork.GuardarCambiosAsync(ct);

        var eventoActualizado = periodo.EventosDominio
            .OfType<PeriodoAcademicoActualizadoEvento>()
            .Last();

        await CalendarioAplicacionHelper.PublicarActualizadoPostCommitAsync(
            eventoActualizado,
            _publicadorAuditoria,
            _publicadorEventos,
            _registradorFallos,
            ct);

        return PeriodoAcademicoMapeador.ADto(periodo);
    }
}

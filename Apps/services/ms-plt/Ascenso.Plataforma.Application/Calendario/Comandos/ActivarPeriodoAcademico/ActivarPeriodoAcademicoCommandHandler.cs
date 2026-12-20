using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Calendario.DTOs;
using Ascenso.Plataforma.Application.Calendario.Servicios;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Calendario.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Calendario.Comandos.ActivarPeriodoAcademico;

public sealed class ActivarPeriodoAcademicoCommandHandler
{
    private readonly IPeriodoAcademicoRepository _periodoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<ActivarPeriodoAcademicoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ActivarPeriodoAcademicoCommandHandler(
        IPeriodoAcademicoRepository periodoRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<ActivarPeriodoAcademicoCommand> validator,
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

    public async Task<ResultadoActivacionPeriodoDto> EjecutarAsync(
        ActivarPeriodoAcademicoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();

        if (!command.ConfirmacionExplicita)
        {
            throw new ConfirmacionActivacionPeriodoRequeridaException();
        }

        await _validator.ValidateAndThrowAsync(command, ct);

        PeriodoAcademico? periodoActivado = null;
        PeriodoAcademico? periodoFinalizado = null;
        var ahoraUtc = _timeProvider.GetUtcNow();

        // Estrategia C7: una única transacción ACID con dos flushes secuenciales para evitar
        // que EF Core reordene los UPDATE por Id y colisione con ux_periodos_academicos_unico_actual.
        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            var objetivo = await _periodoRepository.ObtenerPorIdAsync(command.PeriodoAcademicoId, token)
                ?? throw new PeriodoAcademicoNoEncontradoException(
                    $"El periodo académico '{command.PeriodoAcademicoId}' no existe.");

            var todos = await _periodoRepository.ListarAsync(estado: null, token);

            // Prioridad de negocio: validar transición y secuencia estricta antes de concurrencia.
            var vigenteSaliente = PoliticaActivacionCalendario.ValidarActivacionSecuencial(objetivo, todos);

            PeriodoAcademico? salienteRastreado = null;
            if (vigenteSaliente is not null)
            {
                salienteRastreado = await _periodoRepository.ObtenerPorIdAsync(vigenteSaliente.Id, token)
                    ?? throw new ExcepcionConflictoConcurrencia(
                        "El periodo académico vigente cambió durante la operación.");

                if (!command.VersionSaliente.HasValue || salienteRastreado.Version != command.VersionSaliente.Value)
                {
                    throw new ExcepcionConflictoConcurrencia(
                        $"El periodo académico vigente '{salienteRastreado.Codigo}' fue modificado por otro usuario (versión actual: {salienteRastreado.Version}, esperada: {command.VersionSaliente?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "ninguna"}).");
                }
            }
            else if (command.VersionSaliente.HasValue)
            {
                throw new ExcepcionConflictoConcurrencia(
                    "El estado del periodo vigente cambió: ya no existe un periodo vigente que coincida con la versión saliente indicada.");
            }

            if (objetivo.Version != command.VersionEntrante)
            {
                throw new ExcepcionConflictoConcurrencia(
                    $"El periodo académico '{objetivo.Codigo}' fue modificado por otro usuario (versión actual: {objetivo.Version}, esperada: {command.VersionEntrante}).");
            }

            if (salienteRastreado is not null)
            {
                salienteRastreado.MarcarComoFinalizado(ahoraUtc, actorId);
                await _unitOfWork.GuardarCambiosAsync(token);
                periodoFinalizado = salienteRastreado;
            }

            objetivo.MarcarComoVigente(
                ahoraUtc,
                actorId,
                periodoFinalizado?.Id,
                periodoFinalizado?.Codigo);
            await _unitOfWork.GuardarCambiosAsync(token);
            periodoActivado = objetivo;
        }, ct);

        var activado = periodoActivado!;
        var evento = activado.EventosDominio
            .OfType<PeriodoAcademicoActivadoEvento>()
            .Last();

        await CalendarioAplicacionHelper.PublicarActivadoPostCommitAsync(
            evento,
            _publicadorAuditoria,
            _publicadorEventos,
            _registradorFallos,
            ct);

        return new ResultadoActivacionPeriodoDto(
            PeriodoAcademicoMapeador.ADto(activado),
            periodoFinalizado is null ? null : PeriodoAcademicoMapeador.ADto(periodoFinalizado));
    }
}

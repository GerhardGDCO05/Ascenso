using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Servicios;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.DesactivarUsuarioInterno;

public sealed class DesactivarUsuarioInternoCommandHandler
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly ISincronizadorUsuariosKeycloak _sincronizadorKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IValidator<DesactivarUsuarioInternoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public DesactivarUsuarioInternoCommandHandler(
        IUsuarioRepository usuarioRepository,
        ISincronizadorUsuariosKeycloak sincronizadorKeycloak,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IValidator<DesactivarUsuarioInternoCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(usuarioRepository);
        ArgumentNullException.ThrowIfNull(sincronizadorKeycloak);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFalloAuditoria);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _usuarioRepository = usuarioRepository;
        _sincronizadorKeycloak = sincronizadorKeycloak;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorAuditoria = publicadorAuditoria;
        _publicadorEventos = publicadorEventos;
        _registradorFalloAuditoria = registradorFalloAuditoria;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<UsuarioInternoDto> EjecutarAsync(
        DesactivarUsuarioInternoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var usuario = await _usuarioRepository.ObtenerPorIdAsync(command.UsuarioId, ct)
            ?? throw new UsuarioNoEncontradoException(command.UsuarioId);

        if (command.VersionEsperada.HasValue && command.VersionEsperada.Value != usuario.Version)
        {
            throw new ExcepcionConflictoConcurrencia(
                $"El usuario '{usuario.EmailLogin}' fue modificado por otro administrador (versión actual: {usuario.Version}, esperada: {command.VersionEsperada.Value}).");
        }

        if (usuario.EsMismoActor(actorId, _usuarioActual.SujetoIdentidad))
        {
            throw new AutoDesactivacionNoPermitidaException();
        }

        if (usuario.Estado == EstadoUsuario.Activo
            && usuario.PoseeRol(CatalogoRbacSistema.RolDireccion)
            && await _usuarioRepository.ContarActivosConRolAsync(CatalogoRbacSistema.RolDireccion, usuario.Id, ct) == 0)
        {
            throw new UltimoDireccionActivoException();
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var eventoDesactivado = usuario.Desactivar(
            actorId,
            command.Motivo,
            ahoraUtc,
            _usuarioActual.SujetoIdentidad);

        await _sincronizadorKeycloak.DesactivarUsuarioAsync(
            usuario.KeycloakSubjectId,
            usuario.EmailLogin,
            ct);

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch
        {
            try
            {
                await _sincronizadorKeycloak.ActivarUsuarioAsync(
                    usuario.KeycloakSubjectId,
                    usuario.EmailLogin,
                    CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_DESACTIVACION_USUARIO",
                    usuario.Id,
                    compensacionEx);
            }

            throw;
        }

        await IdentidadAplicacionHelper.PublicarAuditoriaBestEffortAsync(
            _publicadorAuditoria,
            _registradorFalloAuditoria,
            eventoDesactivado.EventId,
            eventoDesactivado.CorrelationId,
            eventoDesactivado.VersionAgregado,
            IdentidadAplicacionHelper.AccionAuditoriaDesactivado,
            usuario.Id,
            actorId,
            new
            {
                email = usuario.EmailLogin,
                motivo = usuario.MotivoDesactivacion
            },
            ahoraUtc,
            ct,
            usuario.MotivoDesactivacion);

        await IdentidadAplicacionHelper.PublicarIntegracionBestEffortAsync(
            token => _publicadorEventos.PublicarUsuarioInternoDesactivadoAsync(eventoDesactivado, token),
            _registradorFalloAuditoria,
            nameof(UsuarioInternoDesactivadoEvento),
            usuario.Id,
            ct);

        return UsuarioInternoMapeador.MapearDetalle(usuario);
    }
}

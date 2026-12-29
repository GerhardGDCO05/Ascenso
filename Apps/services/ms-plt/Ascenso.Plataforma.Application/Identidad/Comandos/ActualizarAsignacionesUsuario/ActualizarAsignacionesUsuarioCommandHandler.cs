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

namespace Ascenso.Plataforma.Application.Identidad.Comandos.ActualizarAsignacionesUsuario;

public sealed class ActualizarAsignacionesUsuarioCommandHandler
{
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly IRolRepository _rolRepository;
    private readonly IPermisoRepository _permisoRepository;
    private readonly IValidadorProgramasClient _validadorProgramas;
    private readonly ISincronizadorUsuariosKeycloak _sincronizadorKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IValidator<ActualizarAsignacionesUsuarioCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ActualizarAsignacionesUsuarioCommandHandler(
        IUsuarioRepository usuarioRepository,
        IRolRepository rolRepository,
        IPermisoRepository permisoRepository,
        IValidadorProgramasClient validadorProgramas,
        ISincronizadorUsuariosKeycloak sincronizadorKeycloak,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IValidator<ActualizarAsignacionesUsuarioCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(usuarioRepository);
        ArgumentNullException.ThrowIfNull(rolRepository);
        ArgumentNullException.ThrowIfNull(permisoRepository);
        ArgumentNullException.ThrowIfNull(validadorProgramas);
        ArgumentNullException.ThrowIfNull(sincronizadorKeycloak);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFalloAuditoria);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _usuarioRepository = usuarioRepository;
        _rolRepository = rolRepository;
        _permisoRepository = permisoRepository;
        _validadorProgramas = validadorProgramas;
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
        ActualizarAsignacionesUsuarioCommand command,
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

        var asignaciones = await IdentidadAplicacionHelper.ResolverYValidarAsignacionesAsync(
            _rolRepository,
            _validadorProgramas,
            command.Asignaciones,
            ct);

        var conservabaDireccion = usuario.PoseeRol(CatalogoRbacSistema.RolDireccion);
        var mantieneDireccion = asignaciones.Any(a =>
            string.Equals(a.Rol.Codigo, CatalogoRbacSistema.RolDireccion, StringComparison.Ordinal));

        if (conservabaDireccion
            && !mantieneDireccion
            && usuario.Estado == EstadoUsuario.Activo
            && await _usuarioRepository.ContarActivosConRolAsync(CatalogoRbacSistema.RolDireccion, usuario.Id, ct) == 0)
        {
            throw new UltimoDireccionActivoException();
        }

        var snapshotAnterior = new SolicitudActualizacionUsuarioKeycloak(
            usuario.KeycloakSubjectId,
            usuario.EmailLogin,
            usuario.Requiere2FA,
            usuario.ObtenerRolesCodigos(),
            usuario.ObtenerProgramasAsignados(),
            RequiereRevocacionSesiones: false);

        var codigosSensibles = await _permisoRepository.ListarCodigosSensiblesAsync(ct);
        var ahoraUtc = _timeProvider.GetUtcNow();

        var eventoActualizado = usuario.ActualizarAsignaciones(
            command.Solicitar2FA,
            asignaciones,
            codigosSensibles,
            actorId,
            ahoraUtc);

        await _sincronizadorKeycloak.ActualizarUsuarioAsync(
            new SolicitudActualizacionUsuarioKeycloak(
                usuario.KeycloakSubjectId,
                usuario.EmailLogin,
                usuario.Requiere2FA,
                eventoActualizado.RolesDespues,
                eventoActualizado.ProgramasDespues,
                eventoActualizado.RequiereRevocacionSesiones),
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
                await _sincronizadorKeycloak.ActualizarUsuarioAsync(snapshotAnterior, CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_ASIGNACIONES_USUARIO",
                    usuario.Id,
                    compensacionEx);
            }

            throw;
        }

        await IdentidadAplicacionHelper.PublicarAuditoriaBestEffortAsync(
            _publicadorAuditoria,
            _registradorFalloAuditoria,
            eventoActualizado.EventId,
            eventoActualizado.CorrelationId,
            eventoActualizado.VersionAgregado,
            IdentidadAplicacionHelper.AccionAuditoriaRolesActualizados,
            usuario.Id,
            actorId,
            new
            {
                rolesAntes = eventoActualizado.RolesAntes,
                rolesDespues = eventoActualizado.RolesDespues,
                programasAntes = eventoActualizado.ProgramasAntes,
                programasDespues = eventoActualizado.ProgramasDespues,
                requiere2FA = eventoActualizado.Requiere2FA,
                requiereRevocacionSesiones = eventoActualizado.RequiereRevocacionSesiones
            },
            ahoraUtc,
            ct);

        await IdentidadAplicacionHelper.PublicarIntegracionBestEffortAsync(
            token => _publicadorEventos.PublicarUsuarioInternoRolesActualizadosAsync(eventoActualizado, token),
            _registradorFalloAuditoria,
            nameof(UsuarioInternoRolesActualizadosEvento),
            usuario.Id,
            ct);

        return UsuarioInternoMapeador.MapearDetalle(usuario);
    }
}

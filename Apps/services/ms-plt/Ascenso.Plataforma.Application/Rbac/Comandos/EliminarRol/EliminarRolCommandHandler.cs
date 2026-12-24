using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Rbac.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.EliminarRol;

public sealed class EliminarRolCommandHandler
{
    private readonly IRolRepository _rolRepository;
    private readonly ISincronizadorRolesKeycloak _sincronizadorKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventosPlataforma;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IValidator<EliminarRolCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public EliminarRolCommandHandler(
        IRolRepository rolRepository,
        ISincronizadorRolesKeycloak sincronizadorKeycloak,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventosPlataforma,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IValidator<EliminarRolCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(rolRepository);
        ArgumentNullException.ThrowIfNull(sincronizadorKeycloak);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(publicadorEventosPlataforma);
        ArgumentNullException.ThrowIfNull(registradorFalloAuditoria);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _rolRepository = rolRepository;
        _sincronizadorKeycloak = sincronizadorKeycloak;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorAuditoria = publicadorAuditoria;
        _publicadorEventosPlataforma = publicadorEventosPlataforma;
        _registradorFalloAuditoria = registradorFalloAuditoria;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task EjecutarAsync(EliminarRolCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var rol = await _rolRepository.ObtenerPorIdAsync(command.RolId, ct)
            ?? throw new RolNoEncontradoException(command.RolId);

        if (command.VersionEsperada.HasValue && command.VersionEsperada.Value != rol.Version)
        {
            throw new ExcepcionConflictoConcurrencia(
                $"El rol '{rol.Nombre}' fue modificado por otro administrador (versión actual: {rol.Version}, esperada: {command.VersionEsperada.Value}).");
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var eventoEliminado = rol.AsegurarEliminable(actorId, ahoraUtc);

        if (await _rolRepository.TieneUsuariosAsignadosAsync(rol.Id, ct))
        {
            throw new RolEnUsoException(
                $"No se puede eliminar el rol '{rol.Nombre}' porque tiene usuarios asignados.");
        }

        var snapshotEliminado = new SolicitudSincronizacionRolKeycloak(
            rol.Codigo,
            rol.Nombre,
            rol.Descripcion,
            rol.Exige2FA,
            eventoEliminado.PermisosAntes,
            RequiereRevocacionSesiones: false);

        await _sincronizadorKeycloak.EliminarRolAsync(rol.Codigo, ct);

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                _rolRepository.Eliminar(rol);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch
        {
            try
            {
                await _sincronizadorKeycloak.SincronizarRolAsync(snapshotEliminado, CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_ELIMINACION_ROL",
                    rol.Id,
                    compensacionEx);
            }

            throw;
        }

        await RbacAplicacionHelper.PublicarEventosPostCommitAsync(
            eventoEliminado,
            _publicadorAuditoria,
            _publicadorEventosPlataforma,
            _registradorFalloAuditoria,
            ct);
    }
}

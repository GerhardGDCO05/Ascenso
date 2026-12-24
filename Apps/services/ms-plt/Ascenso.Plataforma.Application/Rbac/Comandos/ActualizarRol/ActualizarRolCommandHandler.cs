using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Application.Rbac.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.ActualizarRol;

public sealed class ActualizarRolCommandHandler
{
    private readonly IRolRepository _rolRepository;
    private readonly IPermisoRepository _permisoRepository;
    private readonly ISincronizadorRolesKeycloak _sincronizadorKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventosPlataforma;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IValidator<ActualizarRolCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public ActualizarRolCommandHandler(
        IRolRepository rolRepository,
        IPermisoRepository permisoRepository,
        ISincronizadorRolesKeycloak sincronizadorKeycloak,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventosPlataforma,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IValidator<ActualizarRolCommand> validator,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(rolRepository);
        ArgumentNullException.ThrowIfNull(permisoRepository);
        ArgumentNullException.ThrowIfNull(sincronizadorKeycloak);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorAuditoria);
        ArgumentNullException.ThrowIfNull(publicadorEventosPlataforma);
        ArgumentNullException.ThrowIfNull(registradorFalloAuditoria);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _rolRepository = rolRepository;
        _permisoRepository = permisoRepository;
        _sincronizadorKeycloak = sincronizadorKeycloak;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorAuditoria = publicadorAuditoria;
        _publicadorEventosPlataforma = publicadorEventosPlataforma;
        _registradorFalloAuditoria = registradorFalloAuditoria;
        _validator = validator;
        _timeProvider = timeProvider;
    }

    public async Task<RolDto> EjecutarAsync(ActualizarRolCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var rol = await _rolRepository.ObtenerPorIdAsync(command.RolId, ct)
            ?? throw new RolNoEncontradoException(command.RolId);

        if (command.VersionEsperada.HasValue && command.VersionEsperada.Value != rol.Version)
        {
            throw new ExcepcionConflictoConcurrencia(
                $"El rol '{rol.Codigo}' fue modificado por otro administrador (versión actual: {rol.Version}, esperada: {command.VersionEsperada.Value}).");
        }

        var nombreLimpio = command.Nombre.Trim();
        var nombreNormalizado = Rol.NormalizarNombre(nombreLimpio);

        if (await _rolRepository.ExisteConNombreNormalizadoAsync(nombreNormalizado, rol.Id, ct))
        {
            throw new RolDuplicadoException($"Ya existe otro rol registrado con el nombre '{nombreLimpio}'.");
        }

        var snapshotAnterior = new SolicitudSincronizacionRolKeycloak(
            rol.Codigo,
            rol.Nombre,
            rol.Descripcion,
            rol.Exige2FA,
            rol.Permisos.Select(p => p.CodigoPermiso).OrderBy(c => c, StringComparer.Ordinal).ToArray(),
            RequiereRevocacionSesiones: false);

        var permisos = await RbacAplicacionHelper.ResolverPermisosCatalogoAsync(
            _permisoRepository,
            command.PermisosCodigos,
            ct);

        var codigosSensibles = await _permisoRepository.ListarCodigosSensiblesAsync(ct);
        var ahoraUtc = _timeProvider.GetUtcNow();

        var eventoActualizado = rol.Actualizar(
            nombreLimpio,
            command.Descripcion,
            command.Exige2FA,
            permisos,
            codigosSensibles,
            actorId,
            ahoraUtc);

        await _sincronizadorKeycloak.SincronizarRolAsync(
            new SolicitudSincronizacionRolKeycloak(
                rol.Codigo,
                rol.Nombre,
                rol.Descripcion,
                rol.Exige2FA,
                eventoActualizado.PermisosDespues,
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
                await _sincronizadorKeycloak.SincronizarRolAsync(snapshotAnterior, CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_ACTUALIZACION_ROL",
                    rol.Id,
                    compensacionEx);
            }

            throw;
        }

        await RbacAplicacionHelper.PublicarEventosPostCommitAsync(
            eventoActualizado,
            _publicadorAuditoria,
            _publicadorEventosPlataforma,
            _registradorFalloAuditoria,
            ct);

        return RbacMapeador.MapearRol(rol);
    }
}

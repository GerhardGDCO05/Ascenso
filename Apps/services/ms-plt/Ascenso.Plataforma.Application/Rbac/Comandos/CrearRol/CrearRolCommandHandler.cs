using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Rbac.DTOs;
using Ascenso.Plataforma.Application.Rbac.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Rbac.Comandos.CrearRol;

public sealed class CrearRolCommandHandler
{
    private readonly IRolRepository _rolRepository;
    private readonly IPermisoRepository _permisoRepository;
    private readonly ISincronizadorRolesKeycloak _sincronizadorKeycloak;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorAuditoria _publicadorAuditoria;
    private readonly IPublicadorEventosPlataforma _publicadorEventosPlataforma;
    private readonly IRegistradorFalloAuditoria _registradorFalloAuditoria;
    private readonly IValidator<CrearRolCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public CrearRolCommandHandler(
        IRolRepository rolRepository,
        IPermisoRepository permisoRepository,
        ISincronizadorRolesKeycloak sincronizadorKeycloak,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventosPlataforma,
        IRegistradorFalloAuditoria registradorFalloAuditoria,
        IValidator<CrearRolCommand> validator,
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

    public async Task<RolDto> EjecutarAsync(CrearRolCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var nombreLimpio = command.Nombre.Trim();
        var codigoNormalizado = Rol.NormalizarCodigo(
            string.IsNullOrWhiteSpace(command.Codigo) ? nombreLimpio : command.Codigo);
        var nombreNormalizado = Rol.NormalizarNombre(nombreLimpio);

        if (await _rolRepository.ExisteConCodigoAsync(codigoNormalizado, ct: ct))
        {
            throw new RolDuplicadoException($"Ya existe un rol registrado con el código '{codigoNormalizado}'.");
        }

        if (await _rolRepository.ExisteConNombreNormalizadoAsync(nombreNormalizado, ct: ct))
        {
            throw new RolDuplicadoException($"Ya existe un rol registrado con el nombre '{nombreLimpio}'.");
        }

        var permisos = await RbacAplicacionHelper.ResolverPermisosCatalogoAsync(
            _permisoRepository,
            command.PermisosCodigos,
            ct);

        var ahoraUtc = _timeProvider.GetUtcNow();
        var rol = Rol.CrearPersonalizado(
            UuidV7.Nuevo(ahoraUtc),
            codigoNormalizado,
            nombreLimpio,
            command.Descripcion,
            command.Exige2FA,
            permisos,
            actorId,
            ahoraUtc);

        var codigosPermisosOrdenados = rol.Permisos
            .Select(p => p.CodigoPermiso)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        await _sincronizadorKeycloak.SincronizarRolAsync(
            new SolicitudSincronizacionRolKeycloak(
                rol.Codigo,
                rol.Nombre,
                rol.Descripcion,
                rol.Exige2FA,
                codigosPermisosOrdenados,
                RequiereRevocacionSesiones: false),
            ct);

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                await _rolRepository.AgregarAsync(rol, token);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch
        {
            try
            {
                await _sincronizadorKeycloak.EliminarRolAsync(rol.Codigo, CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_CREACION_ROL",
                    rol.Id,
                    compensacionEx);
            }

            throw;
        }

        var eventoCreado = rol.EventosDominio
            .OfType<RolPermisosActualizadoEvento>()
            .Last();

        await RbacAplicacionHelper.PublicarEventosPostCommitAsync(
            eventoCreado,
            _publicadorAuditoria,
            _publicadorEventosPlataforma,
            _registradorFalloAuditoria,
            ct);

        return RbacMapeador.MapearRol(rol);
    }
}

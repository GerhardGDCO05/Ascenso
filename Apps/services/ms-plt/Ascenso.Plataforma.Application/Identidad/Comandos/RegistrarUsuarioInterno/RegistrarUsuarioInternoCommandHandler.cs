using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Application.Identidad.Servicios;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Identidad.Comandos.RegistrarUsuarioInterno;

public sealed class RegistrarUsuarioInternoCommandHandler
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
    private readonly IValidator<RegistrarUsuarioInternoCommand> _validator;
    private readonly TimeProvider _timeProvider;

    public RegistrarUsuarioInternoCommandHandler(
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
        IValidator<RegistrarUsuarioInternoCommand> validator,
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
        RegistrarUsuarioInternoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var actorId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        var emailNormalizado = Usuario.NormalizarEmail(command.Email);
        if (await _usuarioRepository.ExisteConEmailNormalizadoAsync(emailNormalizado, ct: ct))
        {
            throw new UsuarioDuplicadoException(
                $"Ya existe un usuario registrado con el correo '{command.Email.Trim().ToLowerInvariant()}'.");
        }

        var asignaciones = await IdentidadAplicacionHelper.ResolverYValidarAsignacionesAsync(
            _rolRepository,
            _validadorProgramas,
            command.Asignaciones,
            ct);

        var codigosSensibles = await _permisoRepository.ListarCodigosSensiblesAsync(ct);
        var ahoraUtc = _timeProvider.GetUtcNow();

        var persona = Persona.Crear(
            UuidV7.Nuevo(ahoraUtc),
            command.Nombres,
            command.Apellidos,
            command.Email,
            command.TipoDocumento,
            command.NumeroDocumento,
            command.Telefono,
            ahoraUtc,
            actorId);

        var usuario = Usuario.RegistrarInterno(
            UuidV7.Nuevo(ahoraUtc),
            persona,
            command.TipoUsuario,
            command.Solicitar2FA,
            asignaciones,
            codigosSensibles,
            actorId,
            ahoraUtc);

        var resultadoKeycloak = await _sincronizadorKeycloak.CrearUsuarioAsync(
            new SolicitudCreacionUsuarioKeycloak(
                usuario.Id,
                usuario.EmailLogin,
                persona.Nombres,
                persona.Apellidos,
                usuario.Requiere2FA,
                usuario.ObtenerRolesCodigos(),
                usuario.ObtenerProgramasAsignados()),
            ct);

        if (resultadoKeycloak is not null && !string.IsNullOrWhiteSpace(resultadoKeycloak.KeycloakSubjectId))
        {
            usuario.VincularKeycloakSubject(resultadoKeycloak.KeycloakSubjectId);
        }

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                await _usuarioRepository.AgregarAsync(usuario, token);
                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch
        {
            try
            {
                await _sincronizadorKeycloak.DesactivarUsuarioAsync(
                    resultadoKeycloak?.KeycloakSubjectId,
                    usuario.EmailLogin,
                    CancellationToken.None);
            }
            catch (Exception compensacionEx)
            {
                _registradorFalloAuditoria.RegistrarErrorPublicacion(
                    "COMPENSACION_CREACION_USUARIO",
                    usuario.Id,
                    compensacionEx);
            }

            throw;
        }

        var eventoCreado = usuario.EventosDominio
            .OfType<UsuarioInternoCreadoEvento>()
            .Last();

        await IdentidadAplicacionHelper.PublicarAuditoriaBestEffortAsync(
            _publicadorAuditoria,
            _registradorFalloAuditoria,
            eventoCreado.EventId,
            eventoCreado.CorrelationId,
            1,
            IdentidadAplicacionHelper.AccionAuditoriaCreado,
            usuario.Id,
            actorId,
            new
            {
                email = usuario.EmailLogin,
                requiere2FA = usuario.Requiere2FA,
                roles = eventoCreado.RolesCodigos,
                programas = eventoCreado.ProgramaIds
            },
            ahoraUtc,
            ct);

        await IdentidadAplicacionHelper.PublicarIntegracionBestEffortAsync(
            token => _publicadorEventos.PublicarUsuarioInternoCreadoAsync(eventoCreado, token),
            _registradorFalloAuditoria,
            nameof(UsuarioInternoCreadoEvento),
            usuario.Id,
            ct);

        return UsuarioInternoMapeador.MapearDetalle(usuario);
    }
}

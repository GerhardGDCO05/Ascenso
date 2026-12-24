using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Servicios;
using Ascenso.Plataforma.Domain.Rbac.Agregados;
using Ascenso.Plataforma.Domain.Rbac.Servicios;

namespace Ascenso.Plataforma.Domain.Identidad.Agregados;

/// <summary>
/// Especifica un rol a asignar junto con los identificadores de programa cuando aplica alcance acotado.
/// </summary>
public sealed record SolicitudAsignacionRol(Rol Rol, IReadOnlyCollection<Guid>? ProgramaIds = null);

/// <summary>
/// Agregado raíz que administra la cuenta de un usuario interno o enlace institucional,
/// su vínculo con Keycloak, su requisito de 2FA y sus asignaciones de rol/alcance (RF-37).
/// </summary>
public sealed class Usuario : AggregateRoot
{
    public const int LongitudMaximaEmail = 200;
    public const int LongitudMaximaKeycloakSubject = 100;
    public const int LongitudMaximaMotivoDesactivacion = 300;

    private readonly List<AsignacionRol> _asignaciones = [];

    private Usuario()
    {
    }

    private Usuario(
        Guid id,
        Persona persona,
        TipoUsuario tipoUsuario,
        string emailLogin,
        string emailNormalizado,
        bool requiere2FA,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
        : base(id, fechaCreacionUtc, usuarioCreacionId)
    {
        Persona = persona;
        PersonaId = persona.Id;
        TipoUsuario = tipoUsuario;
        EmailLogin = emailLogin;
        EmailNormalizado = emailNormalizado;
        Estado = EstadoUsuario.PendienteActivacion;
        Requiere2FA = requiere2FA;
    }

    public Guid PersonaId { get; private set; }

    public Persona Persona { get; private set; } = null!;

    public TipoUsuario TipoUsuario { get; private set; }

    public string EmailLogin { get; private set; } = string.Empty;

    public string EmailNormalizado { get; private set; } = string.Empty;

    public string? KeycloakSubjectId { get; private set; }

    public EstadoUsuario Estado { get; private set; }

    public bool Requiere2FA { get; private set; }

    public DateTimeOffset? UltimoAcceso { get; private set; }

    public DateTimeOffset? FechaDesactivacionUtc { get; private set; }

    public string? MotivoDesactivacion { get; private set; }

    public IReadOnlyCollection<AsignacionRol> Asignaciones => _asignaciones.AsReadOnly();

    public static Usuario RegistrarInterno(
        Guid usuarioId,
        Persona persona,
        TipoUsuario tipoUsuario,
        bool solicitar2FA,
        IReadOnlyCollection<SolicitudAsignacionRol> asignacionesSolicitadas,
        IReadOnlyCollection<string> codigosPermisosSensibles,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(persona);
        ArgumentNullException.ThrowIfNull(codigosPermisosSensibles);

        var asignacionesValidadas = ValidarAsignaciones(asignacionesSolicitadas);
        var requiere2FA = CalcularRequisito2FA(solicitar2FA, asignacionesValidadas, codigosPermisosSensibles);
        var emailLogin = persona.Email;
        var emailNormalizado = NormalizarEmail(emailLogin);

        var usuario = new Usuario(
            usuarioId,
            persona,
            tipoUsuario,
            emailLogin,
            emailNormalizado,
            requiere2FA,
            ahoraUtc,
            actorId);

        foreach (var asignacion in CrearEntidadesAsignacion(usuario.Id, asignacionesValidadas, ahoraUtc))
        {
            usuario._asignaciones.Add(asignacion);
        }

        usuario.RegistrarEventoDominio(new UsuarioInternoCreadoEvento(
            usuario.Id,
            persona.Id,
            usuario.EmailLogin,
            persona.Nombres,
            persona.Apellidos,
            usuario.TipoUsuario,
            usuario.Estado,
            usuario.Requiere2FA,
            usuario.ObtenerRolesCodigos(),
            usuario.ObtenerProgramasAsignados(),
            actorId,
            ahoraUtc));

        return usuario;
    }

    public void VincularKeycloakSubject(string keycloakSubjectId)
    {
        if (string.IsNullOrWhiteSpace(keycloakSubjectId))
        {
            throw new ArgumentException("El identificador de sujeto en Keycloak es obligatorio.", nameof(keycloakSubjectId));
        }

        var limpio = keycloakSubjectId.Trim();
        if (limpio.Length > LongitudMaximaKeycloakSubject)
        {
            throw new ArgumentException(
                $"El identificador de sujeto en Keycloak no puede exceder {LongitudMaximaKeycloakSubject} caracteres.",
                nameof(keycloakSubjectId));
        }

        KeycloakSubjectId = limpio;
    }

    public UsuarioInternoRolesActualizadosEvento ActualizarAsignaciones(
        bool solicitar2FA,
        IReadOnlyCollection<SolicitudAsignacionRol> nuevasAsignacionesSolicitadas,
        IReadOnlyCollection<string> codigosPermisosSensibles,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(codigosPermisosSensibles);

        if (Estado == EstadoUsuario.Inactivo)
        {
            throw new TransicionEstadoUsuarioInvalidaException(
                "No es posible modificar los roles o alcance de una cuenta inactiva.");
        }

        var asignacionesValidadas = ValidarAsignaciones(nuevasAsignacionesSolicitadas);
        var nuevoRequiere2FA = CalcularRequisito2FA(solicitar2FA, asignacionesValidadas, codigosPermisosSensibles);

        var rolesAntes = ObtenerRolesCodigos();
        var programasAntes = ObtenerProgramasAsignados();
        var paresAntes = _asignaciones
            .Select(a => (a.CodigoRol, a.ProgramaBecaId))
            .ToHashSet();

        var nuevasEntidades = CrearEntidadesAsignacion(Id, asignacionesValidadas, ahoraUtc);
        var paresDespues = nuevasEntidades
            .Select(a => (a.CodigoRol, a.ProgramaBecaId))
            .ToHashSet();

        _asignaciones.RemoveAll(actual => !paresDespues.Contains((actual.CodigoRol, actual.ProgramaBecaId)));

        var clavesConservadas = _asignaciones
            .Select(a => (a.RolId, a.Alcance, a.ProgramaBecaId))
            .ToHashSet();

        foreach (var nueva in nuevasEntidades)
        {
            if (clavesConservadas.Add((nueva.RolId, nueva.Alcance, nueva.ProgramaBecaId)))
            {
                _asignaciones.Add(nueva);
            }
        }

        _asignaciones.Sort((a, b) =>
        {
            var cmpRol = string.CompareOrdinal(a.CodigoRol, b.CodigoRol);
            return cmpRol != 0 ? cmpRol : Nullable.Compare(a.ProgramaBecaId, b.ProgramaBecaId);
        });

        var rolesDespues = ObtenerRolesCodigos();
        var programasDespues = ObtenerProgramasAsignados();
        var requiereRevocacionSesiones = nuevoRequiere2FA != Requiere2FA
            || paresAntes.Any(par => !paresDespues.Contains(par));

        Requiere2FA = nuevoRequiere2FA;
        ActualizarAuditoria(actorId, ahoraUtc);

        var evento = new UsuarioInternoRolesActualizadosEvento(
            Id,
            EmailLogin,
            Requiere2FA,
            Version,
            rolesAntes,
            rolesDespues,
            programasAntes,
            programasDespues,
            requiereRevocacionSesiones,
            actorId,
            ahoraUtc);

        RegistrarEventoDominio(evento);
        return evento;
    }

    public bool EsMismoActor(Guid actorId, string? actorSujetoIdentidad = null)
    {
        if (actorId != Guid.Empty && actorId == Id)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(KeycloakSubjectId))
        {
            return false;
        }

        var sujetoGuardado = KeycloakSubjectId.Trim();
        if (actorId != Guid.Empty
            && string.Equals(sujetoGuardado, actorId.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(actorSujetoIdentidad)
            && string.Equals(sujetoGuardado, actorSujetoIdentidad.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public UsuarioInternoDesactivadoEvento Desactivar(
        Guid actorId,
        string? motivo,
        DateTimeOffset ahoraUtc,
        string? actorSujetoIdentidad = null)
    {
        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        if (EsMismoActor(actorId, actorSujetoIdentidad))
        {
            throw new AutoDesactivacionNoPermitidaException();
        }

        var motivoLimpio = ValidarMotivo(motivo);

        TransicionarEstado(EstadoUsuario.Inactivo, actorId, ahoraUtc);
        FechaDesactivacionUtc = ahoraUtc.ToUniversalTime();
        MotivoDesactivacion = motivoLimpio;

        var evento = new UsuarioInternoDesactivadoEvento(
            Id,
            KeycloakSubjectId,
            EmailLogin,
            MotivoDesactivacion,
            Version,
            actorId,
            ahoraUtc);

        RegistrarEventoDominio(evento);
        return evento;
    }

    public UsuarioInternoActivadoEvento Activar(Guid actorId, DateTimeOffset ahoraUtc)
    {
        var estadoAnterior = Estado;
        TransicionarEstado(EstadoUsuario.Activo, actorId, ahoraUtc);
        FechaDesactivacionUtc = null;
        MotivoDesactivacion = null;

        var evento = new UsuarioInternoActivadoEvento(
            Id,
            KeycloakSubjectId,
            EmailLogin,
            estadoAnterior,
            Version,
            actorId,
            ahoraUtc);

        RegistrarEventoDominio(evento);
        return evento;
    }

    private void TransicionarEstado(EstadoUsuario destino, Guid actorId, DateTimeOffset ahoraUtc)
    {
        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        if (ahoraUtc == default)
        {
            throw new ArgumentException("La fecha de transición es obligatoria.", nameof(ahoraUtc));
        }

        MaquinaEstadosUsuario.ValidarTransicion(Estado, destino);

        Estado = destino;
        ActualizarAuditoria(actorId, ahoraUtc);
    }

    public bool PoseeRol(string codigoRol)
        => !string.IsNullOrWhiteSpace(codigoRol)
            && _asignaciones.Any(a => string.Equals(a.CodigoRol, codigoRol.Trim(), StringComparison.OrdinalIgnoreCase));

    public string[] ObtenerRolesCodigos()
        => _asignaciones
            .Select(a => a.CodigoRol)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

    public Guid[] ObtenerProgramasAsignados()
        => _asignaciones
            .Where(a => a.ProgramaBecaId.HasValue)
            .Select(a => a.ProgramaBecaId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

    public static string NormalizarEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("El correo electrónico es obligatorio.", nameof(email));
        }

        return email.Trim().ToUpperInvariant();
    }

    private static List<SolicitudAsignacionRol> ValidarAsignaciones(
        IReadOnlyCollection<SolicitudAsignacionRol>? asignacionesSolicitadas)
    {
        if (asignacionesSolicitadas is null || asignacionesSolicitadas.Count == 0)
        {
            throw new ExcepcionReglaNegocio(
                "ROLES_REQUERIDOS",
                "Debe asignar al menos un rol válido al usuario.",
                400);
        }

        var agrupadas = asignacionesSolicitadas
            .GroupBy(a => a.Rol.Id)
            .Select(g => new SolicitudAsignacionRol(
                g.First().Rol,
                g.SelectMany(x => x.ProgramaIds ?? [])
                    .Where(id => id != Guid.Empty)
                    .Distinct()
                    .OrderBy(id => id)
                    .ToArray()))
            .ToList();

        foreach (var solicitud in agrupadas)
        {
            if (!solicitud.Rol.Activo)
            {
                throw new ExcepcionReglaNegocio(
                    "ROL_INACTIVO",
                    $"El rol '{solicitud.Rol.Codigo}' se encuentra inactivo y no puede asignarse.",
                    409);
            }

            if (CatalogoRbacSistema.EsRolConAlcanceProgramaObligatorio(solicitud.Rol.Codigo)
                && (solicitud.ProgramaIds is null || solicitud.ProgramaIds.Count == 0))
            {
                throw new AlcanceProgramaRequeridoException(solicitud.Rol.Codigo);
            }
        }

        return agrupadas;
    }

    private static bool CalcularRequisito2FA(
        bool solicitar2FA,
        IReadOnlyCollection<SolicitudAsignacionRol> asignaciones,
        IReadOnlyCollection<string> codigosPermisosSensibles)
    {
        if (solicitar2FA)
        {
            return true;
        }

        var conjuntoSensibles = codigosPermisosSensibles.ToHashSet(StringComparer.Ordinal);

        return asignaciones.Any(a =>
            a.Rol.Exige2FA
            || CatalogoRbacSistema.EsRolCon2FaObligatorio(a.Rol.Codigo)
            || a.Rol.Permisos.Any(p => conjuntoSensibles.Contains(p.CodigoPermiso)));
    }

    private static List<AsignacionRol> CrearEntidadesAsignacion(
        Guid usuarioId,
        IReadOnlyCollection<SolicitudAsignacionRol> asignaciones,
        DateTimeOffset ahoraUtc)
    {
        var resultado = new List<AsignacionRol>();

        foreach (var solicitud in asignaciones.OrderBy(a => a.Rol.Codigo, StringComparer.Ordinal))
        {
            var programaIds = (solicitud.ProgramaIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
                .OrderBy(id => id)
                .ToArray();

            if (programaIds.Length == 0)
            {
                resultado.Add(AsignacionRol.CrearGlobal(
                    UuidV7.Nuevo(ahoraUtc),
                    usuarioId,
                    solicitud.Rol,
                    ahoraUtc));
            }
            else
            {
                foreach (var programaId in programaIds)
                {
                    resultado.Add(AsignacionRol.CrearPorPrograma(
                        UuidV7.Nuevo(ahoraUtc),
                        usuarioId,
                        solicitud.Rol,
                        programaId,
                        ahoraUtc));
                }
            }
        }

        return resultado;
    }

    private static string? ValidarMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            return null;
        }

        var limpio = motivo.Trim();
        if (limpio.Length > LongitudMaximaMotivoDesactivacion)
        {
            throw new ArgumentException(
                $"El motivo de desactivación no puede exceder {LongitudMaximaMotivoDesactivacion} caracteres.",
                nameof(motivo));
        }

        return limpio;
    }
}

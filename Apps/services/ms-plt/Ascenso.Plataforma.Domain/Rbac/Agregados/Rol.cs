using System.Globalization;
using System.Text;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Servicios;

namespace Ascenso.Plataforma.Domain.Rbac.Agregados;

/// <summary>
/// Agregado raíz que modela un rol interno o de sistema y su matriz de permisos atómicos (RF-37).
/// </summary>
public sealed class Rol : AggregateRoot
{
    public const int LongitudMaximaCodigo = 64;
    public const int LongitudMaximaNombre = 100;
    public const int LongitudMaximaDescripcion = 300;

    private readonly List<RolPermiso> _permisos = [];

    private Rol()
    {
    }

    private Rol(
        Guid id,
        string codigo,
        string nombre,
        string nombreNormalizado,
        string descripcion,
        bool esSistema,
        bool exige2FA,
        IReadOnlyCollection<Permiso> permisos,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
        : base(id, fechaCreacionUtc, usuarioCreacionId)
    {
        Codigo = codigo;
        Nombre = nombre;
        NombreNormalizado = nombreNormalizado;
        Descripcion = descripcion;
        EsSistema = esSistema;
        Exige2FA = exige2FA;
        Activo = true;

        foreach (var permiso in permisos.OrderBy(p => p.Codigo, StringComparer.Ordinal))
        {
            _permisos.Add(new RolPermiso(id, permiso.Id, permiso.Codigo, fechaCreacionUtc));
        }
    }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string NombreNormalizado { get; private set; } = string.Empty;

    public string Descripcion { get; private set; } = string.Empty;

    public bool EsSistema { get; private set; }

    public bool Exige2FA { get; private set; }

    public bool Activo { get; private set; }

    public IReadOnlyCollection<RolPermiso> Permisos => _permisos.AsReadOnly();

    public static Rol CrearPersonalizado(
        Guid id,
        string? codigo,
        string nombre,
        string? descripcion,
        bool exige2FA,
        IReadOnlyCollection<Permiso> permisos,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        var nombreLimpio = ValidarNombre(nombre);
        var descripcionLimpia = ValidarDescripcion(descripcion);
        var permisosUnicos = ValidarPermisos(permisos);
        var codigoNormalizado = NormalizarCodigo(string.IsNullOrWhiteSpace(codigo) ? nombreLimpio : codigo);
        var nombreNormalizado = NormalizarNombre(nombreLimpio);

        var rol = new Rol(
            id,
            codigoNormalizado,
            nombreLimpio,
            nombreNormalizado,
            descripcionLimpia,
            esSistema: false,
            exige2FA,
            permisosUnicos,
            ahoraUtc,
            actorId);

        var codigosDespues = permisosUnicos
            .Select(p => p.Codigo)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        rol.RegistrarEventoDominio(new RolPermisosActualizadoEvento(
            rol.Id,
            rol.Codigo,
            rol.Nombre,
            RolPermisosActualizadoEvento.OperacionCreado,
            actorId,
            rol.Version,
            permisosAntes: [],
            permisosDespues: codigosDespues,
            permisosAgregados: codigosDespues,
            permisosRevocados: [],
            requiereRevocacionSesiones: false,
            fechaCambio: ahoraUtc));

        return rol;
    }

    public static Rol CrearDeSistema(
        Guid id,
        string codigo,
        string nombre,
        string descripcion,
        bool exige2FA,
        IReadOnlyCollection<Permiso> permisos,
        DateTimeOffset fechaCreacionUtc,
        Guid usuarioCreacionId)
    {
        var nombreLimpio = ValidarNombre(nombre);
        var descripcionLimpia = ValidarDescripcion(descripcion);
        var permisosUnicos = ValidarPermisos(permisos);
        var codigoNormalizado = NormalizarCodigo(codigo);
        var nombreNormalizado = NormalizarNombre(nombreLimpio);

        return new Rol(
            id,
            codigoNormalizado,
            nombreLimpio,
            nombreNormalizado,
            descripcionLimpia,
            esSistema: true,
            exige2FA,
            permisosUnicos,
            fechaCreacionUtc,
            usuarioCreacionId);
    }

    public RolPermisosActualizadoEvento Actualizar(
        string nombre,
        string? descripcion,
        bool exige2FA,
        IReadOnlyCollection<Permiso> nuevosPermisos,
        IReadOnlyCollection<string> codigosPermisosSensibles,
        Guid actorId,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(codigosPermisosSensibles);

        var nombreLimpio = ValidarNombre(nombre);
        var descripcionLimpia = ValidarDescripcion(descripcion);
        var permisosUnicos = ValidarPermisos(nuevosPermisos);

        if (EsSistema && CatalogoRbacSistema.EsRolCon2FaObligatorio(Codigo) && !exige2FA)
        {
            throw new RolSistemaProtegidoException(
                $"No se puede desactivar la verificación en dos pasos obligatoria del rol de sistema '{Nombre}'.");
        }

        var permisosAntes = _permisos
            .Select(p => p.CodigoPermiso)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        var permisosDespues = permisosUnicos
            .Select(p => p.Codigo)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        var conjuntoAntes = new HashSet<string>(permisosAntes, StringComparer.Ordinal);
        var conjuntoDespues = new HashSet<string>(permisosDespues, StringComparer.Ordinal);
        var conjuntoSensibles = new HashSet<string>(codigosPermisosSensibles, StringComparer.Ordinal);

        if (EsSistema
            && string.Equals(Codigo, CatalogoRbacSistema.RolDireccion, StringComparison.Ordinal)
            && (!conjuntoDespues.Contains(CatalogoRbacSistema.PermisoRolesGestionar)
                || !conjuntoDespues.Contains(CatalogoRbacSistema.PermisoUsuariosAsignarRoles)))
        {
            throw new RolSistemaProtegidoException(
                "El rol base Dirección debe conservar los permisos de gestión de roles y asignación de usuarios para evitar el auto-bloqueo administrativo.");
        }

        var permisosAgregados = permisosDespues
            .Where(c => !conjuntoAntes.Contains(c))
            .ToArray();

        var permisosRevocados = permisosAntes
            .Where(c => !conjuntoDespues.Contains(c))
            .ToArray();

        var requiereRevocacionSesiones = permisosRevocados.Any(conjuntoSensibles.Contains);

        var idsNuevos = permisosUnicos.Select(p => p.Id).ToHashSet();
        _permisos.RemoveAll(p => !idsNuevos.Contains(p.PermisoId));

        var idsExistentes = _permisos.Select(p => p.PermisoId).ToHashSet();
        foreach (var permiso in permisosUnicos.OrderBy(p => p.Codigo, StringComparer.Ordinal))
        {
            if (!idsExistentes.Contains(permiso.Id))
            {
                _permisos.Add(new RolPermiso(Id, permiso.Id, permiso.Codigo, ahoraUtc));
            }
        }

        _permisos.Sort((izquierda, derecha) => string.CompareOrdinal(izquierda.CodigoPermiso, derecha.CodigoPermiso));

        Nombre = nombreLimpio;
        NombreNormalizado = NormalizarNombre(nombreLimpio);
        Descripcion = descripcionLimpia;
        Exige2FA = exige2FA;

        ActualizarAuditoria(actorId, ahoraUtc);

        var evento = new RolPermisosActualizadoEvento(
            Id,
            Codigo,
            Nombre,
            RolPermisosActualizadoEvento.OperacionActualizado,
            actorId,
            Version,
            permisosAntes,
            permisosDespues,
            permisosAgregados,
            permisosRevocados,
            requiereRevocacionSesiones,
            ahoraUtc);

        RegistrarEventoDominio(evento);
        return evento;
    }

    public RolPermisosActualizadoEvento AsegurarEliminable(Guid actorId, DateTimeOffset ahoraUtc)
    {
        if (EsSistema)
        {
            throw new RolSistemaProtegidoException(
                $"El rol base de sistema '{Codigo}' está protegido y no puede eliminarse.");
        }

        if (actorId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del actor es obligatorio.", nameof(actorId));
        }

        if (ahoraUtc == default)
        {
            throw new ArgumentException("La fecha de eliminación es obligatoria.", nameof(ahoraUtc));
        }

        var permisosAntes = _permisos
            .Select(p => p.CodigoPermiso)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();

        var evento = new RolPermisosActualizadoEvento(
            Id,
            Codigo,
            Nombre,
            RolPermisosActualizadoEvento.OperacionEliminado,
            actorId,
            Version,
            permisosAntes,
            permisosDespues: [],
            permisosAgregados: [],
            permisosRevocados: permisosAntes,
            requiereRevocacionSesiones: true,
            fechaCambio: ahoraUtc);

        RegistrarEventoDominio(evento);
        return evento;
    }

    public bool AsegurarPermisoSemilla(Permiso permiso, DateTimeOffset fechaAsignacionUtc)
    {
        ArgumentNullException.ThrowIfNull(permiso);

        if (!EsSistema)
        {
            throw new InvalidOperationException(
                $"Solo los roles de sistema admiten la incorporación idempotente de permisos semilla (rol '{Codigo}').");
        }

        if (_permisos.Any(p => string.Equals(p.CodigoPermiso, permiso.Codigo, StringComparison.Ordinal)))
        {
            return false;
        }

        _permisos.Add(new RolPermiso(Id, permiso.Id, permiso.Codigo, fechaAsignacionUtc));
        _permisos.Sort((izquierda, derecha) => string.CompareOrdinal(izquierda.CodigoPermiso, derecha.CodigoPermiso));
        return true;
    }

    public static string NormalizarNombre(string nombre)
    {
        var sinAcentos = RemoverDiacriticos(nombre.Trim());
        var sb = new StringBuilder(sinAcentos.Length);
        var espacioAnterior = false;

        foreach (var caracter in sinAcentos)
        {
            if (char.IsWhiteSpace(caracter))
            {
                if (!espacioAnterior)
                {
                    sb.Append(' ');
                    espacioAnterior = true;
                }
            }
            else
            {
                sb.Append(char.ToUpperInvariant(caracter));
                espacioAnterior = false;
            }
        }

        return sb.ToString();
    }

    public static string NormalizarCodigo(string entrada)
    {
        if (string.IsNullOrWhiteSpace(entrada))
        {
            throw new ArgumentException("El código del rol es obligatorio.", nameof(entrada));
        }

        var sinAcentos = RemoverDiacriticos(entrada.Trim());
        var sb = new StringBuilder(sinAcentos.Length);
        var guionAnterior = false;

        foreach (var caracter in sinAcentos)
        {
            if (char.IsAsciiLetterOrDigit(caracter))
            {
                sb.Append(char.ToUpperInvariant(caracter));
                guionAnterior = false;
            }
            else if (!guionAnterior && sb.Length > 0)
            {
                sb.Append('_');
                guionAnterior = true;
            }
        }

        var resultado = sb.ToString().Trim('_');

        if (string.IsNullOrWhiteSpace(resultado))
        {
            throw new ArgumentException("No se pudo derivar un código válido para el rol.", nameof(entrada));
        }

        if (resultado.Length > LongitudMaximaCodigo)
        {
            throw new ArgumentException(
                $"El código del rol no puede exceder {LongitudMaximaCodigo} caracteres.",
                nameof(entrada));
        }

        return resultado;
    }

    private static string ValidarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre del rol es obligatorio.", nameof(nombre));
        }

        var limpio = nombre.Trim();

        if (limpio.Length > LongitudMaximaNombre)
        {
            throw new ArgumentException(
                $"El nombre del rol no puede exceder {LongitudMaximaNombre} caracteres.",
                nameof(nombre));
        }

        return limpio;
    }

    private static string ValidarDescripcion(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
        {
            return string.Empty;
        }

        var limpia = descripcion.Trim();

        if (limpia.Length > LongitudMaximaDescripcion)
        {
            throw new ArgumentException(
                $"La descripción del rol no puede exceder {LongitudMaximaDescripcion} caracteres.",
                nameof(descripcion));
        }

        return limpia;
    }

    private static Permiso[] ValidarPermisos(IReadOnlyCollection<Permiso> permisos)
    {
        if (permisos is null || permisos.Count == 0)
        {
            throw new PermisosInvalidosException("Un rol debe incluir al menos un permiso válido del catálogo.");
        }

        var unicos = permisos
            .Where(p => p is not null)
            .GroupBy(p => p.Id)
            .Select(g => g.First())
            .ToArray();

        if (unicos.Length == 0)
        {
            throw new PermisosInvalidosException("Un rol debe incluir al menos un permiso válido del catálogo.");
        }

        return unicos;
    }

    private static string RemoverDiacriticos(string texto)
    {
        var normalizado = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalizado.Length);

        foreach (var caracter in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(caracter);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}

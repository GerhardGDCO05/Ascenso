using System.Globalization;
using Ascenso.Postulaciones.Domain.Borradores.Agregados;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Ascenso.Postulaciones.Domain.Postulaciones.Entidades;
using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Domain.Postulaciones.Agregados;

/// <summary>
/// Agregado raíz que representa una postulación formal enviada por un postulante
/// a una convocatoria, con sus documentos congelados en modo solo lectura.
/// </summary>
public sealed class Postulacion : AggregateRoot
{
    private static readonly TimeSpan _desfaseUtcMenosCuatro = TimeSpan.FromHours(-4);
    private readonly List<DocumentoPostulacion> _documentos = [];

    private Postulacion()
    {
    }

    private Postulacion(
        Guid id,
        string codigoPostulacion,
        Guid borradorPostulacionId,
        Guid postulanteId,
        Guid convocatoriaId,
        Guid programaBecaId,
        Guid periodoAcademicoId,
        DateTimeOffset fechaEnvioUtc,
        Guid usuarioCreacionId)
        : base(id, fechaEnvioUtc, usuarioCreacionId)
    {
        CodigoPostulacion = codigoPostulacion;
        BorradorPostulacionId = borradorPostulacionId;
        PostulanteId = postulanteId;
        ConvocatoriaId = convocatoriaId;
        ProgramaBecaId = programaBecaId;
        PeriodoAcademicoId = periodoAcademicoId;
        Estado = EstadoPostulacion.Recibida;
        FechaEnvio = fechaEnvioUtc;
    }

    public string CodigoPostulacion { get; private set; } = string.Empty;

    public Guid BorradorPostulacionId { get; private set; }

    public Guid PostulanteId { get; private set; }

    public Guid ConvocatoriaId { get; private set; }

    public Guid ProgramaBecaId { get; private set; }

    public Guid PeriodoAcademicoId { get; private set; }

    public EstadoPostulacion Estado { get; private set; }

    public DateTimeOffset FechaEnvio { get; private set; }

    public IReadOnlyCollection<DocumentoPostulacion> Documentos => _documentos.AsReadOnly();

    public static Postulacion CrearDesdeBorrador(
        BorradorPostulacion borrador,
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> documentosRequeridos,
        Guid usuarioId,
        DateTimeOffset fechaEnvio)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(documentosRequeridos);

        if (usuarioId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del usuario es obligatorio.", nameof(usuarioId));
        }

        borrador.AsegurarEnProgreso();

        var faltantes = ObtenerDocumentosObligatoriosFaltantes(borrador, documentosRequeridos);
        if (faltantes.Count > 0)
        {
            throw new DocumentosObligatoriosIncompletosException(
                faltantes.Select(d => d.Nombre).ToArray());
        }

        var fechaUtc = fechaEnvio.ToUniversalTime();
        var postulacionId = UuidV7.Nuevo(fechaUtc);
        var codigo = GenerarCodigoPostulacion(postulacionId, fechaUtc);

        var postulacion = new Postulacion(
            postulacionId,
            codigo,
            borrador.Id,
            borrador.PostulanteId,
            borrador.ConvocatoriaId,
            borrador.ProgramaBecaId,
            borrador.PeriodoAcademicoId,
            fechaUtc,
            usuarioId);

        foreach (var soporte in borrador.Documentos)
        {
            postulacion._documentos.Add(
                DocumentoPostulacion.CongelarDesdeBorrador(
                    postulacionId,
                    soporte,
                    usuarioId,
                    fechaUtc));
        }

        postulacion.RegistrarEventoDominio(
            new PostulacionRecibidaEvento(
                postulacion.Id,
                postulacion.CodigoPostulacion,
                postulacion.PostulanteId,
                postulacion.ConvocatoriaId,
                postulacion.ProgramaBecaId,
                postulacion.PeriodoAcademicoId,
                fechaUtc));

        return postulacion;
    }

    public static IReadOnlyList<DocumentoRequeridoConvocatoria> ObtenerDocumentosObligatoriosFaltantes(
        BorradorPostulacion borrador,
        IReadOnlyCollection<DocumentoRequeridoConvocatoria> documentosRequeridos)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        ArgumentNullException.ThrowIfNull(documentosRequeridos);

        var cargados = borrador.Documentos
            .Select(d => d.DocumentoRequeridoId)
            .ToHashSet();

        return documentosRequeridos
            .Where(r => r.Obligatorio && !cargados.Contains(r.Id))
            .OrderBy(r => r.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string GenerarCodigoPostulacion(Guid postulacionId, DateTimeOffset fechaUtc)
    {
        var anioLocal = fechaUtc.ToOffset(_desfaseUtcMenosCuatro).Year;
        var sufijo = postulacionId.ToString("N", CultureInfo.InvariantCulture)[^8..].ToUpperInvariant();
        return $"POST-{anioLocal.ToString(CultureInfo.InvariantCulture)}-{sufijo}";
    }
}

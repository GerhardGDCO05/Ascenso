using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;

public sealed class ObtenerArchivoDocumentoPostulacionQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IPostulacionRepository _postulacionRepository;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IValidator<ObtenerArchivoDocumentoPostulacionQuery> _validator;

    public ObtenerArchivoDocumentoPostulacionQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IPostulacionRepository postulacionRepository,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IValidator<ObtenerArchivoDocumentoPostulacionQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _postulacionRepository = postulacionRepository ?? throw new ArgumentNullException(nameof(postulacionRepository));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ArchivoDocumentoPostulacionDto> HandleAsync(
        ObtenerArchivoDocumentoPostulacionQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);
        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulacion = await _postulacionRepository.ObtenerPorIdAsync(
            query.PostulacionId,
            cancellationToken)
            ?? throw new PostulacionNoEncontradaException();

        var postulantePropio = await _postulanteRepository.ObtenerPorUsuarioIdAsync(
            usuarioId,
            cancellationToken);
        var esTitular = postulantePropio is not null && postulacion.PostulanteId == postulantePropio.Id;

        if (!esTitular)
        {
            if (!query.PermitirAccesoAdministrativo)
            {
                throw new PostulacionNoEncontradaException();
            }

            if (!query.EsAccesoGlobal
                && (query.ProgramasAutorizados is not { Count: > 0 }
                    || !query.ProgramasAutorizados.Contains(postulacion.ProgramaBecaId)))
            {
                throw new PostulacionNoEncontradaException();
            }
        }

        var documento = postulacion.Documentos.FirstOrDefault(
            d => d.DocumentoRequeridoId == query.DocumentoRequeridoId)
            ?? throw new PostulacionNoEncontradaException(
                "No se encontró el documento solicitado en la postulación.");

        string rutaAlmacenamiento;
        string tipoMime;
        string nombreArchivo;

        if (query.Version.HasValue)
        {
            var version = documento.Historial.FirstOrDefault(h => h.NumeroVersion == query.Version.Value)
                ?? throw new PostulacionNoEncontradaException(
                    "No se encontró la versión solicitada del documento.");

            rutaAlmacenamiento = version.RutaAlmacenamiento;
            tipoMime = version.TipoMime;
            nombreArchivo = version.NombreArchivoOriginal;
        }
        else
        {
            rutaAlmacenamiento = documento.RutaAlmacenamiento;
            tipoMime = documento.TipoMime;
            nombreArchivo = documento.NombreArchivoOriginal;
        }

        var lectura = await _almacenamiento.AbrirLecturaAsync(rutaAlmacenamiento, cancellationToken)
            ?? throw new PostulacionNoEncontradaException(
                "El archivo solicitado no se encuentra disponible en el almacenamiento.");

        var mimeSeguro = string.IsNullOrWhiteSpace(tipoMime) ? "application/octet-stream" : tipoMime;
        var nombreSeguro = string.IsNullOrWhiteSpace(nombreArchivo) ? "documento" : nombreArchivo;

        return new ArchivoDocumentoPostulacionDto(
            lectura.Contenido,
            mimeSeguro,
            nombreSeguro,
            lectura.TamanioBytes);
    }
}

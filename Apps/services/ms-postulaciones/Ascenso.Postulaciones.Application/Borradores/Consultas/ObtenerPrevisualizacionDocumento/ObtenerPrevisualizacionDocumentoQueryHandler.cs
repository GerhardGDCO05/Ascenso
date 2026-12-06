using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Borradores.Consultas.ObtenerPrevisualizacionDocumento;

public sealed class ObtenerPrevisualizacionDocumentoQueryHandler
{
    private static readonly TimeSpan _vigenciaUrlFirmada = TimeSpan.FromMinutes(15);

    private readonly IUsuarioActual _usuarioActual;
    private readonly IPostulanteRepository _postulanteRepository;
    private readonly IBorradorPostulacionRepository _borradorRepository;
    private readonly IAlmacenamientoArchivosBorrador _almacenamiento;
    private readonly IValidator<ObtenerPrevisualizacionDocumentoQuery> _validator;

    public ObtenerPrevisualizacionDocumentoQueryHandler(
        IUsuarioActual usuarioActual,
        IPostulanteRepository postulanteRepository,
        IBorradorPostulacionRepository borradorRepository,
        IAlmacenamientoArchivosBorrador almacenamiento,
        IValidator<ObtenerPrevisualizacionDocumentoQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _postulanteRepository = postulanteRepository ?? throw new ArgumentNullException(nameof(postulanteRepository));
        _borradorRepository = borradorRepository ?? throw new ArgumentNullException(nameof(borradorRepository));
        _almacenamiento = almacenamiento ?? throw new ArgumentNullException(nameof(almacenamiento));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<UrlPrevisualizacionDocumentoDto> HandleAsync(
        ObtenerPrevisualizacionDocumentoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        var postulante = await _postulanteRepository
            .ObtenerPorUsuarioIdAsync(usuarioId, cancellationToken);

        if (postulante is null)
        {
            throw new BorradorNoEncontradoException();
        }

        var borrador = await _borradorRepository
            .ObtenerPorIdAsync(query.BorradorId, cancellationToken);

        if (borrador is null || borrador.PostulanteId != postulante.Id)
        {
            throw new BorradorNoEncontradoException();
        }

        var documento = borrador.ObtenerDocumento(query.DocumentoRequeridoId)
            ?? throw new DocumentoSoporteNoEncontradoException();

        var urlFirmada = await _almacenamiento.GenerarUrlFirmadaLecturaAsync(
            documento.RutaAlmacenamiento,
            _vigenciaUrlFirmada,
            cancellationToken);

        return new UrlPrevisualizacionDocumentoDto(urlFirmada.Url, urlFirmada.ExpiraEn);
    }
}

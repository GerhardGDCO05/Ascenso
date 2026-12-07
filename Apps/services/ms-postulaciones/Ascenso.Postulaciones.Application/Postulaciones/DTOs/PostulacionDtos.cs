using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Convocatorias.DTOs;

namespace Ascenso.Postulaciones.Application.Postulaciones.DTOs;

public sealed record DocumentoPostulacionDto(
    Guid Id,
    Guid DocumentoRequeridoId,
    string NombreArchivoOriginal,
    string TipoMime,
    long TamanioBytes,
    string HashSha256,
    DateTimeOffset FechaCarga,
    bool Congelado,
    string Estado);

public sealed record PostulacionResumenDto(
    Guid Id,
    string CodigoPostulacion,
    Guid BorradorPostulacionId,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaEnvio,
    int CantidadDocumentosCongelados);

public sealed record PostulacionDto(
    Guid Id,
    string CodigoPostulacion,
    Guid BorradorPostulacionId,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaEnvio,
    IReadOnlyList<DocumentoPostulacionDto> Documentos);

public sealed record DatosClavePostulanteResumenDto(
    Guid PostulanteId,
    string DocumentoIdentidad,
    string Nombres,
    string Apellidos,
    string CorreoElectronico,
    string EstadoPerfil);

public sealed record DocumentoFaltanteObligatorioDto(
    Guid DocumentoRequeridoId,
    string TipoDocumento,
    string Nombre);

public sealed record ResumenPrevioEnvioBorradorDto(
    Guid BorradorId,
    Guid ConvocatoriaId,
    string CodigoConvocatoria,
    string NombreConvocatoria,
    DateTimeOffset FechaCierreConvocatoria,
    string EstadoBorrador,
    DatosClavePostulanteResumenDto Postulante,
    IReadOnlyList<DocumentoRequeridoConvocatoriaDto> DocumentosRequeridos,
    IReadOnlyList<DocumentoSoporteBorradorDto> DocumentosCargados,
    IReadOnlyList<DocumentoFaltanteObligatorioDto> DocumentosObligatoriosFaltantes,
    int ObligatoriosCargados,
    int TotalObligatorios,
    bool PuedeEnviar);

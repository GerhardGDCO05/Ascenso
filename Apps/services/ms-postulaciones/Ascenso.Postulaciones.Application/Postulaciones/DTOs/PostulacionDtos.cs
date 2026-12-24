using Ascenso.Postulaciones.Application.Borradores.DTOs;
using Ascenso.Postulaciones.Application.Convocatorias.DTOs;

namespace Ascenso.Postulaciones.Application.Postulaciones.DTOs;

public sealed record HistorialDocumentoPostulacionDto(
    Guid Id,
    int NumeroVersion,
    string NombreArchivoOriginal,
    string TipoMime,
    long TamanioBytes,
    string HashSha256,
    string Estado,
    string? Observacion,
    Guid UsuarioActorId,
    DateTimeOffset FechaRegistro);

public sealed record DocumentoPostulacionDto(
    Guid Id,
    Guid DocumentoRequeridoId,
    string NombreArchivoOriginal,
    string TipoMime,
    long TamanioBytes,
    string HashSha256,
    DateTimeOffset FechaCarga,
    bool Congelado,
    string Estado,
    int VersionActual,
    string? MotivoRechazo,
    DateTimeOffset? FechaLimiteCorreccion,
    bool PuedeSubsanar,
    IReadOnlyList<HistorialDocumentoPostulacionDto> Historial);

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
    int CantidadDocumentosCongelados,
    int Version = 1);

public sealed record DetalleReglaEvaluadaDto(
    string Codigo,
    bool Cumple,
    bool EsExcluyente,
    string ValorEsperado,
    string ValorObtenido,
    string Mensaje);

public sealed record HistorialEstadoPostulacionDto(
    Guid Id,
    string EstadoAnterior,
    string EstadoNuevo,
    string Motivo,
    Guid UsuarioActorId,
    DateTimeOffset FechaCambio);

public sealed record VerificacionElegibilidadDto(
    Guid Id,
    Guid PostulacionId,
    DateTimeOffset FechaVerificacion,
    string Resultado,
    bool EsElegible,
    string? MotivoNoElegibilidad,
    bool AnuladaPorCoordinador,
    Guid? CoordinadorAnuladorId,
    string? JustificacionAnulacion,
    DateTimeOffset? FechaAnulacion,
    IReadOnlyList<DetalleReglaEvaluadaDto> ReglasEvaluadas,
    string EstadoPostulacion,
    string? CausaNoElegibilidad,
    IReadOnlyList<DetalleReglaEvaluadaDto> ReglasIncumplidas,
    string MensajeEstadoPostulante,
    bool PuedeConsultarFundacion,
    string? UrlCanalConsultas,
    bool PuedeAnularElegibilidad = false);

public sealed record PostulacionDto(
    Guid Id,
    string CodigoPostulacion,
    Guid BorradorPostulacionId,
    Guid PostulanteId,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    string EstadoElegibilidadAutomatica,
    string? CausaNoElegibilidad,
    string? JustificacionUltimaReapertura,
    DateTimeOffset? FechaUltimaReapertura,
    DateTimeOffset FechaEnvio,
    IReadOnlyList<DocumentoPostulacionDto> Documentos,
    VerificacionElegibilidadDto? VerificacionElegibilidad = null,
    IReadOnlyList<HistorialEstadoPostulacionDto>? HistorialEstados = null,
    bool PuedeRetirar = false,
    int Version = 1,
    DatosClavePostulanteResumenDto? Postulante = null);

public sealed record PostulacionEquipoResumenDto(
    Guid Id,
    string CodigoPostulacion,
    Guid PostulanteId,
    string NombrePostulante,
    string DocumentoIdentidad,
    string CorreoPostulante,
    Guid ConvocatoriaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Estado,
    DateTimeOffset FechaEnvio,
    int TotalDocumentos,
    int DocumentosAprobados,
    int DocumentosPendientes,
    int DocumentosRechazados,
    int DocumentosPlazoVencido,
    bool RequiereSubsanacion,
    int Version);

public sealed record ListaPaginadaPostulacionesDto(
    IReadOnlyList<PostulacionEquipoResumenDto> Elementos,
    int TotalElementos,
    int Pagina,
    int TamanioPagina,
    int TotalPaginas);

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

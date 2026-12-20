using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Resultado de la verificación externa de existencia y titularidad de una postulación o beca.
/// </summary>
public sealed record ResultadoVerificacionTitularidad(
    bool Existe,
    bool EsTitular,
    Guid ProgramaId);

/// <summary>
/// Puerto saliente para validar contra <c>MS-POS</c> o <c>MS-BEC</c> que el usuario autenticado
/// sea titular de la postulación o beca referenciada antes de crear una consulta.
/// </summary>
public interface IVerificadorTitularidadReferenciaClient
{
    Task<ResultadoVerificacionTitularidad> VerificarTitularidadAsync(
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid usuarioId,
        Guid? postulanteId,
        CancellationToken ct = default);
}

namespace Ascenso.Auditoria.Application.Auditoria.Consultas.VerificarIntegridadCadena;

/// <summary>
/// Solicita verificar la integridad de toda la cadena de la bitácora (HU-35B, RN-AUD-01).
/// </summary>
public sealed record VerificarIntegridadCadenaQuery;

/// <summary>
/// Resultado de la verificación. <see cref="SecuenciaComprometida"/> indica el primer eslabón alterado.
/// </summary>
public sealed record ResultadoIntegridadCadenaDto(
    bool EsIntegra,
    long RegistrosVerificados,
    long? SecuenciaComprometida,
    DateTimeOffset FechaVerificacion);

namespace Ascenso.Auditoria.Domain.Auditoria.Enums;

/// <summary>
/// Traduce <see cref="TipoAccionAuditoria"/> a su código en MAYÚSCULAS (persistencia,
/// contratos y respuestas de la API) y viceversa.
/// </summary>
public static class CodigoTipoAccionAuditoria
{
    private static readonly Dictionary<TipoAccionAuditoria, string> _codigos = new()
    {
        [TipoAccionAuditoria.Aprobacion] = "APROBACION",
        [TipoAccionAuditoria.Rechazo] = "RECHAZO",
        [TipoAccionAuditoria.Otorgamiento] = "OTORGAMIENTO",
        [TipoAccionAuditoria.Activacion] = "ACTIVACION",
        [TipoAccionAuditoria.Suspension] = "SUSPENSION",
        [TipoAccionAuditoria.Reanudacion] = "REANUDACION",
        [TipoAccionAuditoria.Revocacion] = "REVOCACION",
        [TipoAccionAuditoria.Renovacion] = "RENOVACION",
        [TipoAccionAuditoria.CierreOferta] = "CIERRE_OFERTA",
        [TipoAccionAuditoria.Administracion] = "ADMINISTRACION",
        [TipoAccionAuditoria.SeguridadOtp] = "SEGURIDAD_OTP"
    };

    public static string ACodigo(this TipoAccionAuditoria tipoAccion)
        => _codigos.TryGetValue(tipoAccion, out var codigo)
            ? codigo
            : throw new ArgumentOutOfRangeException(nameof(tipoAccion), "El tipo de acción no es válido.");

    public static bool TryDesdeCodigo(string? codigo, out TipoAccionAuditoria tipoAccion)
    {
        var normalizado = codigo?.Trim().ToUpperInvariant();
        foreach (var par in _codigos)
        {
            if (string.Equals(par.Value, normalizado, StringComparison.Ordinal))
            {
                tipoAccion = par.Key;
                return true;
            }
        }

        tipoAccion = default;
        return false;
    }

    public static TipoAccionAuditoria DesdeCodigo(string codigo)
        => TryDesdeCodigo(codigo, out var tipoAccion)
            ? tipoAccion
            : throw new ArgumentOutOfRangeException(nameof(codigo), $"'{codigo}' no es un tipo de acción válido.");
}

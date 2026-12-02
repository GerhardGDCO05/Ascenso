using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Auditoria.Domain.Auditoria.ObjetosValor;

namespace Ascenso.Auditoria.Domain.Auditoria.Servicios;

/// <summary>
/// Calcula el hash SHA-256 de un eslabón de la bitácora (RN-AUD-01).
/// La representación canónica une los campos con <c>|</c>, usa fechas ISO 8601
/// en UTC, <see cref="Guid"/> en formato <c>D</c> y nulos como cadena vacía.
/// Cambiar este formato invalidaría las cadenas ya registradas.
/// </summary>
public static class CalculadoraHashAuditoria
{
    public const string HashGenesis = "0000000000000000000000000000000000000000000000000000000000000000";

    public static string Calcular(long secuencia, DatosDecisionAuditada datos, string hashAnterior)
    {
        ArgumentNullException.ThrowIfNull(datos);
        ArgumentOutOfRangeException.ThrowIfLessThan(secuencia, 1);
        ValidarHash(hashAnterior, nameof(hashAnterior));

        var canonico = string.Join(
            '|',
            secuencia.ToString(CultureInfo.InvariantCulture),
            datos.EventoOrigenId.ToString("D"),
            datos.CorrelacionId.ToString("D"),
            datos.MicroservicioOrigen,
            datos.FechaHoraExacta.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
            datos.UsuarioAutorId.ToString("D"),
            datos.RolAutor,
            datos.NombreAutor,
            datos.TipoAccion.ToString(),
            datos.EntidadAfectada,
            datos.IdEntidadAfectada.ToString("D"),
            datos.EstadoAnterior ?? string.Empty,
            datos.EstadoNuevo,
            datos.MotivoJustificado,
            datos.PostulanteEstudianteId?.ToString("D") ?? string.Empty,
            datos.BecaId?.ToString("D") ?? string.Empty,
            datos.ProgramaBecaId?.ToString("D") ?? string.Empty,
            datos.OperacionCriticaConOtp ? "1" : "0",
            hashAnterior);

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonico));
        return Convert.ToHexStringLower(bytes);
    }

    public static bool EsHashValido(string? valor)
        => valor is { Length: 64 } && valor.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static void ValidarHash(string? valor, string nombre)
    {
        if (!EsHashValido(valor))
        {
            throw new ArgumentException("El hash debe tener 64 caracteres hexadecimales en minúscula.", nombre);
        }
    }
}

using Ascenso.Auditoria.Domain.Auditoria.Agregados;

namespace Ascenso.Auditoria.Domain.Auditoria.Servicios;

/// <summary>
/// Recorre la bitácora en orden de <c>Secuencia</c> y comprueba que cada eslabón
/// conserve su hash y apunte al hash del eslabón anterior (RN-AUD-01, HU-35B).
/// Se usa por tramos para no cargar toda la cadena en memoria.
/// </summary>
public sealed class VerificadorCadenaAuditoria
{
    private string _hashEsperado = CalculadoraHashAuditoria.HashGenesis;
    private long _secuenciaEsperada = 1;

    public long RegistrosVerificados { get; private set; }

    public long? SecuenciaComprometida { get; private set; }

    public bool EsIntegra => SecuenciaComprometida is null;

    /// <summary>
    /// Verifica el siguiente tramo de la cadena. Devuelve <c>false</c> al encontrar
    /// la primera discrepancia; a partir de ahí no sigue verificando.
    /// </summary>
    public bool VerificarTramo(IEnumerable<RegistroAuditoria> tramoOrdenado)
    {
        ArgumentNullException.ThrowIfNull(tramoOrdenado);

        if (!EsIntegra)
        {
            return false;
        }

        foreach (var registro in tramoOrdenado)
        {
            var eslabonValido = registro.Secuencia == _secuenciaEsperada
                && string.Equals(registro.HashAnterior, _hashEsperado, StringComparison.Ordinal)
                && registro.TieneHashIntegro();

            if (!eslabonValido)
            {
                SecuenciaComprometida = Math.Min(registro.Secuencia, _secuenciaEsperada);
                return false;
            }

            _hashEsperado = registro.HashRegistro;
            _secuenciaEsperada++;
            RegistrosVerificados++;
        }

        return true;
    }
}

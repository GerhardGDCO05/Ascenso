namespace Ascenso.Plataforma.Application.Mensajeria.Interfaces;

/// <summary>
/// Puerto para rastrear presencia de conexiones activas en una consulta y detectar
/// si el equipo responsable de la Fundación está conectado en tiempo real.
/// </summary>
public interface IRegistroPresenciaConsultas
{
    void RegistrarConexion(string connectionId, Guid consultaId, bool esEquipoFundacion);

    void DesregistrarConexionDeConsulta(string connectionId, Guid consultaId);

    void DesregistrarConexion(string connectionId);

    bool HayEquipoConectadoEnConsulta(Guid consultaId);
}

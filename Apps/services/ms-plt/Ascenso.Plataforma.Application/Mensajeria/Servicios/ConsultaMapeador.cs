using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;

namespace Ascenso.Plataforma.Application.Mensajeria.Servicios;

public static class ConsultaMapeador
{
    public const string TipoPostulacion = "POSTULACION";
    public const string TipoBeca = "BECA";

    public const string EstadoAbierta = "ABIERTA";
    public const string EstadoRespondida = "RESPONDIDA";
    public const string EstadoCerrada = "CERRADA";

    public static string FormatearTipoReferencia(TipoReferenciaConsulta tipo)
        => tipo switch
        {
            TipoReferenciaConsulta.Postulacion => TipoPostulacion,
            TipoReferenciaConsulta.Beca => TipoBeca,
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de referencia no soportado.")
        };

    public static string ResolverRolSolicitante(TipoReferenciaConsulta tipoReferencia)
        => tipoReferencia switch
        {
            TipoReferenciaConsulta.Postulacion => CatalogoRbacSistema.RolPostulante,
            TipoReferenciaConsulta.Beca => CatalogoRbacSistema.RolBecario,
            _ => throw new ArgumentOutOfRangeException(nameof(tipoReferencia), tipoReferencia, "Tipo de referencia no soportado.")
        };

    public static bool TryParsearTipoReferencia(string? texto, out TipoReferenciaConsulta tipo)
    {
        switch (texto?.Trim().ToUpperInvariant())
        {
            case TipoPostulacion:
                tipo = TipoReferenciaConsulta.Postulacion;
                return true;
            case TipoBeca:
                tipo = TipoReferenciaConsulta.Beca;
                return true;
            default:
                tipo = default;
                return false;
        }
    }

    public static string FormatearEstado(EstadoConsulta estado)
        => estado switch
        {
            EstadoConsulta.Abierta => EstadoAbierta,
            EstadoConsulta.Respondida => EstadoRespondida,
            EstadoConsulta.Cerrada => EstadoCerrada,
            _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de consulta no soportado.")
        };

    public static bool TryParsearEstado(string? texto, out EstadoConsulta estado)
    {
        switch (texto?.Trim().ToUpperInvariant())
        {
            case EstadoAbierta:
                estado = EstadoConsulta.Abierta;
                return true;
            case EstadoRespondida:
                estado = EstadoConsulta.Respondida;
                return true;
            case EstadoCerrada:
                estado = EstadoConsulta.Cerrada;
                return true;
            default:
                estado = default;
                return false;
        }
    }

    public static MensajeConsultaDto MapearMensaje(MensajeConsulta mensaje)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        return new MensajeConsultaDto(
            mensaje.Id,
            mensaje.ConsultaId,
            mensaje.UsuarioRemitenteId,
            mensaje.RolRemitente,
            mensaje.Contenido,
            mensaje.Leido,
            mensaje.FechaEnvio,
            mensaje.FechaLectura);
    }

    public static ConsultaResumenDto MapearResumen(Consulta consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        return new ConsultaResumenDto(
            consulta.Id,
            FormatearTipoReferencia(consulta.TipoReferencia),
            consulta.ReferenciaId,
            consulta.PostulacionId,
            consulta.BecaId,
            consulta.ProgramaId,
            consulta.Asunto,
            FormatearEstado(consulta.Estado),
            consulta.CoordinadorAsignadoId,
            consulta.FechaUltimoMensaje,
            consulta.FechaCreacion,
            consulta.Version);
    }

    public static ConsultaDetalleDto MapearDetalle(Consulta consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var mensajesOrdenados = consulta.Mensajes
            .OrderBy(m => m.FechaEnvio)
            .ThenBy(m => m.Id)
            .Select(MapearMensaje)
            .ToArray();

        return new ConsultaDetalleDto(
            consulta.Id,
            consulta.UsuarioSolicitanteId,
            FormatearTipoReferencia(consulta.TipoReferencia),
            consulta.ReferenciaId,
            consulta.PostulacionId,
            consulta.BecaId,
            consulta.ProgramaId,
            consulta.Asunto,
            FormatearEstado(consulta.Estado),
            consulta.CoordinadorAsignadoId,
            consulta.FechaUltimoMensaje,
            consulta.FechaCreacion,
            consulta.Version,
            mensajesOrdenados);
    }
}

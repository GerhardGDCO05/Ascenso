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

    public static string ConstruirUrlEntidadAsociada(
        string urlBaseFrontend,
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId)
    {
        var baseNormalizada = NormalizarUrlBase(urlBaseFrontend);
        var segmento = tipoReferencia switch
        {
            TipoReferenciaConsulta.Postulacion => "postulaciones",
            TipoReferenciaConsulta.Beca => "becas",
            _ => throw new ArgumentOutOfRangeException(nameof(tipoReferencia), tipoReferencia, "Tipo de referencia no soportado.")
        };

        return $"{baseNormalizada}/{segmento}/{referenciaId:D}";
    }

    public static string ConstruirUrlConsulta(string urlBaseFrontend, Guid consultaId)
    {
        var baseNormalizada = NormalizarUrlBase(urlBaseFrontend);
        return $"{baseNormalizada}/consultas/{consultaId:D}";
    }

    public static ConsultaBandejaEquipoDto MapearBandejaEquipo(
        Consulta consulta,
        string? nombreSolicitante,
        string urlBaseFrontend)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        return new ConsultaBandejaEquipoDto(
            consulta.Id,
            consulta.UsuarioSolicitanteId,
            string.IsNullOrWhiteSpace(nombreSolicitante) ? null : nombreSolicitante.Trim(),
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
            consulta.UsuarioCierreId,
            consulta.FechaCierreUtc,
            !string.IsNullOrWhiteSpace(consulta.NotaInternaCierre),
            ConstruirUrlEntidadAsociada(urlBaseFrontend, consulta.TipoReferencia, consulta.ReferenciaId),
            consulta.Version);
    }

    public static ConsultaDetalleEquipoDto MapearDetalleEquipo(
        Consulta consulta,
        string? nombreSolicitante,
        string urlBaseFrontend)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var mensajesOrdenados = consulta.Mensajes
            .OrderBy(m => m.FechaEnvio)
            .ThenBy(m => m.Id)
            .Select(MapearMensaje)
            .ToArray();

        return new ConsultaDetalleEquipoDto(
            consulta.Id,
            consulta.UsuarioSolicitanteId,
            string.IsNullOrWhiteSpace(nombreSolicitante) ? null : nombreSolicitante.Trim(),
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
            consulta.UsuarioCierreId,
            consulta.FechaCierreUtc,
            consulta.NotaInternaCierre,
            ConstruirUrlEntidadAsociada(urlBaseFrontend, consulta.TipoReferencia, consulta.ReferenciaId),
            consulta.Version,
            mensajesOrdenados);
    }

    private static string NormalizarUrlBase(string urlBaseFrontend)
    {
        var baseLimpia = string.IsNullOrWhiteSpace(urlBaseFrontend)
            ? "https://plataforma.ascenso.edu"
            : urlBaseFrontend.Trim();

        return baseLimpia.TrimEnd('/');
    }
}

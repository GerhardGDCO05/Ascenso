using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsultaEquipo;

public sealed class ObtenerConsultaEquipoQueryHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUsuarioActual _usuarioActual;
    private readonly OpcionesMensajeriaConsultas _opciones;
    private readonly OpcionesComunicaciones _opcionesComunicaciones;

    public ObtenerConsultaEquipoQueryHandler(
        IConsultaRepository consultaRepository,
        IUsuarioActual usuarioActual,
        OpcionesMensajeriaConsultas opciones,
        OpcionesComunicaciones opcionesComunicaciones)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(opcionesComunicaciones);

        _consultaRepository = consultaRepository;
        _usuarioActual = usuarioActual;
        _opciones = opciones;
        _opcionesComunicaciones = opcionesComunicaciones;
    }

    public async Task<ConsultaDetalleEquipoDto> EjecutarAsync(
        ObtenerConsultaEquipoQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        _ = _usuarioActual.ObtenerUsuarioIdRequerido();

        if (query.ConsultaId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador de la consulta es obligatorio.");
        }

        var consulta = await _consultaRepository.ObtenerPorIdConMensajesAsync(
            query.ConsultaId,
            _opciones.LimiteMaximoMensajes,
            ct)
            ?? throw new ConsultaNoEncontradaException(query.ConsultaId);

        ValidadorAlcanceEquipoConsultas.ValidarAccesoConsulta(_usuarioActual, consulta);

        var nombres = await _consultaRepository.ObtenerNombresSolicitantesAsync(
            [consulta.UsuarioSolicitanteId],
            ct);

        nombres.TryGetValue(consulta.UsuarioSolicitanteId, out var nombreSolicitante);

        return ConsultaMapeador.MapearDetalleEquipo(
            consulta,
            nombreSolicitante,
            _opcionesComunicaciones.UrlBaseFrontend);
    }
}

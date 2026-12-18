using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ObtenerConsulta;

public sealed class ObtenerConsultaQueryHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUsuarioActual _usuarioActual;
    private readonly OpcionesMensajeriaConsultas _opciones;

    public ObtenerConsultaQueryHandler(
        IConsultaRepository consultaRepository,
        IUsuarioActual usuarioActual,
        OpcionesMensajeriaConsultas opciones)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(opciones);

        _consultaRepository = consultaRepository;
        _usuarioActual = usuarioActual;
        _opciones = opciones;
    }

    public async Task<ConsultaDetalleDto> EjecutarAsync(
        ObtenerConsultaQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();

        if (query.ConsultaId == Guid.Empty)
        {
            throw new MensajeConsultaInvalidoException("El identificador de la consulta es obligatorio.");
        }

        var consulta = await _consultaRepository.ObtenerPorIdConMensajesAsync(
            query.ConsultaId,
            _opciones.LimiteMaximoMensajes,
            ct)
            ?? throw new ConsultaNoEncontradaException(query.ConsultaId);

        consulta.ValidarTitularidad(usuarioId);

        return ConsultaMapeador.MapearDetalle(consulta);
    }
}

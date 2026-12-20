using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;

public sealed class SincronizarMensajesConsultaQueryHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IValidator<SincronizarMensajesConsultaQuery> _validator;
    private readonly OpcionesMensajeriaConsultas _opciones;

    public SincronizarMensajesConsultaQueryHandler(
        IConsultaRepository consultaRepository,
        IUsuarioActual usuarioActual,
        IValidator<SincronizarMensajesConsultaQuery> validator,
        OpcionesMensajeriaConsultas opciones)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opciones);

        _consultaRepository = consultaRepository;
        _usuarioActual = usuarioActual;
        _validator = validator;
        _opciones = opciones;
    }

    public async Task<ResultadoSincronizacionMensajesDto> EjecutarAsync(
        SincronizarMensajesConsultaQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(query, ct);

        var consulta = await _consultaRepository.ObtenerPorIdAsync(query.ConsultaId, ct)
            ?? throw new ConsultaNoEncontradaException(query.ConsultaId);

        consulta.ValidarTitularidad(usuarioId);

        if (query.DespuesDeMensajeId.HasValue && query.DespuesDeMensajeId.Value != Guid.Empty)
        {
            var existeMensaje = await _consultaRepository.ExisteMensajeEnConsultaAsync(
                consulta.Id,
                query.DespuesDeMensajeId.Value,
                ct);

            if (!existeMensaje)
            {
                throw new ConsultaNoEncontradaException(
                    "El mensaje de referencia no existe en la consulta indicada.");
            }
        }

        var limiteEfectivo = query.Limite ?? _opciones.LimiteMensajesPorDefecto;

        var mensajes = await _consultaRepository.ObtenerMensajesSincronizacionAsync(
            consulta.Id,
            query.DespuesDeFechaUtc?.ToUniversalTime(),
            query.DespuesDeMensajeId,
            limiteEfectivo,
            ct);

        var dtos = mensajes
            .Select(ConsultaMapeador.MapearMensaje)
            .ToArray();

        return new ResultadoSincronizacionMensajesDto(
            consulta.Id,
            ConsultaMapeador.FormatearEstado(consulta.Estado),
            consulta.Version,
            dtos);
    }
}

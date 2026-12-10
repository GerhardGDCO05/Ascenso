using Ascenso.Postulaciones.Application.Comites.DTOs;
using Ascenso.Postulaciones.Application.Common;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Comites.Consultas.ObtenerComitePorPrograma;

public sealed class ObtenerComitePorProgramaQueryHandler
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IComiteEvaluadorRepository _comiteRepository;
    private readonly IValidator<ObtenerComitePorProgramaQuery> _validator;

    public ObtenerComitePorProgramaQueryHandler(
        IUsuarioActual usuarioActual,
        IComiteEvaluadorRepository comiteRepository,
        IValidator<ObtenerComitePorProgramaQuery> validator)
    {
        _usuarioActual = usuarioActual ?? throw new ArgumentNullException(nameof(usuarioActual));
        _comiteRepository = comiteRepository ?? throw new ArgumentNullException(nameof(comiteRepository));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public async Task<ComiteEvaluadorDto> HandleAsync(
        ObtenerComitePorProgramaQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        await _validator.ValidateAndThrowAsync(query, cancellationToken);

        _ = _usuarioActual.ObtenerUsuarioIdRequerido();

        var comite = await _comiteRepository
            .ObtenerPorProgramaYConvocatoriaAsync(
                query.ProgramaBecaId,
                query.ConvocatoriaId,
                cancellationToken)
            ?? throw new ComiteNoEncontradoException();

        return comite.ADto();
    }
}

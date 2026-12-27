using Ascenso.Becas.Application.Desembolsos.Dtos;
using Ascenso.Becas.Application.Despacho;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using FluentValidation;

namespace Ascenso.Becas.Application.Desembolsos.Consultas.ListarDatosPago;

/// <summary>
/// Consulta los metadatos seguros de cuentas de pago asociadas a una beca.
/// </summary>
public sealed record ListarDatosPagoQuery(Guid BecaId)
    : IQuery<IReadOnlyList<DatosPagoResumenDto>>;

public sealed class ListarDatosPagoValidator : AbstractValidator<ListarDatosPagoQuery>
{
    public ListarDatosPagoValidator()
    {
        RuleFor(q => q.BecaId)
            .NotEqual(Guid.Empty)
            .WithMessage("El identificador de la beca es obligatorio.");
    }
}

public sealed class ListarDatosPagoHandler
    : IQueryHandler<ListarDatosPagoQuery, IReadOnlyList<DatosPagoResumenDto>>
{
    private readonly IConsultasBeca _consultas;

    public ListarDatosPagoHandler(IConsultasBeca consultas)
    {
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
    }

    public Task<IReadOnlyList<DatosPagoResumenDto>> HandleAsync(
        ListarDatosPagoQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _consultas.ListarDatosPagoAsync(query.BecaId, cancellationToken);
    }
}

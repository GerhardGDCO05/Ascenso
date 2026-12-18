using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.ListarBandejaConsultasEquipo;

public sealed class ListarBandejaConsultasEquipoQueryValidator : AbstractValidator<ListarBandejaConsultasEquipoQuery>
{
    public const int TamanoPaginaMaximo = 100;

    public ListarBandejaConsultasEquipoQueryValidator()
    {
        RuleFor(q => q.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        RuleFor(q => q.TamanoPagina)
            .InclusiveBetween(1, TamanoPaginaMaximo)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El tamaño de página debe estar entre 1 y {TamanoPaginaMaximo}.");

        RuleFor(q => q.Estado)
            .Must(valor => string.IsNullOrWhiteSpace(valor) || ConsultaMapeador.TryParsearEstado(valor, out _))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El filtro de estado debe ser ABIERTA, RESPONDIDA o CERRADA.");

        RuleFor(q => q.TipoReferencia)
            .Must(valor => string.IsNullOrWhiteSpace(valor) || ConsultaMapeador.TryParsearTipoReferencia(valor, out _))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El filtro de tipo de referencia debe ser POSTULACION o BECA.");

        RuleFor(q => q.ProgramaId)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El filtro de programa debe ser un identificador válido.");
    }
}

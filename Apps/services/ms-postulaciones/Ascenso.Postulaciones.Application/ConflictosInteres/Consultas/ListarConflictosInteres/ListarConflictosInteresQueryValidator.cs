using FluentValidation;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;

public sealed class ListarConflictosInteresQueryValidator
    : AbstractValidator<ListarConflictosInteresQuery>
{
    public const string CodigoValidacionFallida = "VALIDACION_FALLIDA";

    public const int TamanoMinimo = 1;

    public const int TamanoMaximo = 100;

    public ListarConflictosInteresQueryValidator()
    {
        RuleFor(x => x.Pagina)
            .GreaterThanOrEqualTo(1)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El número de página debe ser mayor o igual a 1.");

        RuleFor(x => x.Tamano)
            .InclusiveBetween(TamanoMinimo, TamanoMaximo)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage($"El tamaño de página debe estar entre {TamanoMinimo} y {TamanoMaximo}.");

        RuleFor(x => x.ConvocatoriaId)
            .NotEqual(Guid.Empty)
            .When(x => x.ConvocatoriaId.HasValue)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El identificador de la convocatoria no puede estar vacío.");

        RuleFor(x => x.EstadoSeguimiento)
            .IsInEnum()
            .When(x => x.EstadoSeguimiento.HasValue)
            .WithErrorCode(CodigoValidacionFallida)
            .WithMessage("El estado de seguimiento indicado no es válido.");
    }
}

using System.Linq.Expressions;
using Ascenso.Postulaciones.Domain.Rubricas.Entidades;
using FluentValidation;
using FluentValidation.Results;

namespace Ascenso.Postulaciones.Application.Rubricas.Comandos;

internal static class ReglasValidacionRubricas
{
    public const string CodigoErrorValidacion = "VALIDACION_FALLIDA";

    public static void AplicarReglasCriterio<TCommand>(
        AbstractValidator<TCommand> validator,
        Expression<Func<TCommand, string>> selectorNombre,
        Expression<Func<TCommand, string>> selectorDescripcion,
        Expression<Func<TCommand, decimal>> selectorPesoPorcentual,
        Expression<Func<TCommand, decimal>> selectorPuntajeMinimo,
        Expression<Func<TCommand, decimal>> selectorPuntajeMaximo,
        Func<TCommand, decimal> obtenerPuntajeMinimo)
    {
        validator.RuleFor(selectorNombre)
            .NotEmpty()
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El nombre del criterio de evaluación es obligatorio.")
            .Must(nombre => string.IsNullOrWhiteSpace(nombre)
                || nombre.Trim().Length <= CriterioEvaluacion.LongitudMaximaNombre)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage($"El nombre del criterio de evaluación no puede superar los {CriterioEvaluacion.LongitudMaximaNombre} caracteres.");

        validator.RuleFor(selectorDescripcion)
            .NotEmpty()
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("La descripción del criterio de evaluación es obligatoria.")
            .Must(descripcion => string.IsNullOrWhiteSpace(descripcion)
                || descripcion.Trim().Length <= CriterioEvaluacion.LongitudMaximaDescripcion)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage($"La descripción del criterio de evaluación no puede superar los {CriterioEvaluacion.LongitudMaximaDescripcion} caracteres.");

        validator.RuleFor(selectorPesoPorcentual)
            .Must(peso => peso is > CriterioEvaluacion.PesoMinimoExclusivo and <= CriterioEvaluacion.PesoMaximo)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El peso porcentual debe ser mayor que 0 y menor o igual que 100.00.")
            .Must(TieneMaximoDosDecimales)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage($"El peso porcentual admite como máximo {CriterioEvaluacion.DecimalesMaximos} decimales.");

        validator.RuleFor(selectorPuntajeMinimo)
            .Must(puntaje => puntaje is >= CriterioEvaluacion.PuntajeMinimoPermitido and <= CriterioEvaluacion.PuntajeMaximoPermitido)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El puntaje mínimo debe estar entre 0.00 y 1000.00.")
            .Must(TieneMaximoDosDecimales)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage($"El puntaje mínimo admite como máximo {CriterioEvaluacion.DecimalesMaximos} decimales.");

        validator.RuleFor(selectorPuntajeMaximo)
            .Must(puntaje => puntaje is >= CriterioEvaluacion.PuntajeMinimoPermitido and <= CriterioEvaluacion.PuntajeMaximoPermitido)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El puntaje máximo debe estar entre 0.00 y 1000.00.")
            .Must(TieneMaximoDosDecimales)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage($"El puntaje máximo admite como máximo {CriterioEvaluacion.DecimalesMaximos} decimales.")
            .Must((comando, puntajeMaximo) => obtenerPuntajeMinimo(comando) < puntajeMaximo)
            .WithErrorCode(CodigoErrorValidacion)
            .WithMessage("El puntaje mínimo debe ser estrictamente menor que el puntaje máximo.");
    }

    public static void ValidarIdentificadoresRequeridos(
        params ReadOnlySpan<(Guid Valor, string Propiedad, string Mensaje)> identificadores)
    {
        List<ValidationFailure>? errores = null;

        foreach (var (valor, propiedad, mensaje) in identificadores)
        {
            if (valor == Guid.Empty)
            {
                errores ??= [];
                errores.Add(new ValidationFailure(propiedad, mensaje)
                {
                    ErrorCode = CodigoErrorValidacion
                });
            }
        }

        if (errores is not null)
        {
            throw new ValidationException(errores);
        }
    }

    private static bool TieneMaximoDosDecimales(decimal valor)
        => decimal.Round(valor, CriterioEvaluacion.DecimalesMaximos) == valor;
}

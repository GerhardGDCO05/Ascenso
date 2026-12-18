using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;

public sealed class CerrarConsultaCommandValidator : AbstractValidator<CerrarConsultaCommand>
{
    public CerrarConsultaCommandValidator()
    {
        RuleFor(c => c.ConsultaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador de la consulta es obligatorio.");

        RuleFor(c => c.VersionEsperada)
            .GreaterThanOrEqualTo(1)
            .When(c => c.VersionEsperada.HasValue)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("La versión esperada debe ser mayor o igual a 1.");

        RuleFor(c => c.NotaInterna)
            .Must(valor => string.IsNullOrWhiteSpace(valor) || valor.Trim().Length <= Consulta.LongitudMaximaNotaInternaCierre)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"La nota interna de cierre no puede superar {Consulta.LongitudMaximaNotaInternaCierre} caracteres.");
    }
}

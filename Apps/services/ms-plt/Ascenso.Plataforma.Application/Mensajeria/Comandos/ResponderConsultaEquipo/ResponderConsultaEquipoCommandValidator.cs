using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;

public sealed class ResponderConsultaEquipoCommandValidator : AbstractValidator<ResponderConsultaEquipoCommand>
{
    public ResponderConsultaEquipoCommandValidator(OpcionesMensajeriaConsultas opciones)
    {
        ArgumentNullException.ThrowIfNull(opciones);

        RuleFor(c => c.ConsultaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador de la consulta es obligatorio.");

        RuleFor(c => c.Contenido)
            .Must(valor => !string.IsNullOrWhiteSpace(valor))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El contenido de la respuesta no puede estar vacío.")
            .Must(valor => string.IsNullOrWhiteSpace(valor) || valor.Trim().Length <= opciones.LongitudMaximaMensaje)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El contenido de la respuesta no puede superar {opciones.LongitudMaximaMensaje} caracteres.");

        RuleFor(c => c.VersionEsperada)
            .GreaterThanOrEqualTo(1)
            .When(c => c.VersionEsperada.HasValue)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("La versión esperada debe ser mayor o igual a 1.");
    }
}

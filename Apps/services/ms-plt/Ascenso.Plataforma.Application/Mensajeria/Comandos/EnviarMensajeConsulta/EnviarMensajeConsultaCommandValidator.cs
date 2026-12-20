using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;

public sealed class EnviarMensajeConsultaCommandValidator : AbstractValidator<EnviarMensajeConsultaCommand>
{
    public EnviarMensajeConsultaCommandValidator(OpcionesMensajeriaConsultas? opciones = null)
    {
        var limiteMensaje = (opciones ?? new OpcionesMensajeriaConsultas()).LongitudMaximaMensaje;

        RuleFor(c => c.ConsultaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador de la consulta es obligatorio.");

        RuleFor(c => c.Contenido)
            .Must(valor => !string.IsNullOrWhiteSpace(valor))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El contenido del mensaje no puede estar vacío.")
            .Must(valor => (valor?.Trim().Length ?? 0) <= limiteMensaje)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El contenido del mensaje no puede superar {limiteMensaje} caracteres.");
    }
}

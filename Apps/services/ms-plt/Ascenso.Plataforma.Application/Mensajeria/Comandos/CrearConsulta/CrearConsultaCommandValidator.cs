using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;

public sealed class CrearConsultaCommandValidator : AbstractValidator<CrearConsultaCommand>
{
    public CrearConsultaCommandValidator(OpcionesMensajeriaConsultas? opciones = null)
    {
        var limiteMensaje = (opciones ?? new OpcionesMensajeriaConsultas()).LongitudMaximaMensaje;

        RuleFor(c => c.TipoReferencia)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El tipo de referencia es obligatorio.")
            .Must(valor => ConsultaMapeador.TryParsearTipoReferencia(valor, out _))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El tipo de referencia debe ser POSTULACION o BECA.");

        RuleFor(c => c.ReferenciaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador de la postulación o beca es obligatorio.");

        RuleFor(c => c.ProgramaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador del programa es obligatorio.");

        RuleFor(c => c.Asunto)
            .Must(valor => !string.IsNullOrWhiteSpace(valor))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El asunto de la consulta no puede estar vacío.")
            .Must(valor => (valor?.Trim().Length ?? 0) <= Consulta.LongitudMaximaAsunto)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El asunto de la consulta no puede superar {Consulta.LongitudMaximaAsunto} caracteres.");

        RuleFor(c => c.MensajeInicial)
            .Must(valor => !string.IsNullOrWhiteSpace(valor))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El mensaje inicial no puede estar vacío.")
            .Must(valor => (valor?.Trim().Length ?? 0) <= limiteMensaje)
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El mensaje inicial no puede superar {limiteMensaje} caracteres.");
    }
}

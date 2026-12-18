using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Domain.Excepciones;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Consultas.SincronizarMensajesConsulta;

public sealed class SincronizarMensajesConsultaQueryValidator : AbstractValidator<SincronizarMensajesConsultaQuery>
{
    public SincronizarMensajesConsultaQueryValidator(OpcionesMensajeriaConsultas? opciones = null)
    {
        var limiteMaximo = (opciones ?? new OpcionesMensajeriaConsultas()).LimiteMaximoMensajes;

        RuleFor(q => q.ConsultaId)
            .NotEmpty()
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage("El identificador de la consulta es obligatorio.");

        RuleFor(q => q.Limite)
            .Must(limite => !limite.HasValue || (limite.Value >= 1 && limite.Value <= limiteMaximo))
            .WithErrorCode(MensajeConsultaInvalidoException.CodigoError)
            .WithMessage($"El límite de mensajes debe estar entre 1 y {limiteMaximo}.");
    }
}

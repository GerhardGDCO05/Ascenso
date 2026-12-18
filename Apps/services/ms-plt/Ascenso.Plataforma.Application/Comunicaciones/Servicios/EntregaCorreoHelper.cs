using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Servicios;

internal static class EntregaCorreoHelper
{
    public const string DetalleDestinatarioSinCorreo = "DESTINATARIO_SIN_CORREO";

    public static async Task<bool> IntentarEntregarCorreoAsync(
        Notificacion notificacion,
        DestinatarioCorreo? destinatario,
        IServicioCorreoElectronico servicioCorreo,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        CancellationToken ct)
    {
        if (destinatario is null
            || !destinatario.Activo
            || string.IsNullOrWhiteSpace(destinatario.CorreoElectronico))
        {
            notificacion.MarcarFallida(DetalleDestinatarioSinCorreo, timeProvider.GetUtcNow());
            await unitOfWork.GuardarCambiosAsync(ct);
            return false;
        }

        try
        {
            await servicioCorreo.EnviarAsync(
                destinatario.CorreoElectronico,
                notificacion.Titulo,
                notificacion.Mensaje,
                ct);

            notificacion.MarcarEnviada(timeProvider.GetUtcNow());
            await unitOfWork.GuardarCambiosAsync(ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            notificacion.MarcarFallida(ex.Message, timeProvider.GetUtcNow());
            await unitOfWork.GuardarCambiosAsync(ct);
            return false;
        }
    }
}

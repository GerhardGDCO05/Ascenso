namespace Ascenso.Programas.Application.Programas.Comandos.ExpirarReservasPendientes;

public sealed record ExpirarReservasPendientesCommand(
    Guid UsuarioSistemaId,
    int LimiteLote = 100)
{
    public static readonly Guid UsuarioSistemaPorDefecto = Guid.Parse("01966000-0000-7000-8000-000000000000");
}

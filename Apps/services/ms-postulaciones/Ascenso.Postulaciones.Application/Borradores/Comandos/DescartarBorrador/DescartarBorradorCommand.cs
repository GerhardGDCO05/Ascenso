namespace Ascenso.Postulaciones.Application.Borradores.Comandos.DescartarBorrador;

public sealed record DescartarBorradorCommand(Guid BorradorId, int? VersionEsperada = null);

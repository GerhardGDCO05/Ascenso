namespace Ascenso.Postulaciones.Application.Tests.Dobles;

/// <summary>
/// Reloj determinista reutilizable en pruebas unitarias de Aplicación para eliminar dependencia del reloj del sistema.
/// </summary>
public sealed class FakeTimeProvider(DateTimeOffset ahoraUtc) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahoraUtc;
}

using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF29_RF30_HitosPostulante;

public sealed class RelojFijo(DateTimeOffset ahoraUtc) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahoraUtc;
}

/// <summary>Datos deterministas para los hitos del postulante y becario (RF-29 / RF-30).</summary>
public static class HitosPostulanteMother
{
    // 27/12/2026 15:00 UTC = 11:00 en Caracas.
    public static readonly DateTimeOffset AhoraUtc = new(2026, 12, 27, 15, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly HoyCaracas = new(2026, 12, 27);

    public static readonly Guid EventId = Guid.Parse("01950000-0000-7000-8000-000000009001");
    public static readonly Guid CorrelationId = Guid.Parse("01950000-0000-7000-8000-000000009002");
    public static readonly Guid PostulacionId = Guid.Parse("01950000-0000-7000-8000-000000009003");
    public static readonly Guid PostulanteId = Guid.Parse("01950000-0000-7000-8000-000000009004");
    public static readonly Guid UsuarioSub = Guid.Parse("01950000-0000-7000-8000-000000009005");
    public static readonly Guid ProgramaId = Guid.Parse("01950000-0000-7000-8000-000000009006");
    public static readonly Guid PeriodoId = Guid.Parse("01950000-0000-7000-8000-000000009007");
    public static readonly Guid BecaId = Guid.Parse("01950000-0000-7000-8000-000000009008");
    public static readonly Guid OfertaId = Guid.Parse("01950000-0000-7000-8000-000000009009");
    public static readonly Guid DocumentoId = Guid.Parse("01950000-0000-7000-8000-000000009010");
    public static readonly Guid DesembolsoId = Guid.Parse("01950000-0000-7000-8000-000000009011");
    public const string Correo = "becario@ascenso.test";
    public const string Codigo = "POS-2026-0001";

    public static IUnitOfWork UnitOfWorkTransaccional()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>()));
        return uow;
    }

    public static IResolvedorUsuarioPostulante ResolvedorConUsuario(bool activo = true)
    {
        var resolvedor = Substitute.For<IResolvedorUsuarioPostulante>();
        var usuario = new UsuarioPostulanteResuelto(UsuarioSub, Correo, activo);
        resolvedor.ResolverPorPostulanteIdAsync(PostulanteId, Arg.Any<CancellationToken>()).Returns(usuario);
        resolvedor.ResolverPorUsuarioIdAsync(UsuarioSub, Arg.Any<CancellationToken>()).Returns(usuario);
        return resolvedor;
    }

    public static ExpedienteDestinatario ExpedientePostulacion() =>
        ExpedienteDestinatario.Registrar(
            Guid.NewGuid(),
            TipoExpedienteDestinatario.Postulacion,
            PostulacionId,
            PostulanteId,
            ProgramaId,
            PeriodoId,
            Codigo,
            Guid.NewGuid(),
            AhoraUtc);

    public static ExpedienteDestinatario ExpedienteBeca() =>
        ExpedienteDestinatario.Registrar(
            Guid.NewGuid(),
            TipoExpedienteDestinatario.Beca,
            BecaId,
            PostulanteId,
            ProgramaId,
            PeriodoId,
            codigoExpediente: null,
            Guid.NewGuid(),
            AhoraUtc);

    public static PlazoVigilado PlazoPendiente(
        TipoPlazoVencimiento tipo,
        Guid referenciaId,
        DateOnly fechaLimite,
        Guid? programaId = null) =>
        tipo == TipoPlazoVencimiento.EntregaReporteAcademico
            ? PlazoVigilado.RegistrarReporteAcademico(
                Guid.NewGuid(), referenciaId, BecaId, PeriodoId, programaId ?? ProgramaId, UsuarioSub,
                fechaLimite, Guid.NewGuid(), AhoraUtc.AddDays(-30))
            : PlazoVigilado.RegistrarParaPostulante(
                Guid.NewGuid(), tipo, referenciaId, UsuarioSub, programaId ?? ProgramaId, BecaId, PeriodoId,
                Codigo, fechaLimite, Guid.NewGuid(), AhoraUtc.AddDays(-30));
}

using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarAlertaReporteAcademicoTardio;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarEvaluacionPermanenciaRegistrada;
using Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Interfaces;
using NSubstitute;

namespace Ascenso.Plataforma.Application.Tests.RF_EventosAcademicosBecas.ObjectMothers;

/// <summary>
/// Reloj determinista local para pruebas unitarias de eventos académicos de becas.
/// </summary>
public sealed class FakeTimeProviderEventosAcademicos(DateTimeOffset ahoraUtc) : TimeProvider
{
    private DateTimeOffset _ahoraUtc = ahoraUtc;

    public override DateTimeOffset GetUtcNow() => _ahoraUtc;

    public void Fijar(DateTimeOffset nuevoInstanteUtc) => _ahoraUtc = nuevoInstanteUtc;
}

/// <summary>
/// Object Mother determinista para comandos, entidades y dobles base de eventos académicos en Application.Tests.
/// </summary>
public static class EventosAcademicosAplicacionMother
{
    public static readonly DateTimeOffset FechaBaseUtc = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaLimiteDefecto = new(2026, 12, 28);
    public static readonly Guid EventIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007301");
    public static readonly Guid CorrelationIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007302");
    public static readonly Guid ReporteAcademicoIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007303");
    public static readonly Guid BecaIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007304");
    public static readonly Guid PeriodoAcademicoIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007305");
    public static readonly Guid ProgramaBecaIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007306");
    public static readonly Guid EvaluacionPermanenciaIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007307");
    public static readonly Guid EstudianteIdDefecto = Guid.Parse("01950000-0000-7000-8000-000000007308");
    public static readonly Guid Coordinador1Id = Guid.Parse("01950000-0000-7000-8000-000000007309");
    public static readonly Guid Coordinador2Id = Guid.Parse("01950000-0000-7000-8000-000000007310");

    public static IUnitOfWork CrearUnitOfWorkTransaccional()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.EjecutarEnTransaccionAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>()));
        return uow;
    }

    public static PlazoVigilado CrearPlazoReportePendiente(
        Guid? becaId = null,
        Guid? periodoAcademicoId = null,
        Guid? destinatarioId = null)
        => PlazoVigilado.RegistrarReporteAcademico(
            Guid.Parse("01950000-0000-7000-8000-000000007320"),
            Guid.Parse("01950000-0000-7000-8000-000000007321"),
            becaId ?? BecaIdDefecto,
            periodoAcademicoId ?? PeriodoAcademicoIdDefecto,
            ProgramaBecaIdDefecto,
            destinatarioId ?? EstudianteIdDefecto,
            FechaLimiteDefecto,
            UsuarioSistema.Id,
            FechaBaseUtc.AddDays(-5));

    public static ProcesarReporteAcademicoEntregadoCommand CrearComandoReporteEntregado(
        Guid? eventId = null,
        Guid? postulanteEstudianteId = null,
        bool entregaTardia = false)
        => new(
            eventId ?? EventIdDefecto,
            CorrelationIdDefecto,
            ReporteAcademicoIdDefecto,
            BecaIdDefecto,
            PeriodoAcademicoIdDefecto,
            FechaLimiteDefecto,
            entregaTardia,
            postulanteEstudianteId);

    public static ProcesarAlertaReporteAcademicoTardioCommand CrearComandoAlertaTardia(
        Guid? eventId = null,
        Guid? programaBecaId = null)
        => new(
            eventId ?? EventIdDefecto,
            CorrelationIdDefecto,
            ReporteAcademicoIdDefecto,
            BecaIdDefecto,
            programaBecaId ?? ProgramaBecaIdDefecto,
            PeriodoAcademicoIdDefecto,
            FechaLimiteDefecto);

    public static ProcesarEvaluacionPermanenciaRegistradaCommand CrearComandoEvaluacion(
        Guid? eventId = null,
        bool cumpleCondiciones = false,
        string? consecuenciaRecomendada = "SUSPENSION",
        Guid? programaBecaId = null)
        => new(
            eventId ?? EventIdDefecto,
            CorrelationIdDefecto,
            EvaluacionPermanenciaIdDefecto,
            ReporteAcademicoIdDefecto,
            BecaIdDefecto,
            cumpleCondiciones,
            consecuenciaRecomendada,
            programaBecaId);

    public static ProcesarConsecuenciaPermanenciaAplicadaCommand CrearComandoConsecuencia(
        Guid? eventId = null,
        Guid? correlationId = null,
        string consecuenciaAplicada = "LLAMADO_ATENCION",
        Guid? postulanteEstudianteId = null)
        => new(
            eventId ?? EventIdDefecto,
            correlationId ?? CorrelationIdDefecto,
            EvaluacionPermanenciaIdDefecto,
            ReporteAcademicoIdDefecto,
            BecaIdDefecto,
            consecuenciaAplicada,
            postulanteEstudianteId);

    public static IReadOnlyList<CoordinadorProgramaDestinatario> DosCoordinadoresActivos()
        =>
        [
            new CoordinadorProgramaDestinatario(Coordinador1Id, "coord1@ascenso.edu"),
            new CoordinadorProgramaDestinatario(Coordinador2Id, "coord2@ascenso.edu")
        ];
}

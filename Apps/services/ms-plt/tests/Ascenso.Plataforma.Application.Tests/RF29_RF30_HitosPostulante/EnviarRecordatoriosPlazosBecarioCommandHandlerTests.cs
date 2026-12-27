using Ascenso.Plataforma.Application.Comunicaciones.Comandos.EnviarRecordatoriosPlazosBecario;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using M = Ascenso.Plataforma.Application.Tests.RF29_RF30_HitosPostulante.HitosPostulanteMother;

namespace Ascenso.Plataforma.Application.Tests.RF29_RF30_HitosPostulante;

// RF-30 (HU-30A) y RN-PLT-06: recordatorios configurables e idempotentes de los plazos del becario.
public sealed class EnviarRecordatoriosPlazosBecarioCommandHandlerTests
{
    private readonly IPlazoVigiladoRepository _plazos = Substitute.For<IPlazoVigiladoRepository>();
    private readonly IConfiguracionRecordatorioRepository _configuraciones = Substitute.For<IConfiguracionRecordatorioRepository>();
    private readonly IRegistroRecordatorioRepository _registros = Substitute.For<IRegistroRecordatorioRepository>();
    private readonly INotificacionRepository _notificaciones = Substitute.For<INotificacionRepository>();
    private readonly IServicioCorreoElectronico _correo = Substitute.For<IServicioCorreoElectronico>();
    private readonly List<Notificacion> _notificacionesCreadas = [];
    private readonly List<RegistroRecordatorio> _registrosCreados = [];

    public EnviarRecordatoriosPlazosBecarioCommandHandlerTests()
    {
        _plazos.ListarPendientesVigentesAsync(Arg.Any<TipoPlazoVencimiento>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _configuraciones.ListarPorTipoAsync(Arg.Any<TipoPlazoVencimiento>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _notificaciones.AgregarAsync(Arg.Do<Notificacion>(_notificacionesCreadas.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _registros.AgregarAsync(Arg.Do<RegistroRecordatorio>(_registrosCreados.Add), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
    }

    private EnviarRecordatoriosPlazosBecarioCommandHandler CrearSut(IResolvedorUsuarioPostulante? resolvedor = null) =>
        new(
            _plazos,
            _configuraciones,
            _registros,
            _notificaciones,
            M.UnitOfWorkTransaccional(),
            resolvedor ?? M.ResolvedorConUsuario(),
            Substitute.For<IResolvedorDestinatarioCorreo>(),
            _correo,
            new RelojFijo(M.AhoraUtc));

    private void ConPendientes(TipoPlazoVencimiento tipo, params PlazoVigilado[] plazos) =>
        _plazos.ListarPendientesVigentesAsync(tipo, M.HoyCaracas, Arg.Any<CancellationToken>()).Returns(plazos);

    // HU-30A: sin configuración propia se recuerda 7 y 2 días antes.
    [Theory]
    [InlineData(TipoPlazoVencimiento.SubsanacionDocumental)]
    [InlineData(TipoPlazoVencimiento.AceptacionOferta)]
    [InlineData(TipoPlazoVencimiento.EntregaReporteAcademico)]
    [InlineData(TipoPlazoVencimiento.SolicitudRenovacion)]
    public async Task PlazoASieteDias_SinConfiguracion_EnviaRecordatorio(TipoPlazoVencimiento tipo)
    {
        var plazo = M.PlazoPendiente(tipo, Guid.NewGuid(), M.HoyCaracas.AddDays(7));
        ConPendientes(tipo, plazo);

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(1);
        var notificacion = _notificacionesCreadas.Should().ContainSingle().Subject;
        notificacion.TipoHito.Should().Be(TipoHitoNotificacion.RecordatorioPlazoBecario);
        notificacion.UsuarioDestinatarioId.Should().Be(M.UsuarioSub);
        notificacion.Prioridad.Should().Be(PrioridadNotificacion.Normal);
        notificacion.Mensaje.Should().Contain("en 7 días");
        _registrosCreados.Should().ContainSingle(r => r.DiasAnticipacion == 7 && r.ReferenciaId == plazo.ReferenciaId);
        await _correo.Received(1).EnviarAsync(M.Correo, notificacion.Titulo, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PlazoADosDias_EnviaConPrioridadAlta()
    {
        ConPendientes(TipoPlazoVencimiento.EntregaReporteAcademico,
            M.PlazoPendiente(TipoPlazoVencimiento.EntregaReporteAcademico, M.BecaId, M.HoyCaracas.AddDays(2)));

        await CrearSut().EjecutarAsync();

        _notificacionesCreadas.Should().ContainSingle(n => n.Prioridad == PrioridadNotificacion.Alta);
    }

    [Fact]
    public async Task PlazoFueraDeLosDiasConfigurados_NoEnvia()
    {
        ConPendientes(TipoPlazoVencimiento.AceptacionOferta,
            M.PlazoPendiente(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, M.HoyCaracas.AddDays(5)));

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(0);
        _notificacionesCreadas.Should().BeEmpty();
    }

    // HU-30A: la coordinación configura los días por programa y tipo de plazo.
    [Fact]
    public async Task ConfiguracionDelPrograma_ReemplazaLosDiasPorDefecto()
    {
        ConPendientes(TipoPlazoVencimiento.SolicitudRenovacion,
            M.PlazoPendiente(TipoPlazoVencimiento.SolicitudRenovacion, M.BecaId, M.HoyCaracas.AddDays(10)));
        _configuraciones.ListarPorTipoAsync(TipoPlazoVencimiento.SolicitudRenovacion, Arg.Any<CancellationToken>())
            .Returns([ConfiguracionRecordatorio.Crear(
                Guid.NewGuid(), M.ProgramaId, TipoPlazoVencimiento.SolicitudRenovacion, [10, 1], true, Guid.NewGuid(), M.AhoraUtc)]);

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(1);
    }

    [Fact]
    public async Task ConfiguracionInactiva_NoEnvia()
    {
        ConPendientes(TipoPlazoVencimiento.SubsanacionDocumental,
            M.PlazoPendiente(TipoPlazoVencimiento.SubsanacionDocumental, M.DocumentoId, M.HoyCaracas.AddDays(7)));
        _configuraciones.ListarPorTipoAsync(TipoPlazoVencimiento.SubsanacionDocumental, Arg.Any<CancellationToken>())
            .Returns([ConfiguracionRecordatorio.Crear(
                Guid.NewGuid(), M.ProgramaId, TipoPlazoVencimiento.SubsanacionDocumental, [7, 2], false, Guid.NewGuid(), M.AhoraUtc)]);

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(0);
    }

    // Idempotencia: el mismo recordatorio (tipo, referencia, destinatario, días) solo se envía una vez.
    [Fact]
    public async Task RecordatorioYaEnviado_SeOmite()
    {
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, M.HoyCaracas.AddDays(2));
        ConPendientes(TipoPlazoVencimiento.AceptacionOferta, plazo);
        _registros.ExisteAsync(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, M.UsuarioSub, 2, Arg.Any<CancellationToken>())
            .Returns(true);

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(0);
        resumen.OmitidosPorIdempotencia.Should().Be(1);
        _notificacionesCreadas.Should().BeEmpty();
    }

    // RN-PLT-06: un plazo cumplido nunca recibe recordatorio.
    [Fact]
    public async Task PlazoCumplido_NoEnvia()
    {
        var plazo = M.PlazoPendiente(TipoPlazoVencimiento.EntregaReporteAcademico, M.BecaId, M.HoyCaracas.AddDays(7));
        plazo.MarcarCumplido(M.AhoraUtc);
        ConPendientes(TipoPlazoVencimiento.EntregaReporteAcademico, plazo);

        var resumen = await CrearSut().EjecutarAsync();

        resumen.Enviados.Should().Be(0);
    }

    [Fact]
    public async Task DestinatarioInactivo_NoEnvia()
    {
        ConPendientes(TipoPlazoVencimiento.AceptacionOferta,
            M.PlazoPendiente(TipoPlazoVencimiento.AceptacionOferta, M.OfertaId, M.HoyCaracas.AddDays(7)));

        var resumen = await CrearSut(M.ResolvedorConUsuario(activo: false)).EjecutarAsync();

        resumen.Enviados.Should().Be(0);
        _notificacionesCreadas.Should().BeEmpty();
    }
}

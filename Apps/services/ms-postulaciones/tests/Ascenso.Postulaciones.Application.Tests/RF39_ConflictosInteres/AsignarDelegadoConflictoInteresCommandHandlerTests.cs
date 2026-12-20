using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Application.ConflictosInteres.Comandos.AsignarDelegadoConflictoInteres;
using Ascenso.Postulaciones.Application.Interfaces;
using Ascenso.Postulaciones.Application.Tests.Dobles;
using Ascenso.Postulaciones.Application.Tests.ObjectMothers;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.ConflictosInteres.Agregados;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Postulaciones.Application.Tests.RF39_ConflictosInteres;

// RF-39 (HU 39.2): Caso de uso AsignarDelegadoConflictoInteresCommandHandler — delegación única, bloqueo decisor y auditoría RF-35.
public sealed class AsignarDelegadoConflictoInteresCommandHandlerTests
{
    private static readonly DateTimeOffset _ahoraUtc = new(2026, 11, 25, 18, 0, 0, TimeSpan.Zero);

    private static AsignarDelegadoConflictoInteresCommandHandler CrearSut(
        IUsuarioActual? usuario = null,
        IConflictoInteresRepository? conflictoRepo = null,
        IVerificadorConflictoInteresDecisor? verificador = null,
        IPublicadorAuditoria? publicadorAuditoria = null,
        IRegistradorFalloAuditoria? registradorFallo = null,
        IUnitOfWork? uow = null)
        => new(
            usuario ?? ResultadoConsolidadoMother.UsuarioAutenticado(),
            conflictoRepo ?? Substitute.For<IConflictoInteresRepository>(),
            verificador ?? CrearVerificadorSinConflicto(),
            publicadorAuditoria ?? Substitute.For<IPublicadorAuditoria>(),
            registradorFallo ?? Substitute.For<IRegistradorFalloAuditoria>(),
            uow ?? Substitute.For<IUnitOfWork>(),
            new AsignarDelegadoConflictoInteresCommandValidator(),
            new FakeTimeProvider(_ahoraUtc));

    private static IVerificadorConflictoInteresDecisor CrearVerificadorSinConflicto()
    {
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(false);
        return verificador;
    }

    // HU 39.2 (RF-39 / RN-POS-06): DIRECCION asigna delegado elegible, persiste una sola vez y emite evento de auditoría con todos los campos.
    [Fact]
    public async Task AsignarDelegado_PorDireccionConDelegadoElegible_PersisteYPublicaAuditoriaCompleta()
    {
        // Arrange (Stubs de lectura + Mocks de salida para persistencia y auditoría)
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        const string ipActor = "  198.51.100.77  ";
        var conflicto = ConflictoInteresMother.DeCoordinador();

        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoId, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(false);

        var publicador = Substitute.For<IPublicadorAuditoria>();
        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(direccionId),
            conflictoRepo: conflictoRepo,
            publicadorAuditoria: publicador,
            registradorFallo: registradorFallo,
            uow: uow);

        var comando = new AsignarDelegadoConflictoInteresCommand(
            conflicto.PostulacionId,
            conflicto.Id,
            delegadoId,
            TipoDelegado.Direccion,
            ipActor);

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("DELEGADO");
        dto.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        dto.TipoDelegado.Should().Be("DIRECCION");
        dto.FechaDelegacion.Should().Be(_ahoraUtc);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicador.Received(1).PublicarDelegadoConflictoAsignadoAsync(
            Arg.Is<EventoDelegadoConflictoAsignado>(e =>
                e.Accion == EventoDelegadoConflictoAsignado.NombreAccion
                && e.ConflictoInteresId == conflicto.Id
                && e.PostulacionId == conflicto.PostulacionId
                && e.ConvocatoriaId == conflicto.ConvocatoriaId
                && e.UsuarioActorId == direccionId
                && e.RolDeclarante == "COORDINADOR"
                && e.MotivoJustificado == conflicto.MotivoJustificado
                && e.IpOrigen == "198.51.100.77"
                && e.EstadoSeguimiento == "DELEGADO"
                && e.UsuarioDelegadoId == delegadoId
                && e.TipoDelegado == "DIRECCION"
                && e.FechaUtc == _ahoraUtc),
            Arg.Any<CancellationToken>());
        registradorFallo.ReceivedCalls().Should().BeEmpty();
    }

    // HU 39.2 (RF-39 / RN-POS-06): Otro coordinador sin conflicto designa delegado COORDINADOR e IP en blanco se audita como nula.
    [Fact]
    public async Task AsignarDelegado_PorOtroCoordinadorSinConflicto_AsignaTipoCoordinadorYNormalizaIpNula()
    {
        // Arrange (Stubs de lectura + Mocks de salida)
        var otroCoordinadorId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.DeCoordinador();

        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoId, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(false);

        var publicador = Substitute.For<IPublicadorAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(otroCoordinadorId),
            conflictoRepo: conflictoRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        var comando = new AsignarDelegadoConflictoInteresCommand(
            conflicto.PostulacionId,
            conflicto.Id,
            delegadoId,
            TipoDelegado.Coordinador,
            "   ");

        // Act
        var dto = await sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("DELEGADO");
        dto.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        dto.TipoDelegado.Should().Be("COORDINADOR");
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        await publicador.Received(1).PublicarDelegadoConflictoAsignadoAsync(
            Arg.Is<EventoDelegadoConflictoAsignado>(e =>
                e.UsuarioActorId == otroCoordinadorId
                && e.UsuarioDelegadoId == delegadoId
                && e.TipoDelegado == "COORDINADOR"
                && e.IpOrigen == null),
            Arg.Any<CancellationToken>());
    }

    // HU 39.2 (RF-39): Comando inválido falla en validación sin persistir ni publicar auditoría.
    [Fact]
    public async Task AsignarDelegado_ConComandoInvalido_LanzaValidationExceptionYNoPersiste()
    {
        // Arrange (Mocks de salida)
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(publicadorAuditoria: publicador, uow: uow);
        var comando = new AsignarDelegadoConflictoInteresCommand(
            Guid.Empty,
            Guid.Empty,
            Guid.Empty,
            (TipoDelegado)(-1));

        // Act
        var accion = () => sut.HandleAsync(comando, CancellationToken.None);

        // Assert
        await accion.Should().ThrowAsync<ValidationException>();
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39): Si el conflicto no existe responde 404 CONFLICTO_INTERES_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task AsignarDelegado_CuandoConflictoNoExiste_LanzaNoEncontradoYNoPersiste()
    {
        // Arrange (Stub de repositorio retornando null + Mocks de salida)
        var conflictoId = UuidV7.Nuevo();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflictoId, Arg.Any<CancellationToken>())
            .Returns((ConflictoInteres?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(UuidV7.Nuevo(), conflictoId, UuidV7.Nuevo(), TipoDelegado.Direccion),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresNoEncontradoException>()).Which;
        ex.Codigo.Should().Be(ConflictoInteresNoEncontradoException.CodigoError);
        ex.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39): Si el conflicto pertenece a otra postulación responde 404 CONFLICTO_INTERES_NO_ENCONTRADO sin persistir.
    [Fact]
    public async Task AsignarDelegado_CuandoConflictoEsDeOtraPostulacion_LanzaNoEncontradoYNoPersiste()
    {
        // Arrange (Stub de conflicto de otra postulación + Mocks de salida)
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var otraPostulacionId = UuidV7.Nuevo();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(otraPostulacionId, conflicto.Id, UuidV7.Nuevo(), TipoDelegado.Direccion),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresNoEncontradoException>()).Which;
        ex.EstadoHttp.Should().Be(404);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39 / RN-POS-06): El coordinador declarante no puede delegar su propio conflicto (403 CONFLICTO_INTERES_DECISOR).
    [Fact]
    public async Task AsignarDelegado_CuandoInvocadorEsElCoordinadorDeclarante_LanzaConflictoDecisorYNoPersiste()
    {
        // Arrange (Stub de conflicto con el declarante autenticado + Mocks de salida)
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(conflicto.UsuarioDeclaranteId),
            conflictoRepo: conflictoRepo,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, UuidV7.Nuevo(), TipoDelegado.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresDecisorDelegacionException>()).Which;
        ex.Codigo.Should().Be("CONFLICTO_INTERES_DECISOR");
        ex.EstadoHttp.Should().Be(403);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39 / RN-POS-06): Un invocador que posee conflicto declarado sobre la postulación recibe 403 CONFLICTO_INTERES_DECISOR.
    [Fact]
    public async Task AsignarDelegado_CuandoInvocadorTieneConflictoEnPostulacion_LanzaConflictoDecisorYNoPersiste()
    {
        // Arrange (Stubs de conflicto y verificador decisor + Mocks de salida)
        var invocadorConConflicto = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        var verificador = Substitute.For<IVerificadorConflictoInteresDecisor>();
        verificador.TieneConflictoEnPostulacionesAsync(
                conflicto.ConvocatoriaId,
                invocadorConConflicto,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(invocadorConConflicto),
            conflictoRepo: conflictoRepo,
            verificador: verificador,
            publicadorAuditoria: publicador,
            uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, UuidV7.Nuevo(), TipoDelegado.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoInteresDecisorDelegacionException>()).Which;
        ex.Codigo.Should().Be("CONFLICTO_INTERES_DECISOR");
        ex.EstadoHttp.Should().Be(403);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39): Si el delegado propuesto tiene conflicto declarado sobre la postulación rechaza con 422 DELEGADO_INVALIDO sin persistir.
    [Fact]
    public async Task AsignarDelegado_CuandoDelegadoPropuestoTieneConflicto_LanzaDelegadoInvalidoYNoPersiste()
    {
        // Arrange (Stubs indicando conflicto del delegado + Mocks de salida)
        var delegadoConConflicto = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoConConflicto, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, delegadoConConflicto, TipoDelegado.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<DelegadoInvalidoException>()).Which;
        ex.Codigo.Should().Be(DelegadoInvalidoException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39): Precedencia — un conflicto ya DELEGADO mantiene 409 DELEGACION_YA_ASIGNADA aunque el delegado propuesto tenga conflicto.
    [Fact]
    public async Task AsignarDelegado_CuandoYaEstaDelegadoYDelegadoTieneConflicto_MantieneDelegacionYaAsignadaYNoPersiste()
    {
        // Arrange (Stubs de conflicto ya delegado y delegado conflictuado + Mocks de salida)
        var delegadoConConflicto = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.Delegado();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoConConflicto, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, delegadoConConflicto, TipoDelegado.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<DelegacionYaAsignadaException>()).Which;
        ex.Codigo.Should().Be(DelegacionYaAsignadaException.CodigoError);
        ex.EstadoHttp.Should().Be(409);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39): Precedencia — un conflicto de evaluador mantiene 422 CONFLICTO_NO_REQUIERE_DELEGACION aunque el delegado propuesto tenga conflicto.
    [Fact]
    public async Task AsignarDelegado_CuandoConflictoEsDeEvaluadorYDelegadoTieneConflicto_MantieneNoRequiereDelegacionYNoPersiste()
    {
        // Arrange (Stubs de conflicto de evaluador + Mocks de salida)
        var delegadoConConflicto = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.DeEvaluador();
        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoConConflicto, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(true);
        var uow = Substitute.For<IUnitOfWork>();
        var publicador = Substitute.For<IPublicadorAuditoria>();
        var sut = CrearSut(conflictoRepo: conflictoRepo, publicadorAuditoria: publicador, uow: uow);

        // Act
        var accion = () => sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, delegadoConConflicto, TipoDelegado.Coordinador),
            CancellationToken.None);

        // Assert
        var ex = (await accion.Should().ThrowAsync<ConflictoNoRequiereDelegacionException>()).Which;
        ex.Codigo.Should().Be(ConflictoNoRequiereDelegacionException.CodigoError);
        ex.EstadoHttp.Should().Be(422);
        await uow.DidNotReceiveWithAnyArgs().GuardarCambiosAsync(default);
        await publicador.DidNotReceiveWithAnyArgs().PublicarDelegadoConflictoAsignadoAsync(default!, default);
    }

    // HU 39.2 (RF-39 / RF-35): Un fallo del publicador de auditoría tras el commit no revierte la delegación y registra el error en log.
    [Fact]
    public async Task AsignarDelegado_CuandoPublicadorAuditoriaFalla_ConservaDelegacionYRegistraError()
    {
        // Arrange (Stubs de lectura y fallo del publicador + Mocks de salida)
        var direccionId = UuidV7.Nuevo();
        var delegadoId = UuidV7.Nuevo();
        var conflicto = ConflictoInteresMother.DeCoordinador();
        var errorTransporte = new InvalidOperationException("Transporte no disponible.");

        var conflictoRepo = Substitute.For<IConflictoInteresRepository>();
        conflictoRepo.ObtenerParaActualizarPorIdAsync(conflicto.Id, Arg.Any<CancellationToken>())
            .Returns(conflicto);
        conflictoRepo.ExisteAsync(delegadoId, conflicto.PostulacionId, Arg.Any<CancellationToken>())
            .Returns(false);

        var publicador = Substitute.For<IPublicadorAuditoria>();
        publicador.PublicarDelegadoConflictoAsignadoAsync(
                Arg.Any<EventoDelegadoConflictoAsignado>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(errorTransporte);

        var registradorFallo = Substitute.For<IRegistradorFalloAuditoria>();
        var uow = Substitute.For<IUnitOfWork>();
        var sut = CrearSut(
            usuario: ResultadoConsolidadoMother.UsuarioAutenticado(direccionId),
            conflictoRepo: conflictoRepo,
            publicadorAuditoria: publicador,
            registradorFallo: registradorFallo,
            uow: uow);

        // Act
        var dto = await sut.HandleAsync(
            new AsignarDelegadoConflictoInteresCommand(conflicto.PostulacionId, conflicto.Id, delegadoId, TipoDelegado.Direccion),
            CancellationToken.None);

        // Assert
        dto.EstadoSeguimiento.Should().Be("DELEGADO");
        dto.UsuarioReemplazoDelegadoId.Should().Be(delegadoId);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
        registradorFallo.Received(1).RegistrarErrorPublicacion(
            EventoDelegadoConflictoAsignado.NombreAccion,
            conflicto.Id,
            errorTransporte);
    }
}

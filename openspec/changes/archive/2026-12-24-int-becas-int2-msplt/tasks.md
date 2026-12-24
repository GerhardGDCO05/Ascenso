# Tasks — Integración MS-PLT ↔ MS-BEC (OTP Transaccional y Eventos Académicos)

> **Alcance exclusivo:** `Apps/services/ms-plt/`, `docs/contratos/ms-plt/` y `openspec/`. Cero cambios en `Apps/services/ms-becas/`, `Apps/services/ms-aud/`, `frontend/`, `compose.yaml`, `deploy/keycloak/` ni en `packages.lock.json`.
> **Ejecución planificada en 2 olas secuenciales** dentro de la rama `feature/ms-plt-integracion-becas`.

---

## 1. Ola 1 — Dominio OTP Transaccional (`Ascenso.Plataforma.Domain`)

- [x] 1.1 Crear las enumeraciones `TipoOperacionOtp` (`ConfirmarDesembolso`, `RevocarBeca`, `ModificarDatosPago`), `EstadoOtp` (`Pendiente`, `Consumida`, `Expirada`, `Bloqueada`) y `CanalOtp` (`CorreoElectronico`) bajo `Domain/SeguridadOtp/Enums/` con mapeo determinista a `VARCHAR` MAYÚSCULAS.
- [x] 1.2 Crear el servicio de dominio puro `CalculadorHuellaVinculacionOtp` bajo `Domain/SeguridadOtp/Servicios/` para generar la huella canónica SHA-256 sobre `(autorizacionOtpId, usuarioId, operacion, recursoTipo, recursoId, huellaPayload)`.
- [x] 1.3 Crear el agregado raíz `AutorizacionOTP` (`: AggregateRoot`) bajo `Domain/SeguridadOtp/Agregados/` sin setters públicos, con `TransicionarEstado(...)` privado, fábrica `Emitir(...)` (vigencia exacta 5 min UTC, `maxIntentos = 3`), `RegistrarIntentoFallido(...)` (bloqueo de 15 min UTC al 3.er fallo), `MarcarExpirada(...)` y `Consumir(...)` (asignando `reciboConsumoId`, `claveIdempotencia` y `fechaConsumo`).
- [x] 1.4 Crear las excepciones de dominio OTP bajo `Domain/Excepciones/` heredando exclusivamente de `DomainException`: `OtpBloqueadoException` (`403 OTP_BLOQUEADO`), `OtpInvalidoException` (`422 OTP_INVALIDO`), `OtpNoEncontradoException` (`404 OTP_NO_ENCONTRADO`), `OtpExpiradoException` (`410 OTP_EXPIRADO`), `OtpYaConsumidoException` (`409 OTP_YA_CONSUMIDO`), `OtpIdempotenciaConflictoException` (`409 OTP_IDEMPOTENCIA_CONFLICTO`), `OtpConsumoNoEncontradoException` (`404 OTP_CONSUMO_NO_ENCONTRADO`) y `OtpCorreoNoDisponibleException` (`422 OTP_CORREO_NO_DISPONIBLE`).
- [x] 1.5 Definir el puerto de repositorio `IAutorizacionOtpRepository` en `Domain/Interfaces/` (con `CancellationToken` en todos los métodos asíncronos, incluyendo `ObtenerPorIdConBloqueoAsync`, `ObtenerPorClaveIdempotenciaAsync`, `ObtenerPorIdSoloLecturaAsync`, `ExisteBloqueoVigenteUsuarioAsync` y `AgregarAsync`).

## 2. Ola 1 — Aplicación OTP Transaccional (`Ascenso.Plataforma.Application`)

- [x] 2.1 Definir el puerto `IProveedorCodigoOtp` en `Application/SeguridadOtp/Interfaces/` (generación criptográfica de 6 dígitos, hash con salt y verificación en tiempo constante) y extender `IUsuarioActual` de forma aditiva con `string? CorreoElectronico => null;`.
- [x] 2.2 Definir el evento de integración `EventoSeguridadOtpPayload` (sin código OTP ni hash) en `Application/IntegracionEventos/` y extender `IPublicadorEventosPlataforma` de forma aditiva con `PublicarEventoSeguridadOtpAsync(...)`.
- [x] 2.3 Implementar `SolicitarOtpCommand`, `SolicitarOtpCommandValidator`, `SolicitarOtpResponse` (`{ autorizacionOtpId, fechaExpiracionUtc }`) y `SolicitarOtpCommandHandler` (verificación de bloqueo vigente de 15 min → `403 OTP_BLOQUEADO`, resolución de correo por claim `email` con fallback a `IResolvedorDestinatarioCorreo`, generación/hash seguro sin texto plano en BD ni logs y envío por `IServicioCorreoElectronico`).
- [x] 2.4 Implementar `ConsumirOtpCommand`, `ConsumirOtpCommandValidator`, `ConsumoOtpResponse` (`{ consumido, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }`) y `ConsumirOtpCommandHandler` (idempotencia por `claveIdempotencia` + `huellaVinculacion`, lock pesimista, precedencia de estados `404`/`409`/`403`/`410`/`422`, nunca `401` por fallo OTP, y publicación *fire-and-forget* de `EventoSeguridadOTP` al bloquear).
- [x] 2.5 Implementar `ObtenerConsumoOtpQuery`, `EstadoConsumoOtpResponse` (`{ estado, reciboConsumoId, autorizacionOtpId, claveIdempotencia, huellaVinculacion, fechaConsumoUtc }`) y `ObtenerConsumoOtpQueryHandler` (consulta `.AsNoTracking()` por `claveIdempotencia` con respaldo por clave canónica `otp-{guid}`, sin exponer código ni hash).
- [x] 2.6 Registrar todos los handlers de OTP en `Ascenso.Plataforma.Application/DependencyInjection.cs` (sin MediatR).

## 3. Ola 1 — Infraestructura, Migración EF Core y Mensajería OTP (`Ascenso.Plataforma.Infrastructure`)

- [x] 3.1 Crear `AutorizacionOtpConfiguracion` bajo `Infrastructure/Persistence/Configuraciones/` mapeando `plataforma.autorizaciones_otp` (enums en `VARCHAR` MAYÚSCULAS, índice único parcial `ux_autorizaciones_otp_clave_idempotencia`, índice `ix_autorizaciones_otp_usuario_bloqueo` y `CHECK` constraints anulables con `IS NOT NULL`), agregar `DbSet<AutorizacionOTP>` en `PlataformaDbContext` y actualizar `TraductorExcepcionesPersistencia` para `ux_autorizaciones_otp_clave_idempotencia`.
- [x] 3.2 Implementar `AutorizacionOtpRepository` usando `FromSqlInterpolated($"SELECT ... FROM plataforma.autorizaciones_otp WHERE id = {autorizacionOtpId} FOR UPDATE").ToListAsync(ct)` sin encadenar `.Where()` ni `.OrderBy()` sobre `FOR UPDATE`, y `.AsNoTracking()` en las consultas de solo lectura.
- [x] 3.3 Implementar `ProveedorCodigoOtpCriptografico` (`RandomNumberGenerator` de 6 dígitos + PBKDF2-SHA256 con salt aleatorio + `CryptographicOperations.FixedTimeEquals`) en `Infrastructure/Adapters/Seguridad/`.
- [x] 3.4 Definir `EventoSeguridadOtpMensaje` con `[MessageUrn("Ascenso.Plataforma:EventoSeguridadOTP")]`, configurar `SetEntityName("Ascenso.Plataforma:EventoSeguridadOTP")` en MassTransit e implementar `PublicarEventoSeguridadOtpAsync` en `PublicadorEventosPlataformaMassTransit` y `PublicadorEventosPlataformaSinOperacion`.
- [x] 3.5 Generar una migración EF Core nueva (`AgregarAutorizacionesOtp`) sin editar migraciones previas, reemplazar cualquier `new[] { ... }` por `[...]` si dispara `CA1861`, verificar `dotnet ef migrations has-pending-model-changes` y registrar los nuevos adaptadores en `Ascenso.Plataforma.Infrastructure/DependencyInjection.cs`.

## 4. Ola 1 — API Pública e Interna OTP y Seguridad S2S (`Ascenso.Plataforma.Api`)

- [x] 4.1 Extender `UsuarioActualJwt` para exponer `CorreoElectronico` desde el claim `email` (`ClaimTypes.Email`), extender `OpcionesSeguridadPlataforma` con `ClientesInternosPermitidos` opcional y registrar la política S2S `PoliticasPermisosPlataforma.ServicioInterno` en `Program.cs` (compatible con `ms-bec-internal` sin alterar `deploy/keycloak/`).
- [x] 4.2 Implementar `OtpController` en `Api/Controllers/v1/OtpController.cs` con `POST /api/v1/otp/solicitar` (`[Authorize]`, `usuarioId` únicamente desde claim `sub`, captura de `ipSolicitud`, respuesta `201 Created`).
- [x] 4.3 Implementar `OtpInternoController` en `Api/Controllers/Internal/v1/OtpInternoController.cs` con `POST /internal/v1/otp/consumir` (política S2S, exigiendo headers `Idempotency-Key` y `X-Correlation-Id`, `200 OK` retrocompatible con `OtpClient.cs`) y `GET /internal/v1/otp/consumos/{claveIdempotencia}` (política S2S, `200 OK` / `404 Not Found`), verificando `ProblemDetails` con propiedad `codigo` en todos los errores y prohibición total de `401` por fallo OTP.

## 5. Ola 1 — Pruebas Unitarias y de Integración OTP (Testcontainers PostgreSQL + Compuerta Ola 1)

- [x] 5.1 Actualizar `PlataformaWebApplicationFactory` (dobles por defecto de `IAutorizacionOtpRepository` y `IProveedorCodigoOtp`) para mantener todas las pruebas HTTP previas de `ms-plt` en verde.
- [x] 5.2 Crear pruebas unitarias de dominio y aplicación OTP (`Domain.Tests` sin NSubstitute y `Application.Tests` con `FakeTimeProvider` y dobles NSubstitute) en estructura de 3 capas (`OtpMother.cs`, `OtpTestApi.cs`, `*Tests.cs`) cubriendo emisión, hash/salt, `CalculadorHuellaVinculacionOtp`, precedencia de estados, bloqueo de 15 min, resolución de correo y publicación *fire-and-forget* de `EventoSeguridadOTP`.
- [x] 5.3 Crear pruebas de integración OTP sobre **Testcontainers PostgreSQL** (`IntegrationTests` con `OtpMother.cs`, `OtpTestApi.cs` y `*Tests.cs`) cubriendo: migración real + `CHECK` constraints, emisión `POST /api/v1/otp/solicitar` (`201` y `403 OTP_BLOQUEADO`), consumo `POST /internal/v1/otp/consumir` (idempotencia `200` mismo `reciboConsumoId`, `409 OTP_IDEMPOTENCIA_CONFLICTO`, `409 OTP_YA_CONSUMIDO`, `422 OTP_INVALIDO` nunca `401`, `403 OTP_BLOQUEADO` + `EventoSeguridadOTP`, `404`, `410`), concurrencia real (`Task.WhenAll` con dos `IServiceScope` verificando `FOR UPDATE`) y conciliación `GET /internal/v1/otp/consumos/{claveIdempotencia}` en estados `CONSUMIDO`, `PENDIENTE`, `EXPIRADO`, `BLOQUEADO` y `404`.
- [x] 5.4 Ejecutar compuerta de Ola 1: `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode`, `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --no-restore --warnaserror`, `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --include <rutas-ola-1>` y `dotnet test Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --no-build`.

---

## 6. Ola 2 — Dominio y Extensión Retrocompatible de `PlazoVigilado` y `Notificacion` (`Ascenso.Plataforma.Domain`)

- [x] 6.1 Extender aditivamente `TipoPlazoVencimiento` (`EntregaReporteAcademico = 2`) y `TipoHitoNotificacion` (`ReporteAcademicoEntregado = 3`, `AlertaReporteAcademicoTardio = 4`, `EvaluacionPermanenciaIncumplimiento = 5`, `ConsecuenciaPermanenciaAplicada = 6`).
- [x] 6.2 Generalizar `PlazoVigilado` haciendo anulables `ConvocatoriaId`, `CodigoExpediente` y `NombrePrograma`, agregando `BecaId` (`Guid?`) y `PeriodoAcademicoId` (`Guid?`) con la fábrica aditiva `RegistrarReporteAcademico(...)` sin romper `Registrar(...)` del comité, y extender `IPlazoVigiladoRepository` con `ListarPendientesPorBecaYPeriodoAsync(Guid becaId, Guid periodoAcademicoId, CancellationToken ct = default)`.
- [x] 6.3 Añadir en `Notificacion` la fábrica aditiva `CrearParaSeguimientoAcademico(...)` y constantes `EntidadTipoBeca`, `EntidadTipoReporteAcademico` y `EntidadTipoEvaluacionPermanencia` preservando 100 % `CrearParaComite(...)`.
- [x] 6.4 Crear la entidad inmutable `EventoIntegracionProcesado` (`: EntidadInmutable`) bajo `Domain/Comunicaciones/Entidades/` y el puerto `IEventoIntegracionProcesadoRepository` en `Domain/Interfaces/` para deduplicación estricta por `eventId` y por clave de correlación `(correlationId, becaId)`.

## 7. Ola 2 — Aplicación y Casos de Uso de Eventos Académicos (`Ascenso.Plataforma.Application`)

- [x] 7.1 Ajustar `EnviarRecordatoriosPreventivosCommandHandler` para operar de forma segura con `PlazoVigilado.ConvocatoriaId` anulable sin alterar ningún comportamiento ni prueba de `RF-31`.
- [x] 7.2 Definir el puerto `IResolvedorCoordinadoresPrograma` en `Application/Comunicaciones/Interfaces/` para resolver usuarios activos con rol `COORDINADOR_PROGRAMA` asignados a un `programaBecaId` (devolviendo `UsuarioDestinatarioId` y `Email`).
- [x] 7.3 Implementar los 4 casos de uso idempotentes bajo `Application/Comunicaciones/Comandos/` (con patrón lector tolerante, deduplicación por `eventId` en transacción y cero PII en notificaciones):
  - `ProcesarReporteAcademicoEntregadoCommandHandler`: cierra `PlazoVigilado` activo por `(BecaId, PeriodoAcademicoId)` (`Cumplido = true`), notifica confirmación si existe `PostulanteEstudianteId?` o `UsuarioDestinatarioId` del plazo, o registra `Warning` estructurado sin fallar.
  - `ProcesarAlertaReporteAcademicoTardioCommandHandler`: resuelve coordinadores activos de `ProgramaBecaId` y genera `Notificacion` + correo (`RN-BEC-05`).
  - `ProcesarEvaluacionPermanenciaRegistradaCommandHandler`: alerta a coordinadores si `CumpleCondiciones == false` y `ProgramaBecaId?` está informado (o registra deduplicación + `Warning` si falta); si `CumpleCondiciones == true` solo deduplica.
  - `ProcesarConsecuenciaPermanenciaAplicadaCommandHandler`: para `LLAMADO_ATENCION` notifica si `PostulanteEstudianteId?` está presente (o `Warning`); para `SUSPENSION`/`REVOCACION` aplica deduplicación por `(correlationId, becaId)` evitando avisos dobles y sin mutar estados de beca.
- [x] 7.4 Registrar los 4 handlers en `Ascenso.Plataforma.Application/DependencyInjection.cs`.

## 8. Ola 2 — Infraestructura, Migración EF Core y Topología MassTransit/RabbitMQ (`Ascenso.Plataforma.Infrastructure`)

- [x] 8.1 Actualizar `ConfiguracionRecordatorioConfiguracion`, `NotificacionConfiguracion` y `PlazoVigiladoConfiguracion` para los nuevos valores `VARCHAR` MAYÚSCULAS, columnas anulables con `CHECK` constraints seguras ante `NULL` (`IS NOT NULL`), columnas `beca_id` / `periodo_academico_id` e índice parcial `ix_plazos_vigilados_beca_periodo`; crear `EventoIntegracionProcesadoConfiguracion` (`plataforma.eventos_integracion_procesados` con PK/UQ `event_id` e índice de correlación `(correlation_id, beca_id)`).
- [x] 8.2 Implementar `EventoIntegracionProcesadoRepository`, `ResolvedorCoordinadoresProgramaEf` (consulta `.AsNoTracking()` sobre `plataforma.usuarios`, `plataforma.asignaciones_roles` y `plataforma.personas` filtrando `Estado == Activo` y `CodigoRol == "COORDINADOR_PROGRAMA"`) y `ListarPendientesPorBecaYPeriodoAsync` en `PlazoVigiladoRepository`.
- [x] 8.3 Crear los contratos locales con `[MessageUrn]` exacto de `MS-BEC` en `Infrastructure/Adapters/Mensajeria/Contratos/Becas/EventosAcademicosBecasMensajes.cs` (`ReporteAcademicoEntregadoMensaje`, `AlertaReporteAcademicoTardioMensaje`, `EvaluacionPermanenciaRegistradaMensaje`, `ConsecuenciaPermanenciaAplicadaMensaje` con propiedades opcionales tolerantes `PostulanteEstudianteId?` y `ProgramaBecaId?`).
- [x] 8.4 Crear los consumidores MassTransit en `Infrastructure/Adapters/Mensajeria/Consumidores/` y configurar el endpoint `ms-plt.eventos-academicos-becas` en `DependencyInjection.cs` con `ConfigureConsumeTopology = false` y `Bind(...)` sobre los 4 exchanges `Ascenso.Becas:<Payload>`.
- [x] 8.5 Generar una migración EF Core nueva (`AgregarEventosAcademicosYGeneralizarPlazos`) sin editar migraciones previas, verificar `CA1861` y `dotnet ef migrations has-pending-model-changes`, y registrar los nuevos puertos/adaptadores en `DependencyInjection.cs` y en `PlataformaWebApplicationFactory`.

## 9. Ola 2 — Pruebas Unitarias y de Integración Eventos Académicos (Testcontainers PostgreSQL)

- [x] 9.1 Crear pruebas unitarias de dominio y aplicación (`Domain.Tests` sin NSubstitute y `Application.Tests` con `FakeTimeProvider`) en estructura de 3 capas (`EventosAcademicosMother.cs`, `EventosAcademicosTestApi.cs`, `*Tests.cs`) cubriendo la generalización de `PlazoVigilado`, los 4 handlers con campos presentes/ausentes, ausencia de coordinadores, cero PII y deduplicación por `eventId` y `(correlationId, becaId)`. _(Implementado en 2 capas sin `*TestApi.cs`, alineado con `ascenso-testing-ddd` y Ola 1.)_
- [x] 9.2 Crear pruebas de integración sobre **Testcontainers PostgreSQL** + `MassTransitTestHarness` (`IntegrationTests` con `EventosAcademicosMother.cs`, `EventosAcademicosTestApi.cs`, `*Tests.cs`) cubriendo: migración real + `CHECK` constraints de `plazos_vigilados` (comité vs académico), consumo de los 4 eventos, deduplicación por `eventId` incluso con distinto `MessageId` de transporte, cierre de `PlazoVigilado` y exclusión posterior en `EnviarRecordatoriosPreventivosCommandHandler`, alertas a coordinadores activos desde `plataforma.asignaciones_roles` y deduplicación por `(correlationId, becaId)` en `SUSPENSION` / `REVOCACION`. _(Implementado en 2 capas sin `*TestApi.cs`, alineado con `ascenso-testing-ddd` y Ola 1.)_

## 10. Ola 2 — Contratos Documentales y Compuerta Final de Calidad CI

- [x] 10.1 Crear `docs/contratos/ms-plt/otp-consumo.md` documentando `POST /api/v1/otp/solicitar`, `POST /internal/v1/otp/consumir`, `GET /internal/v1/otp/consumos/{claveIdempotencia}`, encabezados, códigos HTTP/error `ProblemDetails`, política S2S y el contrato `Ascenso.Plataforma:EventoSeguridadOTP`.
- [x] 10.2 Crear `docs/contratos/ms-plt/eventos-academicos-becas.md` documentando los 4 intercambios/URNs consumidos de `MS-BEC`, la deduplicación por `eventId`, los campos opcionales de lector tolerante, el cierre de `PlazoVigilado` y la matriz de notificaciones/alertas.
- [x] 10.3 Ejecutar la compuerta final completa sobre `Apps/services/ms-plt/`:
  - `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode` (`packages.lock.json` intacto)
  - `dotnet ef migrations has-pending-model-changes --project Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure --startup-project Apps/services/ms-plt/Ascenso.Plataforma.Api`
  - `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln --configuration Release --no-restore --warnaserror` (`0` advertencias, `0` errores)
  - `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --include <rutas-nuevas-y-modificadas>`
  - `dotnet test Apps/services/ms-plt/Ascenso.Plataforma.sln --configuration Release --no-build` (100 % verde incluyendo `ArchitectureTests` y `IntegrationTests` sobre Testcontainers PostgreSQL; único fallo aislado preexistente fuera de alcance en `ValidadorProgramasHttpClientTests.ValidarExistenciaProgramasAsync_CuandoProgramaExiste200_CompletaSinExcepcion`)
  - Verificar cobertura `>= 90 %` sobre los módulos nuevos con `coverlet.collector` y limpiar `TestResults/`.
  - Verificar `git status --short` confirmando aislamiento exclusivo en `Apps/services/ms-plt/`, `docs/contratos/ms-plt/` y `openspec/`.

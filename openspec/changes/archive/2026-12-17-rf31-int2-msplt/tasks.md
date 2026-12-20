## 1. Grupo 1 — Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests/RF31_ComunicacionComite/`)

- [x] 1.1 Crear enums `TipoPlazoVencimiento` (`EvaluacionComite`), `TipoHitoNotificacion`, `CanalNotificacion`, `PrioridadNotificacion` y `EstadoEnvioNotificacion` en `Domain/Comunicaciones/Enums/`.
- [x] 1.2 Crear excepciones de dominio: `NotificacionNoEncontradaException` (`NOTIFICACION_NO_ENCONTRADA`), `DiasAnticipacionInvalidosException` (`DIAS_ANTICIPACION_INVALIDOS`) y `NotificacionComiteInvalidaException`.
- [x] 1.3 Crear agregado `Notificacion` (`Crear...ParaComite`, `MarcarEnviada`, `MarcarFallida`, `MarcarLeida` con verificación de destinatario) con invariantes: título/mensaje obligatorios, longitudes máximas, sin setters públicos.
- [x] 1.4 Crear agregado `ConfiguracionRecordatorio` (`Crear`, `ActualizarDias`) validando lista no vacía, enteros 1–30, sin duplicados, ordenada descendente; `ExcluirSiCumplido` siempre `true`; valor por defecto `[5, 2]` expuesto como constante de dominio.
- [x] 1.5 Crear entidad `PlazoVigilado` (`Registrar`, `MarcarCumplido` idempotente) con `referenciaId`, `usuarioDestinatarioId`, `programaBecaId`, `convocatoriaId`, `codigoExpediente`, `nombrePrograma`, `fechaLimite` (`DateOnly`).
- [x] 1.6 Crear entidad inmutable `RegistroRecordatorio` (`EntidadInmutable`).
- [x] 1.7 Declarar puertos `INotificacionRepository`, `IConfiguracionRecordatorioRepository`, `IPlazoVigiladoRepository`, `IRegistroRecordatorioRepository` en `Domain/Interfaces/`.
- [x] 1.8 Pruebas de Dominio (AAA, FluentAssertions, `FakeTimeProvider`, fechas literales): invariantes de `Notificacion`, `ConfiguracionRecordatorio` (días válidos/ inválidos), `PlazoVigilado` (cumplido idempotente), `RegistroRecordatorio`, y que `Notificacion` rechaza `MarcarLeida` de un usuario ajeno.
- [x] 1.9 Extender `ArchitectureTests` (sin setters públicos y sin dependencias externas en `Domain/Comunicaciones`).

## 2. Grupo 2 — Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests/RF31_ComunicacionComite/`)

- [x] 2.1 Definir puertos de aplicación: `IServicioCorreoElectronico`, `IResolvedorDestinatarioCorreo` (por `sub` → correo + estado activo) y opciones `OpcionesComunicaciones` (URL base y rutas de rúbrica/formulario).
- [x] 2.2 Crear contratos de eventos consumidos (`EvaluadoresAsignadosAPostulacionPayload`, `EvaluacionCompletadaPayload`, `AsignacionEvaluacionDesasignadaPorConflictoPayload`) sobre `EventoIntegracion<T>` en `Application/IntegracionEventos/`.
- [x] 2.3 Crear `ConstructorMensajeComite` (título/mensaje/URLs de asignación y de recordatorio; solo `codigoExpediente`, programa, fecha límite, conteo y enlaces).
- [x] 2.4 `NotificarAsignacionEvaluadoresCommand` + Handler + Validator: agrupa por evaluador, registra `PlazoVigilado` idempotente, crea una `Notificacion` por evaluador, persiste en transacción y envía correo tras el commit (fallo SMTP ⇒ `Fallida`, sin excepción).
- [x] 2.5 `MarcarPlazoComiteCumplidoCommand` + Handler (evaluación completada y desasignación por conflicto; no-op si el plazo no existe).
- [x] 2.6 `EnviarRecordatoriosPreventivosCommand` + Handler: barrido de pendientes, configuración efectiva (persistida o `[5,2]`, respetando `activo`), agrupación por `(usuario, programa, convocatoria, fechaLimite)`, idempotencia con `RegistroRecordatorio` único, no-op ante violación única concurrente; devuelve resumen.
- [x] 2.7 `ConfigurarRecordatoriosComiteCommand` (+Handler/Validator, valida programa con `IValidadorProgramasClient`) y `ObtenerConfiguracionRecordatoriosComiteQuery` (+Handler).
- [x] 2.8 `ListarMisNotificacionesQuery` (paginada, `soloNoLeidas`, tamaño máx. 50) y `MarcarNotificacionLeidaCommand` (404 si ajena/inexistente), con DTOs y mapeadores.
- [x] 2.9 Registrar handlers y validadores en `DependencyInjection.AgregarAplicacionPlataforma`.
- [x] 2.10 Pruebas de Aplicación (Fakes/Stubs/Spies, NSubstitute 6.2.0, `FakeTimeProvider`): asignación agrupada (3+1 expedientes), reasignación, reentrega, sin PII en el mensaje, evaluador sin correo, plazo cumplido parcial (2 de 3 pendientes), evaluador sin pendientes, día no configurado, programa sin configuración (`[5,2]`), configuración inactiva, idempotencia del registro, concurrencia (conflicto único ⇒ no-op), configuración válida/ inválida/ programa inexistente, bandeja propia y notificación ajena.

## 3. Grupo 3 — Infraestructura (`Ascenso.Plataforma.Infrastructure` + `IntegrationTests/RF31_ComunicacionComite/`)

- [x] 3.1 Agregar `Hangfire`, `Hangfire.AspNetCore`, `Hangfire.PostgreSql` a `Directory.Packages.props` (1.8.25 / 1.8.25 / 1.21.1, igual que `ms-prg`) y referencias en csproj; `MassTransit.EntityFrameworkCore` en Infrastructure; regenerar `packages.lock.json` con `dotnet restore ... --force-evaluate`.
- [x] 3.2 Configuraciones EF Core (`NotificacionConfiguracion`, `ConfiguracionRecordatorioConfiguracion` con `integer[]`, `PlazoVigiladoConfiguracion`, `RegistroRecordatorioConfiguracion`), `DbSet` en `PlataformaDbContext` y entidades de Inbox/Outbox de MassTransit; índices únicos y de consulta de D2; enums como `VARCHAR` en mayúsculas.
- [x] 3.3 Repositorios `NotificacionRepository`, `ConfiguracionRecordatorioRepository`, `PlazoVigiladoRepository`, `RegistroRecordatorioRepository` y resolvedor de destinatario (`Usuario.KeycloakSubjectId` con respaldo por `Id`, `Persona.Email`, solo `Activo`); registro en `DependencyInjection`.
- [x] 3.4 Migración EF Core `AgregarComunicacionComite` (`dotnet ef migrations add`) + snapshot, revisada manualmente (sin cambios en tablas existentes).
- [x] 3.5 Adaptador de correo: `OpcionesSmtp`, `ServicioCorreoSmtp`, `ServicioCorreoSinOperacion`; registro condicionado a `Smtp:Habilitado` (por defecto `false`).
- [x] 3.6 Consumidores MassTransit (`EvaluadoresAsignadosAPostulacionConsumidor`, `EvaluacionCompletadaConsumidor`, `AsignacionEvaluacionDesasignadaPorConflictoConsumidor`) con Idempotent Inbox sobre PostgreSQL, registrados solo con `Mensajeria:Habilitada=true`.
- [x] 3.7 `EnviarRecordatoriosPreventivosJob` en `Infrastructure/Trabajos/` que delega en `EnviarRecordatoriosPreventivosCommandHandler` (cola `background-low`).
- [x] 3.8 Pruebas de integración PostgreSQL real (Testcontainers, `PostgreSqlFixture` existente): mapeo y unicidad de las 4 tablas, índice único de `RegistroRecordatorio` bajo concurrencia, repositorios, resolvedor de correo, migración aplicable desde cero.
- [x] 3.9 Pruebas con `MassTransit.TestFramework` + PostgreSQL: consumo de los 3 eventos, deduplicación por `eventId`/`MessageId`, evento repetido sin duplicar `Notificacion`.
- [x] 3.10 Pruebas del adaptador SMTP (construcción del mensaje y servidor SMTP falso en proceso), del fallback sin operación y del job (invoca el handler una vez).

## 4. Grupo 4 — API REST + OpenAPI + CI (`Ascenso.Plataforma.Api` + `IntegrationTests/RF31_ComunicacionComite/`)

- [x] 4.1 `ConfiguracionHangfire.cs` (`AgregarHangfirePlataforma`/`UsarHangfirePlataforma`, `Hangfire:Habilitado`, cola `background-low`, job recurrente con cron `Hangfire:CronRecordatoriosPreventivos`) invocado desde `Program.cs`.
- [x] 4.2 Política `AtencionPostulaciones` en `PoliticasPermisosPlataforma` (permiso existente `mensajeria:atender_postulaciones`) registrada en `Program.cs`; sin tocar `CatalogoRbacSistema`.
- [x] 4.3 `ConfiguracionRecordatoriosController` (`GET`/`PUT` por programa) con PBAC + `FiltroSegundoFactorRequerido` y `ProducesResponseType` (200/400/401/403/404).
- [x] 4.4 `NotificacionesController` (`GET mias`, `POST {id}/lectura`) con autenticación + 2FA, filtrado por `IUsuarioActual.UsuarioId`; `[FromBody]`/query como `record` de solicitud.
- [x] 4.5 Mapear nuevas excepciones en `ManejadorExcepcionesDominio` (`400`/`404`) y actualizar `appsettings.json` (`Smtp`, `Hangfire`, `Comunicaciones`, todo deshabilitado/neutro por defecto).
- [x] 4.6 Auditoría de fábricas de pruebas: revisar **todas** las `WebApplicationFactory<Program>`, `IClassFixture`, `ConfigureTestServices`/`WithWebHostBuilder` de `IntegrationTests` (`PlataformaWebApplicationFactory`, `SwaggerApiTests`, `EnsambladoApiTests`, `SeguridadPlataformaTests`, controladores) y registrar los dobles de las nuevas dependencias; `Hangfire:Habilitado=false` y `Smtp:Habilitado=false` en tests.
- [x] 4.7 Pruebas HTTP: PBAC (403 sin permiso), 2FA (401), configuración válida/inválida/404 de programa, bandeja propia, notificación ajena `404`, ausencia de roles quemados, esquema OpenAPI sin errores `500`.
- [x] 4.8 Verificar los 5 pasos de `.github/workflows/ci-cd.yml` (`restore --locked-mode`, `build -c Release --warnaserror`, `format --verify-no-changes`, pruebas no-integración, pruebas de integración), cobertura ≥ 90 % y `dotnet format --include` solo sobre archivos tocados; `git diff --check` y `openspec validate rf31-int2-msplt --strict`.
- [x] 4.9 Reportar fábricas auditadas y conteos exactos de pruebas; marcar RF-31 en `openspec/roadmaps/por_integrante.md` y `por_microservicio.md` solo al cierre (Fase 3).

## Correcciones de Auditoría

- [x] A.1 Limpiar `ChangeTracker` tras rollback en `PlataformaDbContext.EjecutarEnTransaccionAsync` para que un conflicto de unicidad en un grupo de `EnviarRecordatoriosPreventivosCommandHandler` no envenene los grupos restantes del lote, y cubrir con prueba de integración PostgreSQL real.
- [x] A.2 Garantizar acotación segura de longitud (`LongitudMaximaTitulo = 200`, `LongitudMaximaMensaje = 2000`) en `ConstructorMensajeComite` ante nombres de programa extensos o lotes grandes de expedientes, preservando fecha límite y URL, con pruebas unitarias.
- [x] A.3 Agregar logging estructurado en `ServicioCorreoSmtp` ante fallo de envío SMTP (sin contraseña ni PII) y en `EvaluacionCompletadaConsumidor` / `AsignacionEvaluacionDesasignadaPorConflictoConsumidor` ante plazos desconocidos/no-op (`design.md` D3/D4).
- [x] A.4 Mover `DetalleDestinatarioSinCorreo` y `CalcularPrioridadRecordatorio` a `Notificacion`, `CorrespondeEnviarRecordatorio` a `ConfiguracionRecordatorio`, agregar lectura `.AsNoTracking()` (`ObtenerSoloLecturaPorProgramaYTipoAsync`) para `ObtenerConfiguracionRecordatoriosComiteQueryHandler` y reutilizar conversores de `CanalNotificacion` en `NotificacionConfiguracion`.
- [x] A.5 Corregir anti-patrones de `ascenso-testing-ddd` en `RF31_ComunicacionComite/`: extraer `try-catch` y servidor SMTP (`while`/`if`) fuera de los métodos `[Fact]`, dividir tests unitarios con múltiples `Act`/reglas, afinar `Arg.Is<ConfiguracionRecordatorio>` en `Received(1)`, reutilizar `FakeTimeProvider` compartido y validar `codigo = "SEGUNDO_FACTOR_REQUERIDO"` en bandeja sin 2FA.

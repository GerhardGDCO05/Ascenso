## 1. Grupo 1 — Dominio (`Ascenso.Plataforma.Domain` + `Domain.Tests/RF31_ComunicacionComite/`)

- [ ] 1.1 Crear enums `TipoPlazoVencimiento` (`EvaluacionComite`), `TipoHitoNotificacion`, `CanalNotificacion`, `PrioridadNotificacion` y `EstadoEnvioNotificacion` en `Domain/Comunicaciones/Enums/`.
- [ ] 1.2 Crear excepciones de dominio: `NotificacionNoEncontradaException` (`NOTIFICACION_NO_ENCONTRADA`), `DiasAnticipacionInvalidosException` (`DIAS_ANTICIPACION_INVALIDOS`) y `NotificacionComiteInvalidaException`.
- [ ] 1.3 Crear agregado `Notificacion` (`Crear...ParaComite`, `MarcarEnviada`, `MarcarFallida`, `MarcarLeida` con verificación de destinatario) con invariantes: título/mensaje obligatorios, longitudes máximas, sin setters públicos.
- [ ] 1.4 Crear agregado `ConfiguracionRecordatorio` (`Crear`, `ActualizarDias`) validando lista no vacía, enteros 1–30, sin duplicados, ordenada descendente; `ExcluirSiCumplido` siempre `true`; valor por defecto `[5, 2]` expuesto como constante de dominio.
- [ ] 1.5 Crear entidad `PlazoVigilado` (`Registrar`, `MarcarCumplido` idempotente) con `referenciaId`, `usuarioDestinatarioId`, `programaBecaId`, `convocatoriaId`, `codigoExpediente`, `nombrePrograma`, `fechaLimite` (`DateOnly`).
- [ ] 1.6 Crear entidad inmutable `RegistroRecordatorio` (`EntidadInmutable`).
- [ ] 1.7 Declarar puertos `INotificacionRepository`, `IConfiguracionRecordatorioRepository`, `IPlazoVigiladoRepository`, `IRegistroRecordatorioRepository` en `Domain/Interfaces/`.
- [ ] 1.8 Pruebas de Dominio (AAA, FluentAssertions, `FakeTimeProvider`, fechas literales): invariantes de `Notificacion`, `ConfiguracionRecordatorio` (días válidos/ inválidos), `PlazoVigilado` (cumplido idempotente), `RegistroRecordatorio`, y que `Notificacion` rechaza `MarcarLeida` de un usuario ajeno.
- [ ] 1.9 Extender `ArchitectureTests` (sin setters públicos y sin dependencias externas en `Domain/Comunicaciones`).

## 2. Grupo 2 — Aplicación (`Ascenso.Plataforma.Application` + `Application.Tests/RF31_ComunicacionComite/`)

- [ ] 2.1 Definir puertos de aplicación: `IServicioCorreoElectronico`, `IResolvedorDestinatarioCorreo` (por `sub` → correo + estado activo) y opciones `OpcionesComunicaciones` (URL base y rutas de rúbrica/formulario).
- [ ] 2.2 Crear contratos de eventos consumidos (`EvaluadoresAsignadosAPostulacionPayload`, `EvaluacionCompletadaPayload`, `AsignacionEvaluacionDesasignadaPorConflictoPayload`) sobre `EventoIntegracion<T>` en `Application/IntegracionEventos/`.
- [ ] 2.3 Crear `ConstructorMensajeComite` (título/mensaje/URLs de asignación y de recordatorio; solo `codigoExpediente`, programa, fecha límite, conteo y enlaces).
- [ ] 2.4 `NotificarAsignacionEvaluadoresCommand` + Handler + Validator: agrupa por evaluador, registra `PlazoVigilado` idempotente, crea una `Notificacion` por evaluador, persiste en transacción y envía correo tras el commit (fallo SMTP ⇒ `Fallida`, sin excepción).
- [ ] 2.5 `MarcarPlazoComiteCumplidoCommand` + Handler (evaluación completada y desasignación por conflicto; no-op si el plazo no existe).
- [ ] 2.6 `EnviarRecordatoriosPreventivosCommand` + Handler: barrido de pendientes, configuración efectiva (persistida o `[5,2]`, respetando `activo`), agrupación por `(usuario, programa, convocatoria, fechaLimite)`, idempotencia con `RegistroRecordatorio` único, no-op ante violación única concurrente; devuelve resumen.
- [ ] 2.7 `ConfigurarRecordatoriosComiteCommand` (+Handler/Validator, valida programa con `IValidadorProgramasClient`) y `ObtenerConfiguracionRecordatoriosComiteQuery` (+Handler).
- [ ] 2.8 `ListarMisNotificacionesQuery` (paginada, `soloNoLeidas`, tamaño máx. 50) y `MarcarNotificacionLeidaCommand` (404 si ajena/inexistente), con DTOs y mapeadores.
- [ ] 2.9 Registrar handlers y validadores en `DependencyInjection.AgregarAplicacionPlataforma`.
- [ ] 2.10 Pruebas de Aplicación (Fakes/Stubs/Spies, NSubstitute 6.2.0, `FakeTimeProvider`): asignación agrupada (3+1 expedientes), reasignación, reentrega, sin PII en el mensaje, evaluador sin correo, plazo cumplido parcial (2 de 3 pendientes), evaluador sin pendientes, día no configurado, programa sin configuración (`[5,2]`), configuración inactiva, idempotencia del registro, concurrencia (conflicto único ⇒ no-op), configuración válida/ inválida/ programa inexistente, bandeja propia y notificación ajena.

## 3. Grupo 3 — Infraestructura (`Ascenso.Plataforma.Infrastructure` + `IntegrationTests/RF31_ComunicacionComite/`)

- [ ] 3.1 Agregar `Hangfire`, `Hangfire.AspNetCore`, `Hangfire.PostgreSql` a `Directory.Packages.props` (1.8.25 / 1.8.25 / 1.21.1, igual que `ms-prg`) y referencias en csproj; `MassTransit.EntityFrameworkCore` en Infrastructure; regenerar `packages.lock.json` con `dotnet restore ... --force-evaluate`.
- [ ] 3.2 Configuraciones EF Core (`NotificacionConfiguracion`, `ConfiguracionRecordatorioConfiguracion` con `integer[]`, `PlazoVigiladoConfiguracion`, `RegistroRecordatorioConfiguracion`), `DbSet` en `PlataformaDbContext` y entidades de Inbox/Outbox de MassTransit; índices únicos y de consulta de D2; enums como `VARCHAR` en mayúsculas.
- [ ] 3.3 Repositorios `NotificacionRepository`, `ConfiguracionRecordatorioRepository`, `PlazoVigiladoRepository`, `RegistroRecordatorioRepository` y resolvedor de destinatario (`Usuario.KeycloakSubjectId` con respaldo por `Id`, `Persona.Email`, solo `Activo`); registro en `DependencyInjection`.
- [ ] 3.4 Migración EF Core `AgregarComunicacionComite` (`dotnet ef migrations add`) + snapshot, revisada manualmente (sin cambios en tablas existentes).
- [ ] 3.5 Adaptador de correo: `OpcionesSmtp`, `ServicioCorreoSmtp`, `ServicioCorreoSinOperacion`; registro condicionado a `Smtp:Habilitado` (por defecto `false`).
- [ ] 3.6 Consumidores MassTransit (`EvaluadoresAsignadosAPostulacionConsumidor`, `EvaluacionCompletadaConsumidor`, `AsignacionEvaluacionDesasignadaPorConflictoConsumidor`) con Idempotent Inbox sobre PostgreSQL, registrados solo con `Mensajeria:Habilitada=true`.
- [ ] 3.7 `EnviarRecordatoriosPreventivosJob` en `Infrastructure/Trabajos/` que delega en `EnviarRecordatoriosPreventivosCommandHandler` (cola `background-low`).
- [ ] 3.8 Pruebas de integración PostgreSQL real (Testcontainers, `PostgreSqlFixture` existente): mapeo y unicidad de las 4 tablas, índice único de `RegistroRecordatorio` bajo concurrencia, repositorios, resolvedor de correo, migración aplicable desde cero.
- [ ] 3.9 Pruebas con `MassTransit.TestFramework` + PostgreSQL: consumo de los 3 eventos, deduplicación por `eventId`/`MessageId`, evento repetido sin duplicar `Notificacion`.
- [ ] 3.10 Pruebas del adaptador SMTP (construcción del mensaje y servidor SMTP falso en proceso), del fallback sin operación y del job (invoca el handler una vez).

## 4. Grupo 4 — API REST + OpenAPI + CI (`Ascenso.Plataforma.Api` + `IntegrationTests/RF31_ComunicacionComite/`)

- [ ] 4.1 `ConfiguracionHangfire.cs` (`AgregarHangfirePlataforma`/`UsarHangfirePlataforma`, `Hangfire:Habilitado`, cola `background-low`, job recurrente con cron `Hangfire:CronRecordatoriosPreventivos`) invocado desde `Program.cs`.
- [ ] 4.2 Política `AtencionPostulaciones` en `PoliticasPermisosPlataforma` (permiso existente `mensajeria:atender_postulaciones`) registrada en `Program.cs`; sin tocar `CatalogoRbacSistema`.
- [ ] 4.3 `ConfiguracionRecordatoriosController` (`GET`/`PUT` por programa) con PBAC + `FiltroSegundoFactorRequerido` y `ProducesResponseType` (200/400/401/403/404).
- [ ] 4.4 `NotificacionesController` (`GET mias`, `POST {id}/lectura`) con autenticación + 2FA, filtrado por `IUsuarioActual.UsuarioId`; `[FromBody]`/query como `record` de solicitud.
- [ ] 4.5 Mapear nuevas excepciones en `ManejadorExcepcionesDominio` (`400`/`404`) y actualizar `appsettings.json` (`Smtp`, `Hangfire`, `Comunicaciones`, todo deshabilitado/neutro por defecto).
- [ ] 4.6 Auditoría de fábricas de pruebas: revisar **todas** las `WebApplicationFactory<Program>`, `IClassFixture`, `ConfigureTestServices`/`WithWebHostBuilder` de `IntegrationTests` (`PlataformaWebApplicationFactory`, `SwaggerApiTests`, `EnsambladoApiTests`, `SeguridadPlataformaTests`, controladores) y registrar los dobles de las nuevas dependencias; `Hangfire:Habilitado=false` y `Smtp:Habilitado=false` en tests.
- [ ] 4.7 Pruebas HTTP: PBAC (403 sin permiso), 2FA (401), configuración válida/inválida/404 de programa, bandeja propia, notificación ajena `404`, ausencia de roles quemados, esquema OpenAPI sin errores `500`.
- [ ] 4.8 Verificar los 5 pasos de `.github/workflows/ci-cd.yml` (`restore --locked-mode`, `build -c Release --warnaserror`, `format --verify-no-changes`, pruebas no-integración, pruebas de integración), cobertura ≥ 90 % y `dotnet format --include` solo sobre archivos tocados; `git diff --check` y `openspec validate rf31-int2-msplt --strict`.
- [ ] 4.9 Reportar fábricas auditadas y conteos exactos de pruebas; marcar RF-31 en `openspec/roadmaps/por_integrante.md` y `por_microservicio.md` solo al cierre (Fase 3).

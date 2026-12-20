# Bitácora de Cierre — `rf31-int2-msplt` (RF-31: Comunicación al Comité Evaluador)

- **Fecha:** 2026-12-17
- **Rama:** `feature/rf31-ms-plt-comunicacion-comite` (basada en `origin/develop`)
- **Microservicio:** `MS-PLT` (`Apps/services/ms-plt/`)
- **Historias cubiertas:** HU 31.1 (notificación agrupada de asignaciones/reasignaciones al comité) y HU 31.2 (recordatorios preventivos agrupados, configuración por programa y bandeja interna)
- **Reglas DDD verificadas:** `RN-PLT-05` (cero PII del postulante), `RN-PLT-06` (idempotencia de recordatorios y exclusión si cumplido), `DEC-08` (comunicación híbrida pragmática: REST interno + MassTransit/RabbitMQ con Idempotent Inbox + Hangfire)

## 1. Resumen de Diseño Implementado

- **Dominio (`Ascenso.Plataforma.Domain/Comunicaciones/`):**
  - Agregados raíz sin setters públicos: `Notificacion` (`CrearParaComite`, `CalcularPrioridadRecordatorio`, `MarcarEnviada`, `MarcarFallida`, `MarcarFallidaPorDestinatarioSinCorreo`, `MarcarLeida` con validación de propietario) y `ConfiguracionRecordatorio` (`Crear`, `ActualizarDias`, `CorrespondeEnviarRecordatorio`, valor por defecto `[5, 2]`, rango 1–30 sin duplicados).
  - Entidades: `PlazoVigilado` (`Registrar`, `MarcarCumplido` idempotente) y `RegistroRecordatorio` (`EntidadInmutable`, clave única por `(tipoPlazo, referenciaId, usuarioDestinatarioId, diasAnticipacion)`).
  - Enums mapeados a `VARCHAR` en MAYÚSCULAS (`TipoPlazoVencimiento`, `TipoHitoNotificacion`, `CanalNotificacion`, `PrioridadNotificacion`, `EstadoEnvioNotificacion`) y excepciones sobre `DomainException` (`DiasAnticipacionInvalidosException` 400, `NotificacionNoEncontradaException` 404, `NotificacionComiteInvalidaException` 400, parámetro opcional `estadoHttp = 400` en `ProgramaNoEncontradoException` preservando compatibilidad 100 % con HU 37.1/37.2).
- **Aplicación (`Ascenso.Plataforma.Application/Comunicaciones/`):**
  - Casos de uso CQRS-Lite: `NotificarAsignacionEvaluadoresCommandHandler`, `MarcarPlazoComiteCumplidoCommandHandler`, `EnviarRecordatoriosPreventivosCommandHandler` (cálculo de `"hoy"` en `America/Caracas` UTC-4), `ConfigurarRecordatoriosComiteCommandHandler` + Validator, `ObtenerConfiguracionRecordatoriosComiteQueryHandler` (consulta `.AsNoTracking()`), `ListarMisNotificacionesQueryHandler` (paginada máx. 50) y `MarcarNotificacionLeidaCommandHandler`.
  - Composición confidencial única en `ConstructorMensajeComite` (acotando título a 200 caracteres y mensaje a 2000 caracteres preservando fecha límite y URL) y entrega desacoplada vía `EntregaCorreoHelper`.
- **Infraestructura (`Ascenso.Plataforma.Infrastructure/`):**
  - Migración aditiva `20261218023937_AgregarComunicacionComite` en esquema `plataforma` (`notificaciones`, `configuraciones_recordatorio` con `integer[]`, `plazos_vigilados`, `registros_recordatorio`, `inbox_state`, `outbox_message`, `outbox_state`), sin modificar tablas preexistentes ni pendientes de modelo EF Core.
  - Repositorios EF Core + `ResolvedorDestinatarioCorreoEf` (`KeycloakSubjectId` con respaldo por `Usuario.Id`, solo `Activo`).
  - Consumidores MassTransit (`EvaluadoresAsignadosAPostulacionConsumidor`, `EvaluacionCompletadaConsumidor`, `AsignacionEvaluacionDesasignadaPorConflictoConsumidor`) con Idempotent Inbox sobre PostgreSQL (habilitados solo cuando `Mensajeria:Habilitada=true`).
  - Adaptador SMTP sobre `System.Net.Mail.SmtpClient` (`ServicioCorreoSmtp`, nunca loguea contraseñas) + fallback `ServicioCorreoSinOperacion` (`Smtp:Habilitado=false` por defecto).
  - Trabajo Hangfire `EnviarRecordatoriosPreventivosJob` en cola `background-low` (`Hangfire:Habilitado=false` por defecto, cron `0 12 * * *` UTC = 08:00 UTC-4).
- **API (`Ascenso.Plataforma.Api/`):**
  - `ConfiguracionRecordatoriosController` (`GET`/`PUT /api/v1/programas/{programaBecaId}/configuracion-recordatorios/evaluacion-comite`) protegido con PBAC `PoliticasPermisosPlataforma.AtencionPostulaciones` (`mensajeria:atender_postulaciones`) + `FiltroSegundoFactorRequerido` (sin modificar `CatalogoRbacSistema`).
  - `NotificacionesController` (`GET /api/v1/notificaciones/mias`, `POST /api/v1/notificaciones/{notificacionId}/lectura`) protegido con autenticación + `FiltroSegundoFactorRequerido` y aislamiento estricto por `IUsuarioActual.UsuarioId`.

## 2. Hallazgos de Auditoría (Fase 3 + `ascenso-code-review`) y Correcciones Aplicadas

1. **A.1 — `ChangeTracker` envenenado tras conflicto de unicidad en lote de recordatorios:** `PlataformaDbContext.EjecutarEnTransaccionAsync` no limpiaba el `ChangeTracker` tras rollback, causando que un conflicto `ExcepcionConflictoConcurrencia` en un grupo bloqueara los grupos siguientes del mismo lote. Corregido con rollback explícito + `ChangeTracker.Clear()` y cubierto con prueba de integración PostgreSQL real (`EnviarRecordatorios_TrasConflictoUnicidadEnPrimerGrupo_ContinuaYEnviaSegundoGrupo`).
2. **A.2 — Límites de longitud en `ConstructorMensajeComite`:** nombres de programa de hasta 200 caracteres o lotes grandes de expedientes podían superar `LongitudMaximaTitulo` (200) o `LongitudMaximaMensaje` (2000). Corregido con acotación segura preservando fecha límite y URL, cubierto con pruebas unitarias.
3. **A.3 — Logging faltante (`design.md` D3/D4):** agregado logging estructurado `LogLevel.Warning` en `ServicioCorreoSmtp` ante error de envío (sin contraseña ni PII) y `LogLevel.Information` en `EvaluacionCompletadaConsumidor` y `AsignacionEvaluacionDesasignadaPorConflictoConsumidor` ante plazos inexistentes o ya cumplidos.
4. **A.4 — Fuga de constante de dominio y consulta sin `.AsNoTracking()`:** movidos `DetalleDestinatarioSinCorreo` y `CalcularPrioridadRecordatorio` a `Notificacion`, `CorrespondeEnviarRecordatorio` a `ConfiguracionRecordatorio`; agregada lectura `ObtenerSoloLecturaPorProgramaYTipoAsync` con `.AsNoTracking()` para `ObtenerConfiguracionRecordatoriosComiteQueryHandler`; reutilizados conversores de `CanalNotificacion` en `NotificacionConfiguracion`.
5. **A.5 — Anti-patrones de testing (`ascenso-testing-ddd` v2):** extraídos `try-catch` (`RepositoriosComunicacionPostgreSqlTests`) y servidor SMTP falso (`SmtpYTrabajoRecordatoriosTests`) fuera de los métodos `[Fact]`, reutilizado `Compartido.FakeTimeProvider`, divididos tests con múltiples `Act`/reglas en `NotificacionTests`, `BandejaNotificacionesTests` y `EnviarRecordatoriosPreventivosCommandHandlerTests`, afinado `Arg.Is<ConfiguracionRecordatorio>` en `ConfigurarYObtenerRecordatoriosComiteTests` y agregada aserción de `codigo = "SEGUNDO_FACTOR_REQUERIDO"` en bandeja sin 2FA.

**Nota arquitectónica documentada:** cuando `EvaluadoresAsignadosAPostulacionConsumidor` se ejecuta bajo `UseEntityFrameworkOutbox<PlataformaDbContext>` (Inbox-only sin `UseBusOutbox`, conforme a `design.md` D5), MassTransit mantiene la transacción ambiente del Inbox durante `Consume`. A nivel de aplicación (`NotificarAsignacionEvaluadoresCommandHandler` y `EnviarRecordatoriosPreventivosCommandHandler`), el envío SMTP permanece estrictamente fuera de `_unitOfWork.EjecutarEnTransaccionAsync(...)`.

## 3. Verificación CI, Fábricas Auditadas y Cobertura

- **Fábricas revisadas en `IntegrationTests`:** `PlataformaWebApplicationFactory` (fábrica única compartida utilizada por `SwaggerApiTests`, `EnsambladoApiTests`, `RolesControllerTests`, `UsuariosInternosControllerTests`, `ComunicacionComiteControllerTests`), confirmando `Hangfire:Habilitado=false`, `Smtp:Habilitado=false`, `Mensajeria:Habilitada=false` y dobles DI completos para todos los puertos nuevos.
- **Los 5 pasos de CI en verde:**
  1. `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode` → OK
  2. `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln --no-restore --configuration Release --warnaserror` → OK (0 advertencias, 0 errores)
  3. `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --verbosity minimal --include <88 archivos .cs>` → OK
  4. Pruebas no-integración (`Release --no-build`) → **160 superadas** (`Domain.Tests`: 83, `Application.Tests`: 66, `ArchitectureTests`: 11)
  5. Pruebas de integración PostgreSQL 17 (`Release --no-build`) → **73 superadas** (`IntegrationTests`: 73)
  - **Total:** **233 pruebas superadas, 0 fallidas, 0 omitidas**.
- **Cobertura `coverlet.collector` sobre módulos de RF-31 (excluyendo `Migrations/` y `Program.cs`):**
  - **Total RF-31:** **92,44 %** (1601 / 1732 líneas) — umbral ≥ 90 % cumplido.
  - Por capa: `Api` **96,70 %**, `Application` **98,83 %**, `Domain` **86,27 %**, `Infrastructure` **87,86 %** (repositorios y job al 100 %).
- **Higiene:** `Apps/services/ms-plt/TestResults/` eliminado y verificado inexistente; `dotnet ef migrations has-pending-model-changes` sin cambios pendientes; `git diff --check` limpio.

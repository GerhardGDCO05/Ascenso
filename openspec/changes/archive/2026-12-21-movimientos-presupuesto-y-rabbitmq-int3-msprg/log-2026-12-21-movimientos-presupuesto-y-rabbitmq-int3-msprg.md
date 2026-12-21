# Bitácora: movimientos-presupuesto-y-rabbitmq-int3-msprg

- **Fecha:** 2026-12-21
- **Rama:** `feature/msprg-movimientos-rabbitmq` (creada desde `origin/develop` `892ffff`)
- **Microservicio:** `MS-PRG` (`Apps/services/ms-prg/`) + `compose.yaml` (perfil `ms-prg`)
- **Estado:** 22/22 tareas completadas (`state: "all_done"`)

## Resumen de cambios implementados

1. **Endpoint interno de movimientos presupuestarios (`POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto`):**
   - Protegido con PBAC `programas:asignar_cupos` (`PermisosPrograma.AsignarCupos`).
   - Encabezado obligatorio `Idempotency-Key` (`1..200` caracteres sin caracteres de control) con persistencia en `programas.idempotencia_operaciones` (`PROGRAMA_MOVIMIENTO_PRESUPUESTO`).
   - Soporta `DESEMBOLSO_CONFIRMADO` (`monto > 0`), `SUSPENSION` (`monto >= 0`), `REANUDACION` (`monto >= 0`) y `REVOCACION` (`monto >= 0`), devolviendo siempre `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO" }` (tanto en alta como en replay idempotente).
2. **Bolsas de becas suspendidas (soporte a RF-23):**
   - Nuevas propiedades encapsuladas `ComprometidoBecasSuspendidas` y `CuposSuspendidos` en `ProgramaBeca`, fórmulas actualizadas de `PresupuestoDisponible` y `CuposDisponibles`, piso de validación de `ReajustarAsignacionFondo` y predicados `WHERE` de `ExecuteUpdateAsync` en `ProgramaBecaRepository`.
   - Extensión aditiva de `BalancePresupuestarioProgramaResponse` (`GET /api/v1/programas/{id}/balance`) conservando intactos los 14 campos existentes consumidos por `/presupuesto` en el frontend.
3. **Expiración automática e idempotente de reservas pendientes:**
   - `ExpirarReservasPendientesJob` (`[DisableConcurrentExecution(timeoutInSeconds: 300)]`) registrado en `ConfiguracionHangfire.cs` (`expirar-reservas-pendientes`).
   - Libera únicamente reservas `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc`, excluye `Confirmada`/`Activada`, registra `EXPIRACION_RESERVA` y encola `ReservaPresupuestoLiberada` en el Outbox dentro de la misma transacción.
4. **Migración de MassTransit a RabbitMQ configurable:**
   - `OpcionesMensajeriaProgramas` y `OpcionesRabbitMqProgramas` en `Ascenso.Programas.Infrastructure/Mensajeria/` con selección `RabbitMq`/`InMemory` (validación fail-fast si `Transporte == "RabbitMq"` sin `Host`) preservando `AddEntityFrameworkOutbox<ProgramasDbContext>`.
   - `compose.yaml` (perfil `ms-prg`) conectado al servicio compartido `rabbitmq` (`service_healthy`) y `appsettings.json` actualizado.
   - Fábricas de pruebas actualizadas con `Mensajeria:Transporte = "InMemory"`.
5. **Migración EF Core creada:**
   - `20261221173538_MovimientosPresupuestoBolsasSuspendidasYAmpliacionIdempotencia`

## Ajustes de verificación contra PostgreSQL real

- `ExpirarReservasPendientesIntegrationTests.cs`: uso de `"2026-I"` en `periodoInicialId` y `asignaciones_fondo_programa.periodo_academico_id` (`varchar(30)` en el esquema existente).
- `ConvocatoriasApiIntegrationTests.cs`: fechas relativas (`DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))`) en `Debe_GestionarDocumentosRequeridosEnBorradorYCongelarAlPublicar_Hu31` porque el literal `2026-12-20` ya estaba vencido frente a la fecha actual (`2026-12-21`).

## Verificaciones ejecutadas

- `dotnet build Apps/services/ms-prg/Ascenso.Programas.sln -c Release /p:TreatWarningsAsErrors=true --no-restore -m:1 -p:UseSharedCompilation=false` → **0 advertencias, 0 errores**.
- `dotnet format style --verify-no-changes --no-restore` → **exit 0**.
- `dotnet format analyzers --verify-no-changes --no-restore` → **exit 0**.
- `dotnet test Apps/services/ms-prg/Ascenso.Programas.sln -c Release --no-build -m:1 --verbosity minimal` → **276/276 superadas (0 fallidas, 0 omitidas)**:
  - `Domain.Tests`: 110/110
  - `Application.Tests`: 72/72
  - `ArchitectureTests`: 9/9
  - `IntegrationTests`: 85/85 (Testcontainers PostgreSQL real)

## Fuera de alcance mantenido

- Sin cambios en `frontend/`, `ms-becas`, `ms-plt` ni `ms-postulaciones`.
- Publicación de `EventoIntegracion<HechoReportable>` hacia `ms-aud` diferida hasta que `ms-aud` se integre en `develop`.

# Proposal

## Why

En el cierre de `contratos-internos-int3-msprg` (`2026-12-15`) quedaron explícitamente diferidos el endpoint interno de movimientos presupuestarios (`POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto`) y el job de expiración automática de reservas pendientes (`ExpirarReservasPendientesJob`). Al mismo tiempo, `MS-BEC` ya dispone de `MovimientosPresupuestoProgramaClient.cs` deshabilitado a la espera de confirmación de este contrato para habilitar desembolsos, suspensiones, reanudaciones y revocaciones (RF-20, RF-21, RF-22, RF-25 y RF-27), `MS-PRG` aún no distingue bolsas de becas suspendidas requeridas por RF-23, y MassTransit sigue configurado con `UsingInMemory` en lugar de conectar al RabbitMQ compartido de `compose.yaml`.

## What Changes

- **Endpoint interno de movimientos presupuestarios (`POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto`):**
  - Protegido con la política PBAC `programas:asignar_cupos` (`PermisosPrograma.AsignarCupos`) y encabezado obligatorio `Idempotency-Key` (hasta 200 caracteres, sin caracteres de control, alineado 1:1 con `MovimientosPresupuestoProgramaClient.cs` de `MS-BEC`).
  - Soporta los movimientos requeridos por `MS-BEC`: `DESEMBOLSO_CONFIRMADO` (`monto > 0`), `SUSPENSION` (`monto >= 0`), `REANUDACION` (`monto >= 0`) y `REVOCACION` (`monto >= 0`), actualizando bolsas y cupos de forma atómica, registrando el asiento inmutable en `movimientos_presupuestarios` y devolviendo siempre `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO" }`, tanto en el registro inicial como en reintentos idempotentes.
- **Bolsas de becas suspendidas (soporte a RF-23):**
  - Incorporar `ComprometidoBecasSuspendidas` y `CuposSuspendidos` en el agregado `ProgramaBeca`, actualizar las fórmulas únicas de `PresupuestoDisponible` y `CuposDisponibles`, actualizar la validación de reajuste de fondos, las restricciones `CHECK` en PostgreSQL y los predicados `ExecuteUpdateAsync` de reserva atómica (`C2`).
  - Extender `BalancePresupuestarioProgramaResponse` (`GET /api/v1/programas/{id}/balance`) de forma **puramente aditiva** (manteniendo intactos los 14 campos existentes) para preservar compatibilidad total con la pantalla `/presupuesto` del frontend.
- **Job recurrente `ExpirarReservasPendientesJob` en Hangfire (soporte a RF-15 / RF-16):**
  - Implementar `ExpirarReservasPendientesJob` en `Ascenso.Programas.Infrastructure/Trabajos/` y registrarlo en `ConfiguracionHangfire` para liberar automáticamente reservas en estado `Reservada` (`PENDIENTE`) con `ExpiraEn <= ahoraUtc` (TTL de 5 minutos), sin afectar reservas `Confirmada` ni `Activada`.
  - Registrar cada expiración en `movimientos_presupuestarios` con tipo `EXPIRACION_RESERVA`, encolar `ReservaPresupuestoLiberada` en el Outbox y garantizar idempotencia y seguridad frente a ejecuciones o transiciones HTTP concurrentes (`/confirmar`, `/liberar`).
- **Migración de MassTransit a RabbitMQ real:**
  - Reemplazar `UsingInMemory` fijo en `Ascenso.Programas.Infrastructure/DependencyInjection.cs` por transporte configurable (`Mensajeria:Transporte`: `RabbitMq` o `InMemory` + sección `RabbitMq`), conservando `AddEntityFrameworkOutbox<ProgramasDbContext>` (`UsePostgres`, `UseBusOutbox`) y permitiendo que las pruebas automatizadas continúen ejecutándose sin broker externo.
  - Actualizar `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json` y el perfil `ms-prg` de `compose.yaml` con dependencia `rabbitmq: service_healthy` y variables de conexión alineadas con el broker compartido.
- **Nueva migración EF Core en esquema `programas`:**
  - Agregar columnas `comprometido_becas_suspendidas`, `cupos_suspendidos` en `programas_beca`, columna opcional `beca_id` en `movimientos_presupuestarios`, ampliar `clave_idempotencia` a `varchar(200)` en `idempotencia_operaciones`, actualizar restricciones `CHECK` e índices para expiración y consulta por beca.

### Fuera de alcance

- No modificar `frontend/`, `Apps/services/ms-becas/`, `Apps/services/ms-plt/` ni `Apps/services/ms-postulaciones/`.
- No implementar todavía la publicación de `EventoIntegracion<HechoReportable>` hacia `MS-AUD` (queda para un cambio posterior una vez que `ms-aud` se integre en `develop`).
- No implementar aún los contratos propuestos pendientes de acuerdo bilateral (`calendario-academico`, `plan-desembolsos`, endpoints de renovación ni `cupos/{becaId}/liberaciones`).

## Capabilities

### New Capabilities

- `ms-prg/mensajeria`: Configuración del transporte MassTransit sobre RabbitMQ real con Outbox transaccional EF Core, selección configurable `RabbitMq`/`InMemory` para pruebas e integración del perfil `ms-prg` con el broker compartido en `compose.yaml`.

### Modified Capabilities

- `ms-prg/presupuesto`: Incorporación de `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con idempotencia estricta (`Idempotency-Key` hasta 200 caracteres), bolsas `ComprometidoBecasSuspendidas` y `CuposSuspendidos` con extensión aditiva de `GET /api/v1/programas/{id}/balance`, nuevos tipos de movimiento (`SUSPENSION_BECA`, `REANUDACION_BECA`, `REVOCACION_BECA`, `EXPIRACION_RESERVA`) y job Hangfire `ExpirarReservasPendientesJob`.

## Impact

- **Dominio (`Ascenso.Programas.Domain`):** `TipoMovimientoPresupuestario`, `MovimientoPresupuestario`, `ProgramaBeca`, `ReservaPresupuestaria` y nuevas excepciones de dominio por insuficiencia en bolsas comprometidas/suspendidas (`409`). Dominio puro sin dependencias externas ni setters públicos en propiedades mutables.
- **Aplicación (`Ascenso.Programas.Application`):** Nuevo caso de uso `RegistrarMovimientoPresupuestoInterno` (Command, Validator, Handler, DTO de acuse 1:1), nuevo caso de uso `ExpirarReservasPendientes`, actualización de `HuellaIdempotencia` (máx. 200 caracteres sin caracteres de control), extensión aditiva de `BalancePresupuestarioProgramaResponse` y `ProgramaBecaMapeador`, y registro en `DependencyInjection.cs`.
- **Infraestructura (`Ascenso.Programas.Infrastructure`):** Configuraciones EF Core (`ProgramaBecaConfiguracion`, `MovimientoPresupuestarioConfiguracion`, `ReservaPresupuestariaConfiguracion`, `RegistroIdempotenciaConfiguracion`), `ProgramaBecaRepository`, nueva migración EF Core, `ExpirarReservasPendientesJob` y configuración RabbitMQ/InMemory en `DependencyInjection.cs` (`MassTransit.RabbitMQ` 8.5.12 ya referenciado en `Directory.Packages.props`).
- **API y Despliegue (`Ascenso.Programas.Api` y `compose.yaml`):** Nuevo endpoint en `ProgramasInternosController.cs`, registro del job en `ConfiguracionHangfire.cs`, configuración `Mensajeria`/`RabbitMq` en `appsettings.json` y actualización del servicio `ms-prg` en `compose.yaml`.
- **Pruebas (`Apps/services/ms-prg/tests/`):** Cobertura en `Domain.Tests`, `Application.Tests`, `ArchitectureTests` e `IntegrationTests` (incluyendo revisión de fábricas de pruebas para garantizar que no requieran broker RabbitMQ externo).

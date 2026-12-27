# Design

## Context

`MS-PRG` ya tiene implementadas las cuatro rutas internas del ciclo de reservas (`POST /internal/v1/programas/{programaBecaId}/reservas`, `/confirmar`, `/activar`, `/liberar`), el store transaccional `IdempotenciaOperacionStore` sobre `programas.idempotencia_operaciones`, el Outbox de MassTransit sobre PostgreSQL (`programas.outbox_state`, `programas.outbox_message`) y la publicación de `PresupuestoProgramaConfirmado`.

La auditoría contra los checklists de cierre formal de **Tarea 1.3** (ciclo de reservas `MS-PRG` ↔ `MS-BEC`) y **Tarea 1.6** (`PresupuestoProgramaConfirmado`) sobre `develop` (`b9fe8b7`) identificó brechas concretas de configuración, trazabilidad, completitud del contrato del evento, evidencia de pruebas reales en PostgreSQL y documentación contractual en `docs/contratos/ms-prg/`.

El diseño preserva estrictamente la compatibilidad 1:1 con `ProgramasClient.cs` de `MS-BEC`, la arquitectura hexagonal de `MS-PRG` y la restricción de **cero migraciones EF Core**.

## Goals / Non-Goals

**Goals:**
- Activar la validación por defecto de audiencia JWT `ascenso-api` en `MS-PRG` (`appsettings.json`) sin romper pruebas existentes ni despliegues locales.
- Propagar `X-Correlation-Id` en los 4 endpoints internos de reservas hasta movimientos y eventos de integración, manteniendo fallback seguro a `UuidV7`.
- Completar el contrato v1 de `PresupuestoProgramaConfirmado` (`PresupuestoDisponibleResultante`, `EstadoReserva`, `Version = 1`) y fijar su exchange explícito `Ascenso.Programas:PresupuestoProgramaConfirmado`.
- Demostrar mediante pruebas de integración reales en PostgreSQL (Testcontainers) el comportamiento de `IdempotenciaOperacionStore` (ACK perdido, conflictos, fallo previo, expiración, colisión concurrente) y MassTransit Outbox (`programas.outbox_message`).
- Publicar la documentación oficial (`reservas-internas.md`, `eventos.md`, `asyncapi.json`, `evidencia-integracion.md`) y alinear las referencias cruzadas en `docs/contratos/ms-bec/`.

**Non-Goals:**
- Modificar los estados serializados (`PENDIENTE`, `CONFIRMADA`, `ACTIVADA`, `LIBERADA`) o el payload de `POST /reservas` (no se mueve `422 CONVENIO_VENCIDO` fuera de `GET /condiciones`).
- Crear migraciones EF Core, nuevas tablas o nuevas columnas en PostgreSQL.
- Implementar un consumidor de `PresupuestoProgramaConfirmado` en `MS-BEC` (se formaliza el uso exclusivo de `/activar` síncrono conforme a `DEC-08` del DDD V7).
- Modificar código de `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` o `compose.yaml`.

## Decisions

### 1. Impacto y manejo de `Keycloak:Audience = "ascenso-api"` en tests y desarrollo
- **Decisión:** Actualizar `Apps/services/ms-prg/Ascenso.Programas.Api/appsettings.json` fijando `"Audience": "ascenso-api"` dentro de `"Keycloak"`. No existe `appsettings.Development.json` en `MS-PRG` ni se toca `compose.yaml`.
- **Impacto en desarrollo local y `compose.yaml`:** En `compose.yaml`, el servicio `ms-prg` no define `Keycloak__Audience`, por lo que heredará automáticamente `"ascenso-api"` desde `appsettings.json`. En el realm compartido (`deploy/keycloak/ascenso-realm.json` y `docs/est_ndar_de_permisos_y_realm.md`), tanto los clientes de usuario (`ascenso-web`, `ms-bec`) como todos los clientes S2S (`ms-bec-internal`, `ms-pos-internal`, `ms-plt-internal`, `ms-prg-internal`) ya emiten el mapper `audience-ascenso-api` (`aud: "ascenso-api"`). Por tanto, no rompe ningún flujo real.
- **Impacto en pruebas existentes:** Se verificaron todas las fábricas de `Ascenso.Programas.IntegrationTests`:
  - `ContratosInternosApiIntegrationTests.CrearFactory` y `ConvocatoriasApiIntegrationTests` sobrescriben explícitamente `["Keycloak:Authority"] = string.Empty` y `["Keycloak:Audience"] = string.Empty` en memoria, usando `AutenticacionPruebaHandler`.
  - `ConfiguracionSeguridadTests` construye su propia `ConfigurationBuilder` en memoria.
  - Por tanto, ninguna prueba existente se rompe. Se agregará una prueba de integración HTTP con `JwtBearer` real (clave simétrica/RSA de prueba vía `PostConfigure<JwtBearerOptions>`) demostrando que un token con `aud = "ascenso-api"` pasa autenticación y un token con `aud = "otra-audiencia"` o sin `aud` recibe `401 Unauthorized`.

### 2. Propagación de `X-Correlation-Id` en el ciclo de reservas
- **Decisión:** Replicar el mismo patrón ya existente en `RegistrarMovimientoPresupuesto` y `LiberarCupoOcupado` de `ProgramasInternosController.cs`:
  - Leer `[FromHeader(Name = "X-Correlation-Id")] string? correlationId` en `Reservar`, `ConfirmarReserva`, `ActivarReserva` y `LiberarReserva`.
  - Parsear a `Guid? correlacionGuid = Guid.TryParse(correlationId, out var parsed) && parsed != Guid.Empty ? parsed : null;`.
  - Añadir parámetro opcional `Guid? CorrelacionId = null` al final de los 4 records de comando (`ReservarPresupuestoInternoCommand`, `ConfirmarReservaInternaCommand`, `ActivarReservaInternaCommand`, `LiberarReservaInternaCommand`) para no romper llamadas existentes en tests.
  - En `ReservarPresupuestoInternoCommandHandler` y `ProgramaBecaRepository.ReservarPresupuestoInternoAtomicoAsync`, propagar `Guid? correlacionId = null` a `MovimientoPresupuestario.Crear(...)` y usar `movimiento.CorrelacionId` en `PresupuestoProgramaReservado`.
  - En `ConfirmarReservaInternaCommandHandler`, `ActivarReservaInternaCommandHandler` y `LiberarReservaInternaCommandHandler`, pasar `command.CorrelacionId` a `programa.ConfirmarReservaInterna(...)`, `programa.ActivarReservaInterna(...)` y `programa.LiberarReservaInterna(...)` (que ya aceptan `Guid? correlacionId = null` y hacen fallback a `UuidV7.Nuevo(fechaEfectiva)`).

### 3. Extensión aditiva de `PresupuestoProgramaConfirmado` y topología MassTransit
- **Decisión:** Extender `PresupuestoProgramaConfirmadoDominioEvent` y `PresupuestoProgramaConfirmado` de forma aditiva con:
  - `decimal PresupuestoDisponibleResultante` (valor real de `programa.PresupuestoDisponible` tras la transición).
  - `string EstadoReserva` (`"ACTIVADA"` desde `ActivarReservaInterna`, `"CONFIRMADA"` desde el flujo legacy `ConfirmarReservaPresupuesto`).
  - `int Version` (valor por defecto `1` en el record de integración y `1` en el evento de dominio).
- **Orden de parámetros / compatibilidad:** Añadir los tres campos al final o con valores por defecto claros en el record `PresupuestoProgramaConfirmado` (respetando la legibilidad JSON camelCase en MassTransit: `presupuestoDisponibleResultante`, `estadoReserva`, `version`). Actualizar las invocaciones en `ProgramaBeca.cs`, `ActivarReservaInternaCommandHandler.cs`, `ConfirmarReservaPresupuestoCommandHandler.cs` y las pruebas existentes.
- **Topología MassTransit:** En `Apps/services/ms-prg/Ascenso.Programas.Infrastructure/DependencyInjection.cs`, registrar:
  ```csharp
  configuracion.Message<PresupuestoProgramaConfirmado>(
      m => m.SetEntityName("Ascenso.Programas:PresupuestoProgramaConfirmado"));
  ```
  tanto en `UsingRabbitMq` como en `UsingInMemory`, siguiendo exactamente la misma convención que `Ascenso.Auditoria:HechoReportable` y `Ascenso.Becas:*`. Exchange tipo `fanout`, routing key `""`.

### 4. Estrategia de pruebas de integración reales en PostgreSQL (Testcontainers)
- **Idempotencia y ACK perdido:** Crear `IdempotenciaReservasPostgreSqlTests.cs` en `tests/Ascenso.Programas.IntegrationTests/Persistencia/` (o `Programas/`) usando `PostgreSqlContainer` (`postgres:16-alpine`), migraciones reales, `ProgramaBecaRepository` y `IdempotenciaOperacionStore` reales:
  1. Replay idéntico tras persistir (simulando ACK perdido): `EsReintento == true`, mismo `ReservaId`, 1 solo movimiento, saldos y cupos intactos.
  2. Misma `Idempotency-Key` + payload distinto (monto distinto): lanza `IdempotencyKeyConflictoException` (`409 IDEMPOTENCY_KEY_CONFLICTO`) sin mutar BD.
  3. Fallo previo a persistir (`409 SIN_CUPO_O_PRESUPUESTO`): verifica `0` filas en `programas.idempotencia_operaciones` y que un reintento posterior tras ajustar disponibilidad puede ejecutarse.
  4. Reserva expirada durante reintento:
     - Misma `Idempotency-Key` de `POST /reservas` tras expirar por job → devuelve el DTO cacheado (`PENDIENTE`) y el siguiente `/confirmar` falla con `409 TRANSICION_ESTADO_RESERVA_INVALIDA`.
     - Clave nueva en `/confirmar` sobre reserva vencida → `409 RESERVA_EXPIRADA` (antes del job) o `409 TRANSICION_ESTADO_RESERVA_INVALIDA` (tras el job) sin ensuciar `idempotencia_operaciones`.
  5. Colisión concurrente en `ux_idempotencia_operaciones_clave_operacion`: dos ejecuciones simultáneas con la misma clave y payload convergen devolviendo el mismo resultado sin excepción no controlada ni doble descuento.
- **Outbox de `PresupuestoProgramaConfirmado`:** Crear `OutboxPresupuestoConfirmadoIntegrationTests.cs` usando `PostgreSqlContainer` + `ServiceCollection` con `AgregarInfraestructuraProgramas` (`Mensajeria:Transporte = "InMemory"` + EF Core Outbox real):
  1. Activación exitosa persiste exactamente `1` fila en `programas.outbox_message` cuyo `Body` JSON contiene el payload completo (`presupuestoEjecutadoResultante`, `comprometidoBecasActivasResultante`, `presupuestoDisponibleResultante`, `estadoReserva = "ACTIVADA"`, `version = 1`, `correlationId` propagado).
  2. Rollback ante fallo en transacción deja `0` filas en `programas.outbox_message` y `0` cambios en `programas_beca`.
  3. Replay idempotente con misma `Idempotency-Key` devuelve `200` manteniendo exactamente `1` fila en `programas.outbox_message`, y un intento con clave nueva sobre la reserva ya `ACTIVADA` falla con `409 TRANSICION_ESTADO_RESERVA_INVALIDA` manteniendo `1` fila en `programas.outbox_message`.

### 5. Documentación contractual oficial y decisión de consumo en `MS-BEC`
- Publicar en `docs/contratos/ms-prg/`:
  - `reservas-internas.md`: contrato oficial de las 4 rutas, esquemas OpenAPI 3.1, estados `PENDIENTE`/`CONFIRMADA`/`ACTIVADA`/`LIBERADA`, matriz de transiciones, códigos de error (aclarando que `422 CONVENIO_VENCIDO` se evalúa en `GET /condiciones`), alcance `(clave_idempotencia, operacion)` y política de retención actual de `programas.idempotencia_operaciones`, recuperación ante ACK perdido y ejemplos reales.
  - `eventos.md` y `asyncapi.json` (AsyncAPI 3.0): contrato oficial v1 de `PresupuestoProgramaConfirmado` y catálogo de eventos de `MS-PRG`, topología `Ascenso.Programas:PresupuestoProgramaConfirmado`, *at-least-once*, deduplicación por `eventId`, momento exacto de publicación y **decisión formal** sustentada en `DEC-08` del DDD V7 de que `MS-BEC` usa `/activar` síncrono y **no** consume `PresupuestoProgramaConfirmado`.
  - `evidencia-integracion.md`: ficha de cierre formal de `MS-PRG` para Tarea 1.3 y Tarea 1.6 con tabla de los 6 escenarios de 1.6 (marcando N/A los exclusivos de consumidor).
- Actualizar únicamente las referencias cruzadas de estado/enlaces en `docs/contratos/ms-bec/evidencia-rf.md`, `docs/contratos/ms-bec/identidad-integraciones.md` y `docs/contratos/ms-bec/acuerdos-pendientes.md`.

## Risks / Trade-offs

- **Cambio de nombre de exchange de `PresupuestoProgramaConfirmado`:** Al pasar del nombre por defecto CLR (`Ascenso.Programas.Application.Programas.EventosIntegracion:PresupuestoProgramaConfirmado`) a `Ascenso.Programas:PresupuestoProgramaConfirmado`, cualquier consumidor futuro debe suscribirse al nuevo exchange. *Mitigación:* hoy no existe ningún consumidor en `MS-BEC`, `MS-AUD`, `MS-PLT` ni `MS-POS`, por lo que el cambio tiene impacto cero en producción y alinea la topología con el estándar del repositorio antes de congelar AsyncAPI v1.
- **Pruebas Testcontainers en entornos sin Docker:** Si Docker no está disponible en algún entorno local, las pruebas Testcontainers requieren Docker activo (en CI `ubuntu-latest` sí está disponible). *Mitigación:* mantener pruebas rápidas unitarias/aplicación independientes y ejecutar las pruebas PostgreSQL con Docker local y en CI.
- **Retención indefinida en `programas.idempotencia_operaciones`:** Al no agregar migraciones ni jobs nuevos en este cierre, la tabla retiene registros indefinidamente (con índice `ix_idempotencia_operaciones_fecha_creacion` listo para purga futura). *Mitigación:* documentar explícitamente la política vigente y la ventana recomendada (≥ 30 días) para una tarea operativa posterior si creciera el volumen.

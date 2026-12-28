# Evidencia Formal de Integración — `MS-PRG` (Tareas 1.3, 1.6, 2.1, 2.4 y respaldo 2.5)

Este documento registra la evidencia técnica y contractual de cierre de **`MS-PRG`** para la **Tarea 1.3** (ciclo interno de reservas `MS-PRG` ↔ `MS-BEC`), la **Tarea 1.6** (contrato oficial del evento `PresupuestoProgramaConfirmado`), la **Tarea 2.1** (movimientos presupuestarios internos y reconciliación por clave `MS-PRG` ↔ `MS-BEC`), la **Tarea 2.4** (plan oficial de desembolsos `MS-PRG` ↔ `MS-BEC`) y la verificación de concurrencia y entorno S2S de respaldo para la **Tarea 2.5**.

## 1. Metadatos de verificación

| Campo | Valor |
| :--- | :--- |
| **Microservicio propietario** | `MS-PRG` (`Apps/services/ms-prg/`) |
| **Cambio OpenSpec** | `cerrar-contratos-reservas-y-evento-msprg` |
| **Rama** | `feat/ms-prg-cerrar-contratos-reservas-y-evento` (base `develop` `b9fe8b7`) |
| **Fecha de verificación** | `2026-12-27` |
| **Entorno de ejecución** | `.NET 10`, `Release` (`-warnaserror`), PostgreSQL 16 (Testcontainers / Docker local), MassTransit EF Core Outbox |
| **Responsable `MS-PRG`** | Equipo `MS-PRG` (Integrante 3) |
| **Migraciones EF Core agregadas** | `0` (sin cambios de esquema en PostgreSQL) |

## 2. Resultados reales de pruebas (`Ascenso.Programas.sln` — `Release`)

| Proyecto de pruebas | Superadas | Fallidas | Omitidas | Total |
| :--- | ---: | ---: | ---: | ---: |
| `Ascenso.Programas.Domain.Tests` | 125 | 0 | 0 | 125 |
| `Ascenso.Programas.Application.Tests` | 90 | 0 | 0 | 90 |
| `Ascenso.Programas.ArchitectureTests` | 10 | 0 | 0 | 10 |
| `Ascenso.Programas.IntegrationTests` (incl. PostgreSQL Testcontainers) | 109 | 0 | 0 | 109 |
| **Total `MS-PRG`** | **334** | **0** | **0** | **334** |

## 3. Evidencia de cierre — Tarea 1.3 (Ciclo de reservas `MS-PRG` ↔ `MS-BEC`)

- **Contrato oficial:** [reservas-internas.md](./reservas-internas.md)
- **Rutas verificadas 1:1 con `ProgramasClient.cs`:**
  - `POST /internal/v1/programas/{programaBecaId:guid}/reservas` (`201 Created`, `200 OK` en replay)
  - `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/confirmar` (`200 OK`)
  - `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/activar` (`200 OK`)
  - `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/liberar` (`200 OK`)
- **Seguridad y trazabilidad:**
  - `Keycloak:Audience = "ascenso-api"` configurado por defecto en `appsettings.json` y verificado con rechazo `401 Unauthorized` ante tokens sin audiencia `ascenso-api` (`ConfiguracionSeguridadTests.Debe_RechazarCon401_Cuando_TokenJwtNoIncluyeAudienciaAscensoApi`).
  - Permisos PBAC `programas:leer` y `programas:asignar_cupos` verificados en `ContratosInternosApiIntegrationTests`.
  - `X-Correlation-Id` propagado en las 4 rutas hacia `MovimientoPresupuestario` y eventos de integración (con fallback a `UUIDv7` si falta o es inválido).
- **Estados y errores garantizados (sin romper `ProgramasClient.cs`):**
  - Estados serializados oficiales: `PENDIENTE`, `CONFIRMADA`, `ACTIVADA`, `LIBERADA`.
  - Códigos verificados: `400 IDEMPOTENCY_KEY_REQUERIDA`, `409 SIN_CUPO_O_PRESUPUESTO`, `409 IDEMPOTENCY_KEY_CONFLICTO`, `409 RESERVA_EXPIRADA`, `409 TRANSICION_ESTADO_RESERVA_INVALIDA`, `409 RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`.
  - Aclaración formal: `422 CONVENIO_VENCIDO` se evalúa en `GET /internal/v1/programas/{id}/condiciones` (precondición de emisión) y no en `POST /reservas`.
- **Idempotencia y ACK perdido en PostgreSQL real (`IdempotenciaReservasPostgreSqlTests.cs`):**
  - Replay idéntico tras persistir (ACK perdido) → `200 OK` sin duplicar cupos, saldos ni movimientos.
  - Misma `Idempotency-Key` + payload diferente → `409 IDEMPOTENCY_KEY_CONFLICTO`.
  - Fallo previo a persistir (`409 SIN_CUPO_O_PRESUPUESTO`) → `0` filas en `programas.idempotencia_operaciones`, permitiendo reintento limpio posterior.
  - Reserva expirada durante reintento → misma clave de `/reservas` devuelve DTO cacheado sin descontar nuevamente y `/confirmar` posterior rechaza con `409 TRANSICION_ESTADO_RESERVA_INVALIDA`; clave nueva antes del job rechaza con `409 RESERVA_EXPIRADA`.
  - Colisión concurrente sobre `ux_idempotencia_operaciones_clave_operacion` → convergencia a un único resultado comprometido.

## 4. Evidencia de cierre — Tarea 1.6 (Evento `PresupuestoProgramaConfirmado`)

- **Contratos oficiales:** [eventos.md](./eventos.md) y [asyncapi.json](./asyncapi.json) (AsyncAPI 3.0.0 válido).
- **Topología oficial verificada (`ConfiguracionMensajeriaIntegrationTests`):**
  - Exchange `Ascenso.Programas:PresupuestoProgramaConfirmado` (`fanout`, routing key `""`) en `RabbitMq` e `InMemory`.
  - Entrega *at-least-once* vía MassTransit EF Core Outbox (`programas.outbox_message`); deduplicación en eventuales consumidores por `eventId`.

### Decisión formal sobre consumo en `MS-BEC`
**`MS-BEC` NO consume `PresupuestoProgramaConfirmado` y utiliza exclusivamente la respuesta HTTP síncrona `200 OK` de `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar`** (con intención duradera local e `Idempotency-Key: activar-{ofertaId}`), en cumplimiento estricto de `DEC-08` y §6.2 del [DDD V7](../../Explicacion_del_DDD_V7.md).

### Matriz de los 6 escenarios de Tarea 1.6

| # | Escenario | Estado en `MS-PRG` | Evidencia / Justificación |
| :--- | :--- | :--- | :--- |
| 1 | Activación exitosa | **Cumple** | `OutboxPresupuestoConfirmadoIntegrationTests.Debe_PersistirUnSoloMensajeEnOutboxConContratoV1Completo_YSinDuplicarEnReplayOClaveNueva` persiste exactamente `1` fila en `programas.outbox_message`. |
| 2 | Valores correctos de comprometido, ejecutado, disponible, estado y versión | **Cumple** | Verificado en `ProgramaBecaTests`, `ContratosInternosApplicationTests` y `OutboxPresupuestoConfirmadoIntegrationTests` (`presupuestoEjecutadoResultante = 0.00`, `comprometidoBecasActivasResultante = 2000.00`, `presupuestoDisponibleResultante = 8000.00`, `estadoReserva = "ACTIVADA"`, `version = 1`, `correlationId`). |
| 3 | Reentrega del mismo `eventId` sin duplicar efectos | **N/A (consumidor) / Cumple en productor** | No existe consumidor activo (`MS-BEC` usa `/activar` síncrono). Del lado productor se verificó que reintentar `/activar` con la misma `Idempotency-Key` mantiene `1` sola fila en `programas.outbox_message`. |
| 4 | Payload inválido en consumo | **N/A (consumidor)** | Exclusivo de consumidor; no existe consumidor activo de `PresupuestoProgramaConfirmado`. La validación HTTP de entrada en `/activar` (`Idempotency-Key`, UUIDs) sí está cubierta en `ContratosInternosApiIntegrationTests`. |
| 5 | Reserva ya activada | **Cumple** | Verificado en `OutboxPresupuestoConfirmadoIntegrationTests`: replay con misma clave responde `200` sin duplicar Outbox; clave nueva responde `409 TRANSICION_ESTADO_RESERVA_INVALIDA` manteniendo `1` sola fila en `programas.outbox_message`. |
| 6 | Error de publicación o recuperación (Outbox/MassTransit) | **Cumple** | `OutboxPresupuestoConfirmadoIntegrationTests.Debe_DejarCeroFilasEnOutbox_Cuando_SeRevierteTransaccionAntesDelCommit` confirma rollback atómico (`0` filas en `programas.outbox_message`) y `ConfiguracionMensajeriaIntegrationTests` valida la topología del exchange. |

## 5. Evidencia de cierre — Tarea 2.1 (Movimientos presupuestarios y reconciliación `MS-PRG` ↔ `MS-BEC`)

| Campo | Valor |
| :--- | :--- |
| **Cambio OpenSpec** | `cerrar-contrato-movimientos-presupuesto-msprg` |
| **Rama** | `feature/rf19-movimientos-presupuesto-ms-beca` |
| **Fecha de verificación** | `2026-12-27` |
| **Entorno de ejecución** | `.NET 10`, `Release` (`-warnaserror`), PostgreSQL 16 (`Testcontainers` / Docker local), `dotnet format --verify-no-changes` (`0` diferencias) |
| **Migraciones EF Core agregadas** | `0` (reutiliza `programas.idempotencia_operaciones` y `programas.movimientos_presupuestarios`) |
| **Contrato oficial** | [movimientos-presupuesto.md](./movimientos-presupuesto.md) |

### Resultados reales de pruebas (`Ascenso.Programas.sln` — `Release` — Tarea 2.1)

| Proyecto de pruebas | Superadas | Fallidas | Omitidas | Total |
| :--- | ---: | ---: | ---: | ---: |
| `Ascenso.Programas.Domain.Tests` | 125 | 0 | 0 | 125 |
| `Ascenso.Programas.Application.Tests` | 91 | 0 | 0 | 91 |
| `Ascenso.Programas.ArchitectureTests` | 10 | 0 | 0 | 10 |
| `Ascenso.Programas.IntegrationTests` (incl. PostgreSQL Testcontainers) | 113 | 0 | 0 | 113 |
| **Total `MS-PRG`** | **339** | **0** | **0** | **339** |

### Rutas y seguridad verificadas 1:1 con `MovimientosPresupuestoProgramaClient` (`MS-BEC`)
- `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto` (`programas:asignar_cupos`, `Idempotency-Key` 1..200 chars, audiencia `ascenso-api`): acuse durable `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` en ejecución inicial y replay; cobertura API de `400` (`IDEMPOTENCY_KEY_REQUERIDA`, `VALIDACION_INVALIDA`), `401`, `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO` y `409` (`IDEMPOTENCY_KEY_CONFLICTO`, `SALDO_COMPROMETIDO_INSUFICIENTE`).
- `GET /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}` (`programas:leer`, audiencia `ascenso-api`): consulta no mutante verificada con `200 OK` (incluyendo claves codificadas en URL con `Uri.EscapeDataString` y fallback de `huellaPayload` desde `programas.idempotencia_operaciones.huella_payload`), `400` (`IDEMPOTENCY_KEY_REQUERIDA`, `SOLICITUD_INVALIDA`), `401`, `403 PERMISO_DENEGADO` y `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO` ante clave inexistente o perteneciente a otro programa.

### Los 5 escenarios verificados en PostgreSQL 16 real (`IdempotenciaMovimientosPostgreSqlTests.cs`)
1. **ACK durable + replay `200 OK`:** persiste exactamente 1 fila en `programas.movimientos_presupuestarios` y 1 fila en `programas.idempotencia_operaciones` con `huella_payload`; el replay idéntico devuelve el mismo `movimientoId` y `huellaPayload` sin alterar saldos nuevamente.
2. **Conflicto de payload `409`:** reutilizar la misma `Idempotency-Key` con un monto distinto responde `409 IDEMPOTENCY_KEY_CONFLICTO` sin alterar el asiento previo.
3. **No contaminación ante fallo financiero:** un rechazo `409 SALDO_COMPROMETIDO_INSUFICIENTE` deja `0` filas en `programas.idempotencia_operaciones` y `0` movimientos, permitiendo reintentar limpiamente con la misma clave cuando haya saldo disponible.
4. **Recuperación tras ACK perdido vía `GET /por-clave/{clave}`:** devuelve el mismo acuse y `huellaPayload` (incluyendo fallback desde `huella_payload` ante un `respuesta_json` histórico sin ese campo) y responde `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO` tanto para clave inexistente como para otro `programaBecaId`.
5. **Convergencia concurrente:** 4 hilos simultáneos sobre `ux_idempotencia_operaciones_clave_operacion` convergen a un único `movimientoId` (`1` ejecución nueva + `3` reintentos, `1` sola fila en BD).

## 6. Evidencia de cierre — Tarea 2.4 (Plan de desembolsos `MS-PRG` ↔ `MS-BEC`) y respaldo Tarea 2.5

| Campo | Valor |
| :--- | :--- |
| **Cambio OpenSpec** | `cerrar-contrato-plan-desembolsos-msprg` |
| **Rama / Commit base** | `feature/rf19-movimientos-presupuesto-ms-beca` (sobre `3248d54`) |
| **Fecha de verificación** | `2026-12-27` |
| **Responsable `MS-PRG`** | Equipo `MS-PRG` (Integrante 3) |
| **Entorno de ejecución** | `.NET 10`, `Release` (`-warnaserror`), PostgreSQL 16 (`Testcontainers` / Docker local), `dotnet format --verify-no-changes` (`0` diferencias) |
| **Cambios en código productivo / migraciones** | `0` cambios en código productivo C# de `MS-PRG` y `0` migraciones EF Core |
| **Contrato oficial** | [plan-desembolsos.md](./plan-desembolsos.md) |

### Resultados reales de pruebas (`Ascenso.Programas.sln` — `Release` — Tareas 2.4 y 2.5)

| Proyecto de pruebas | Superadas | Fallidas | Omitidas | Total |
| :--- | ---: | ---: | ---: | ---: |
| `Ascenso.Programas.Domain.Tests` | 125 | 0 | 0 | 125 |
| `Ascenso.Programas.Application.Tests` | 91 | 0 | 0 | 91 |
| `Ascenso.Programas.ArchitectureTests` | 10 | 0 | 0 | 10 |
| `Ascenso.Programas.IntegrationTests` (incl. PostgreSQL Testcontainers) | 116 | 0 | 0 | 116 |
| **Total `MS-PRG`** | **342** | **0** | **0** | **342** |

### Evidencia verificada — Tarea 2.4 (`plan-desembolsos`)
- **Ruta y contrato 1:1 con `PlanDesembolsoProgramaClient` (`MS-BEC`):** `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` (`programas:leer`, audiencia `ascenso-api`), catálogos cerrados `MENSUAL`/`SEMESTRAL` y `BECARIO`/`INSTITUCION`.
- **Cobertura API (`ContratosInternosApiIntegrationTests.cs`):** `200 OK` con `MENSUAL`/`BECARIO` y `SEMESTRAL`/`INSTITUCION`, `400 SOLICITUD_INVALIDA` (`Guid.Empty` en programa o período), `401`, `403 PERMISO_DENEGADO`, `404 PROGRAMA_BECA_NO_ENCONTRADO`, `404 PROGRAMA_BECA_INACTIVO` y `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (período sin plan o plan con `activo = false`).
- **Cobertura PostgreSQL 16 real (`PlanDesembolsosPostgreSqlTests.cs`):** creación `MENSUAL`/`BECARIO` (3 cuotas), actualización in-place a `SEMESTRAL`/`INSTITUCION` (2 cuotas) sin colisión en el índice único de cuotas, ordenamiento consecutivo `1..N`, y `404` ante plan inactivo, período sin plan o programa inexistente.
- **Nota de aceptación para `MS-BEC`:** del lado `MS-PRG`, `Clientes:Programas:PlanDesembolsosContratoConfirmado` queda listo; la activación completa en `MS-BEC` mantiene únicamente la dependencia externa `Clientes:Plataforma:PeriodoPorIdContratoConfirmado` con `MS-PLT` (`GET /internal/v1/periodos-academicos/{id}`).

### Respaldo verificado — Tarea 2.5 (Concurrencia y entorno conjunto S2S)
- **Concurrencia real `DESEMBOLSO_CONFIRMADO` vs `REVOCACION` (`IdempotenciaMovimientosPostgreSqlTests.cs`):** prueba determinista con barrera `TaskCompletionSource` sobre PostgreSQL 16 confirma que cuando dos transacciones compiten con la misma `Version` del `ProgramaBeca`, exactamente una confirma (`200 OK`) y la otra se rechaza con `409 CONFLICTO_CONCURRENCIA`, manteniendo saldos y cupos íntegros y dejando `0` filas en `programas.idempotencia_operaciones` para la operación rechazada.
- **Disponibilidad S2S en `compose.yaml`:** el servicio `ms-prg` (perfil `ms-prg`) levanta en `http://ms-prg:8080` (host `127.0.0.1:8083`) conectado a `postgres-prg` (migraciones aplicadas automáticamente en `Development`), `rabbitmq` compartido y `keycloak` (`http://keycloak:8080/realms/ascenso`, `Keycloak:Audience = "ascenso-api"`), con trazabilidad `X-Correlation-Id`.
- **Observación sobre `ValidIssuer` en Docker:** `ConfiguracionSeguridad` valida `ValidIssuer = Keycloak:Authority` (`http://keycloak:8080/realms/ascenso`), por lo que las llamadas S2S contenedor-a-contenedor `ms-becas → ms-prg` funcionan directamente; si en pruebas manuales se envían tokens de usuario emitidos al navegador desde `http://localhost:8080/realms/ascenso` hacia `ms-prg`, se requerirá aceptar también `Keycloak:Issuer` adicional.

## 7. Evidencia de cierre — RF-23 (Balance de programa y evento unificado `MovimientoFinancieroPrograma` `MS-PRG` → `MS-AUD`)

| Campo | Valor |
| :--- | :--- |
| **Cambio OpenSpec** | `cerrar-rf23-balance-y-eventos-msprg` |
| **Rama** | `feat/ms-prg-cerrar-rf23-balance-y-eventos` (base `develop` `79755e22`) |
| **Fecha de verificación** | `2026-12-28` |
| **Responsable `MS-PRG`** | Equipo `MS-PRG` (Integrante 3) |
| **Entorno de ejecución** | `.NET 10`, `Release` (`-warnaserror`), PostgreSQL 16 (`Testcontainers` / Docker local), MassTransit EF Core Outbox, `dotnet format --verify-no-changes` (`0` diferencias en 31 archivos `.cs` tocados) |
| **Migración EF Core agregada** | `1` migración aditiva: `20261228143026_AgregarReservasRenovacionEnCurso` (aplicada y revertida limpiamente en PostgreSQL 16 real) |
| **Contratos oficiales** | [eventos.md](./eventos.md) (§4 `MovimientoFinancieroPrograma` v1) y [asyncapi.json](./asyncapi.json) (AsyncAPI 3.0.0 validado con `ConvertFrom-Json`) |

### Resultados reales de pruebas (`Ascenso.Programas.sln` — `Release` — RF-23)

| Proyecto de pruebas | Superadas | Fallidas | Omitidas | Total |
| :--- | ---: | ---: | ---: | ---: |
| `Ascenso.Programas.Domain.Tests` | 128 | 0 | 0 | 128 |
| `Ascenso.Programas.Application.Tests` | 101 | 0 | 0 | 101 |
| `Ascenso.Programas.ArchitectureTests` | 10 | 0 | 0 | 10 |
| `Ascenso.Programas.IntegrationTests` (incl. PostgreSQL Testcontainers + Outbox) | 121 | 0 | 0 | 121 |
| **Total `MS-PRG`** | **360** | **0** | **0** | **360** |

### Alcance verificado para RF-23
- **Dominio y Persistencia (`RN-PRG-03`):** separación de `ReservasRenovacionEnCurso` (`reservas_renovacion_en_curso numeric(18,2)`) y `ComprometidoOfertasPendientes` (`presupuesto_reservado`), con `CHECK` constraints actualizados (`ck_programa_beca_reservas_renovacion_no_negativo` y `ck_programa_beca_presupuesto_dentro_de_limite`), enrutamiento por `TipoReservaPresupuestaria` en reserva, activación, liberación y expiración TTL, y corrección de `HasSentinel(-1)` en `ReservaPresupuestaria.Cupos` para persistir `cupos = 0` en renovaciones.
- **Endpoint `GET /api/v1/programas/{programaId}/balance`:** 100% retrocompatible con `frontend/` (`presupuestoReservado = comprometidoOfertasPendientes + reservasRenovacionEnCurso` + los 17 campos previos intactos) y campos aditivos `comprometidoOfertasPendientes` y `reservasRenovacionEnCurso`.
- **Evento unificado `EventoIntegracion<MovimientoFinancieroPrograma>` v1 vía Outbox:** exchange explícito `Ascenso.Programas:MovimientoFinancieroPrograma` (`fanout`, routing key `""`) verificado en `RabbitMq` e `InMemory` (`ConfiguracionMensajeriaIntegrationTests`), cobertura atómica en los 13 códigos `tipoOperacion`, monotonicidad estricta de `aggregateVersion` (incluyendo `ExecuteUpdateAsync` en reservas y expiraciones TTL), clasificación `tipoCierre` conforme a `DEC-03` y coexistencia intacta con `HechoReportable` (RF-33/34/40).
- **Cuadre PostgreSQL 16 + Outbox (`OutboxMovimientoFinancieroRf23IntegrationTests.cs`):** recorrido completo del ciclo financiero de 13 pasos validando cuadre exacto entre `GET /balance` y `programas.outbox_message`, migración `Up()`/`Down()` y cero duplicados en replays idempotentes o rechazos `409`.
- **Límites de alcance verificados:** `0` archivos modificados en `Apps/services/ms-aud/`, `ms-becas/`, `ms-postulaciones/`, `ms-plt/`, `frontend/` ni `compose.yaml`.

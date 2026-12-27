# Proposal

## Why

El cliente `MovimientosPresupuestoProgramaClient` de `MS-BEC` en la rama `feature/rf19-movimientos-presupuesto-ms-beca` mantiene deshabilitada la bandera `Clientes:Programas:MovimientosPresupuestoContratoConfirmado` a la espera de cerrar formalmente la **Tarea 2.1** del lado de `MS-PRG`. Aunque `MS-PRG` ya expone `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con idempotencia en PostgreSQL, faltan: (1) incluir `huellaPayload` de forma aditiva en el acuse `200 OK`, (2) exponer el endpoint de reconciliación `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` para recuperación ante ACK perdido, (3) pruebas de integración en PostgreSQL real (`Testcontainers`) para movimientos e idempotencia, y (4) la documentación contractual y evidencia formal que permita a `MS-BEC` habilitar el contrato sin tocar código de `MS-BEC`.

## What Changes

- **Acuse `200 OK` aditivo en `POST /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto`:**
  - Agregar el campo opcional `string? HuellaPayload = null` a `MovimientoPresupuestoInternoAcuseDto` y poblarlo con la huella SHA-256 hex calculada en `RegistrarMovimientoPresupuestoInternoCommandHandler` (persistida y devuelta tanto en la ejecución inicial como en el replay `200 OK`).
  - Mantener sin cambios el cuerpo de solicitud (`becaId`, `periodoAcademicoId`, `referenciaId`, `tipoMovimiento`, `monto`), los 4 tipos (`DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`), el encabezado obligatorio `Idempotency-Key`, el scope PBAC `programas:asignar_cupos` y los códigos `409 Conflict` (`IDEMPOTENCY_KEY_CONFLICTO` y reglas financieras del agregado `ProgramaBeca`).
- **Endpoint de reconciliación `GET /internal/v1/programas/{programaBecaId:guid}/movimientos-presupuesto/por-clave/{clave}` (0 migraciones EF Core):**
  - Extender `IIdempotenciaOperacionStore` / `IdempotenciaOperacionStore` con lectura no mutante por `(claveIdempotencia, operacion)` que retorne la respuesta deserializada y `HuellaPayload`.
  - Agregar `ObtenerMovimientoPresupuestoPorClaveQuery` y `ObtenerMovimientoPresupuestoPorClaveQueryHandler`, validando `programaBecaId` y `clave` (`1..200` caracteres, sin caracteres de control → `400`), leyendo de `programas.idempotencia_operaciones` y verificando pertenencia del `movimientoId` al `programaBecaId` en `programas.movimientos_presupuestarios`.
  - Exponer la ruta en `ProgramasInternosController` bajo `[Authorize(Policy = PermisosPrograma.Leer)]` (`programas:leer`), devolviendo `200 OK` con `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` (completando `huellaPayload` desde `registro.HuellaPayload` si no viniera en un JSON histórico) o `404 MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO` si la clave no existe o corresponde a otro programa.
- **Pruebas API y PostgreSQL real (`Testcontainers`):**
  - Ampliar `ContratosInternosApiIntegrationTests` para cubrir `400 VALIDACION_INVALIDA`, `404 PROGRAMA_BECA_NO_ENCONTRADO` y verificación de `huellaPayload` en `POST /movimientos-presupuesto`, y la matriz `200`/`400`/`401`/`403`/`404` en `GET /por-clave/{clave}` (incluyendo codificación URL y aislamiento entre programas).
  - Crear `IdempotenciaMovimientosPostgreSqlTests` (Testcontainers PostgreSQL 16) cubriendo ACK durable, replay `200 OK`, `409 IDEMPOTENCY_KEY_CONFLICTO`, no contaminación tras fallo financiero (`409 SALDO_COMPROMETIDO_INSUFICIENTE`), recuperación de ACK perdido vía `GET /por-clave/{clave}` (y `404` en ausente/otro programa) y colisión concurrente sobre `ux_idempotencia_operaciones_clave_operacion`.
- **Documentación oficial y evidencia formal:**
  - Crear `docs/contratos/ms-prg/movimientos-presupuesto.md` con contrato oficial (`POST` + `GET`), DTOs, tabla de errores HTTP (`400`/`401`/`403`/`404`/`409`), scopes PBAC, audiencia `ascenso-api`, política de idempotencia/reconciliación y sección de handoff para `MS-BEC`.
  - Actualizar `docs/contratos/ms-prg/evidencia-integracion.md` agregando la sección de cierre de la **Tarea 2.1**.
  - Actualizar únicamente las notas de estado del lado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md` y `docs/contratos/ms-bec/identidad-integraciones.md` enlazando el contrato oficial.

## Capabilities

### New Capabilities
<!-- Ninguna capacidad raíz nueva; el contrato pertenece al módulo existente ms-prg/presupuesto -->

### Modified Capabilities
- `ms-prg/presupuesto`: Ampliar el contrato de `POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto` con el campo aditivo `huellaPayload`, agregar la consulta de reconciliación `GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}` y exigir verificación transaccional de idempotencia y recuperación de ACK perdido para movimientos en PostgreSQL real.

## Impact

- **Microservicio afectado:** exclusivamente `Apps/services/ms-prg/` (`Domain`, `Application`, `Infrastructure`, `Api` y `tests/Ascenso.Programas.IntegrationTests`).
- **Base de datos / Migraciones:** **0 migraciones EF Core**; se reutilizan `programas.idempotencia_operaciones` (índice único `ux_idempotencia_operaciones_clave_operacion`) y `programas.movimientos_presupuestarios`.
- **Documentación:** `docs/contratos/ms-prg/movimientos-presupuesto.md`, `docs/contratos/ms-prg/evidencia-integracion.md`, y notas de estado `MS-PRG` en `docs/contratos/ms-bec/acuerdos-pendientes.md` e `identidad-integraciones.md`.
- **Fuera de alcance explícito:** no se modifica ningún archivo en `Apps/services/ms-becas/`, `ms-pos`, `ms-plt`, `frontend/` ni `compose.yaml`.

# Contrato Oficial Interno — Movimientos Presupuestarios y Reconciliación (`MS-PRG` ↔ `MS-BEC`)

> **Estado:** **Cerrado y verificado en `MS-PRG` (Tarea 2.1).** Contrato oficial 1:1 con `MovimientosPresupuestoProgramaClient` de `MS-BEC`, respaldado por pruebas de API e integración real en PostgreSQL 16 (`Testcontainers`).
>
> **Reglas aplicables:** `DEC-08` (sin tablas espejo en `MS-BEC`), `RN-PRG-03` (sin doble descuento ni sobreasignación) y `RF-12` / `RF-19` / `RF-20` / `RF-21` / `RF-22`.

---

## 1. Seguridad, audiencia y encabezados

| Concepto | Valor oficial en `MS-PRG` |
| :--- | :--- |
| **Autenticación** | Bearer JWT S2S emitido por Keycloak (`client_credentials`, p. ej. `ms-bec-internal`) |
| **Audiencia JWT (`aud`)** | `ascenso-api` (configurado por defecto en `Keycloak:Audience`; sin esta audiencia responde `401 Unauthorized`) |
| **PBAC en `POST /movimientos-presupuesto`** | `programas:asignar_cupos` (`403 PERMISO_DENEGADO` si falta) |
| **PBAC en `GET /movimientos-presupuesto/por-clave/{clave}`** | `programas:leer` (`403 PERMISO_DENEGADO` si falta) |
| **`Idempotency-Key`** | Obligatorio en `POST` (`1..200` caracteres, sin caracteres de control). Se recomienda usar solo caracteres URL-safe (`[A-Za-z0-9._:-]`) y **evitar `/`** para compatibilidad con proxies/segmentos de ruta en `GET /por-clave/{clave}`. |
| **`X-Correlation-Id`** | Opcional (UUID válido). Se propaga a `programas.movimientos_presupuestarios.correlacion_id`; si falta o no es UUID válido, `MS-PRG` genera un `UUIDv7` de respaldo. |

---

## 2. Registrar movimiento presupuestario (`POST`)

```http
POST /internal/v1/programas/{programaBecaId}/movimientos-presupuesto
Authorization: Bearer <service-token>
Idempotency-Key: <clave-estable-1..200>
X-Correlation-Id: <uuid-opcional>
Content-Type: application/json
```

### Solicitud JSON

```json
{
  "becaId": "01966000-0000-7000-8000-000000000902",
  "periodoAcademicoId": "01966000-0000-7000-8000-000000000901",
  "referenciaId": "01966000-0000-7000-8000-000000000961",
  "tipoMovimiento": "DESEMBOLSO_CONFIRMADO",
  "monto": 500.00
}
```

### Reglas de campos y efecto contable

| `tipoMovimiento` | Regla de `monto` | Efecto atómico sobre bolsas de `ProgramaBeca` | Asiento en `movimientos_presupuestarios` |
| :--- | :--- | :--- | :--- |
| `DESEMBOLSO_CONFIRMADO` | `> 0.00` (máx. 2 decimales) | `comprometidoBecasActivas -= monto`, `presupuestoEjecutado += monto`. No altera `presupuestoDisponible` ni cupos. | `CONFIRMACION_DESEMBOLSO` |
| `SUSPENSION` | `>= 0.00` (máx. 2 decimales) | `comprometidoBecasActivas -= monto`, `comprometidoBecasSuspendidas += monto`, `cuposOcupados -= 1`, `cuposSuspendidos += 1`. No altera `presupuestoDisponible` ni `cuposDisponibles`. | `SUSPENSION_BECA` |
| `REANUDACION` | `>= 0.00` (máx. 2 decimales) | `comprometidoBecasSuspendidas -= monto`, `comprometidoBecasActivas += monto`, `cuposSuspendidos -= 1`, `cuposOcupados += 1`. No altera `presupuestoDisponible` ni `cuposDisponibles`. | `REANUDACION_BECA` |
| `REVOCACION` | `>= 0.00` (máx. 2 decimales) | Con `reservaId` libera el saldo y el cupo de la oferta confirmada pendiente. En becas activas o suspendidas descuenta el monto y un cupo desde su bolsa vigente, restituyéndolos a `presupuestoDisponible` y `cuposDisponibles`. No altera `presupuestoEjecutado`. Rechaza doble cierre terminal (`BECA_YA_LIQUIDADA`). | `REVOCACION_BECA` |

Al revocar una oferta pendiente se envían `referenciaId=ofertaId`, `reservaId` y el monto íntegro reservado. Se comprueban tipo, estado, programa, periodo, referencia, importe y vínculo de beca cuando existe. Ante una discrepancia se rechaza la operación sin recurrir a otras bolsas. La causa sigue siendo `REVOCACION_DEFINITIVA`. Tanto el POST como la consulta por clave devuelven `reservaId` en el acuse.

### Respuesta `200 OK` (ejecución inicial y replay idempotente)

El `200 OK` se emite **únicamente después de confirmar la transacción PostgreSQL** que persiste el asiento inmutable en `programas.movimientos_presupuestarios`, actualiza `programas.programas_beca` y registra el acuse + huella SHA-256 en `programas.idempotencia_operaciones`:

```json
{
  "movimientoId": "0199a0b1-0000-7000-8000-000000000001",
  "referenciaId": "01966000-0000-7000-8000-000000000961",
  "claveIdempotencia": "desembolso-confirmado-01966000-0000-7000-8000-000000000961",
  "estado": "REGISTRADO",
  "huellaPayload": "3a7bd3e2360a3d29eea436fcfb7e44c735d117c42d1c1835420b6b9942dd4f1b"
}
```

---

## 3. Reconciliar movimiento por clave (`GET /por-clave/{clave}`)

Operación **de solo lectura** diseñada para recuperar el acuse tras una respuesta HTTP perdida (`ACK perdido`) sin reejecutar mutaciones ni generar nuevos asientos:

```http
GET /internal/v1/programas/{programaBecaId}/movimientos-presupuesto/por-clave/{clave}
Authorization: Bearer <service-token>
X-Correlation-Id: <uuid-opcional>
```

- `{clave}` debe viajar codificada con porcentaje en la URL (`Uri.EscapeDataString(clave)`). ASP.NET Core decodifica el segmento automáticamente.
- `MS-PRG` consulta `programas.idempotencia_operaciones` por `(clave, "PROGRAMA_MOVIMIENTO_PRESUPUESTO")` (índice único `ux_idempotencia_operaciones_clave_operacion`) y valida que el `movimientoId` pertenezca a `{programaBecaId}` en `programas.movimientos_presupuestarios` (aislamiento estricto por programa, `0` migraciones EF Core).
- **Respuesta `200 OK`:** devuelve exactamente el mismo DTO de acuse `{ movimientoId, referenciaId, claveIdempotencia, estado: "REGISTRADO", huellaPayload }` (completando `huellaPayload` desde `programas.idempotencia_operaciones.huella_payload` incluso si un registro histórico no lo incluía en `respuesta_json`).
- **Respuesta `404 Not Found` (`MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO`):** si la clave nunca fue comprometida exitosamente o pertenece a otro `programaBecaId`.

---

## 4. Política de idempotencia y recuperación

- **Unicidad:** índice único `ux_idempotencia_operaciones_clave_operacion` sobre `(clave_idempotencia, operacion = "PROGRAMA_MOVIMIENTO_PRESUPUESTO")`.
- **Huella determinista (`huellaPayload`):** SHA-256 hex en minúsculas de `operacion | programaBecaId | becaId | periodoAcademicoId | referenciaId | tipoMovimiento | monto(0.00)`. Para la revocación de oferta pendiente se añade `|reservaId` en formato UUID D. Se conserva la huella anterior si el campo está ausente.
- **Replay idéntico (`POST` con misma clave y misma huella):** devuelve `200 OK` con el mismo `movimientoId`, `referenciaId`, `claveIdempotencia`, `estado: "REGISTRADO"` y `huellaPayload`, sin modificar saldos ni duplicar filas.
- **Conflicto de payload (`POST` con misma clave y huella distinta):** rechaza con `409 Conflict` y `codigo = "IDEMPOTENCY_KEY_CONFLICTO"` (sin alterar estado).
- **No contaminación ante fallos previos:** si una solicitud falla por validación (`400`), inexistencia (`404`) o regla financiera (`409`), la transacción se revierte y no se inserta fila alguna en `programas.idempotencia_operaciones`, permitiendo reintentar limpiamente con la misma clave.
- **Concurrencia:** ante solicitudes simultáneas con la misma clave, la violación única en PostgreSQL converge al único resultado comprometido sin doble descuento.

---

## 5. Tabla oficial de respuestas y errores (`application/problem+json`)

> **Nota sobre `409` vs `422`:** En `MS-PRG`, las reglas financieras y de estado de bolsa del agregado `ProgramaBeca` (saldo/cupo insuficiente o beca ya liquidada) devuelven **`409 Conflict`**, y el conflicto de huella de idempotencia devuelve **`409 IDEMPOTENCY_KEY_CONFLICTO`**. `MovimientosPresupuestoProgramaClient` de `MS-BEC` trata cualquier estado distinto de `200 OK` en `POST` como fallo cerrado (`503 DEPENDENCIA_NO_DISPONIBLE`) y `404` en `GET /por-clave/{clave}` como `null`.

| HTTP | `ProblemDetails.Extensions["codigo"]` | Aplica a | Causa |
| :--- | :--- | :--- | :--- |
| `200` | — | `POST`, `GET` | Movimiento registrado / replay idempotente / reconciliado con `estado = "REGISTRADO"` y `huellaPayload`. |
| `400` | `IDEMPOTENCY_KEY_REQUERIDA` | `POST`, `GET` | Clave ausente, vacía, `> 200` caracteres o con caracteres de control. |
| `400` | `VALIDACION_INVALIDA` | `POST` | UUID vacío, `tipoMovimiento` inválido, `monto < 0`, más de 2 decimales o `monto == 0` en `DESEMBOLSO_CONFIRMADO`. |
| `400` | `SOLICITUD_INVALIDA` | `GET` | `programaBecaId` vacío (`Guid.Empty`). |
| `401` | — | `POST`, `GET` | Token ausente, expirado, firma inválida o sin audiencia `ascenso-api`. |
| `403` | `PERMISO_DENEGADO` | `POST`, `GET` | Falta `programas:asignar_cupos` (`POST`) o `programas:leer` (`GET`). |
| `404` | `PROGRAMA_BECA_NO_ENCONTRADO` | `POST` | El `programaBecaId` no existe. |
| `404` | `MOVIMIENTO_PRESUPUESTO_NO_ENCONTRADO` | `GET` | No existe asiento comprometido para esa clave en ese `programaBecaId`. |
| `409` | `IDEMPOTENCY_KEY_CONFLICTO` | `POST` | Misma `Idempotency-Key` reutilizada con payload diferente. |
| `409` | `SALDO_COMPROMETIDO_INSUFICIENTE` | `POST` | `comprometidoBecasActivas < monto`. |
| `409` | `CUPO_COMPROMETIDO_INSUFICIENTE` | `POST` | `cuposOcupados < 1`. |
| `409` | `SALDO_SUSPENDIDO_INSUFICIENTE` | `POST` | `comprometidoBecasSuspendidas < monto`. |
| `409` | `CUPO_SUSPENDIDO_INSUFICIENTE` | `POST` | `cuposSuspendidos < 1`. |
| `409` | `BECA_YA_LIQUIDADA` | `POST` | Intento de `REVOCACION` sobre una beca con cierre terminal previo (`REVOCACION_BECA` o `CONCLUSION_BECA`). |

---

## 6. Handoff para `MS-BEC`

Para completar la **Tarea 2.1** del lado de `MS-BEC` sobre `feature/rf19-movimientos-presupuesto-ms-beca`:
1. Habilitar `Clientes:Programas:MovimientosPresupuestoContratoConfirmado = true` en la configuración del entorno integrado.
2. Verificar que el token S2S de `ms-bec-internal` incluya audiencia `ascenso-api` y permisos PBAC `programas:asignar_cupos` (para `POST`) y `programas:leer` (para `GET /por-clave/{clave}`).
3. Ejecutar la prueba integrada `MS-BEC → MS-PRG` cubriendo desembolso confirmado, suspensión, reanudación, revocación y reconciliación tras ACK perdido vía `GET /por-clave/{clave}`.

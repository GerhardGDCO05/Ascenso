# Contrato Interno: Ciclo de Reservas Presupuestarias y de Cupos (`MS-PRG` ↔ `MS-BEC`)

**Estado de este documento:** oficial e implementado en `MS-PRG` (cierre formal de **Tarea 1.3**).
**Compatibilidad:** validado 1:1 con `ProgramasClient.cs` de `MS-BEC` y alineado con `DEC-08`, §6.2 y `RN-PRG-03` del [DDD V7](../../Explicacion_del_DDD_V7.md).

---

## 1. Seguridad, audiencia y cabeceras obligatorias

- **Autenticación:** OAuth 2.0 Client Credentials sobre Keycloak (realm `ascenso`), cliente S2S `ms-bec-internal`.
- **Audiencia JWT:** `ascenso-api` (validada por defecto en `MS-PRG` mediante `Keycloak:Audience = "ascenso-api"`; un token sin esa audiencia recibe `401 Unauthorized`).
- **Permisos PBAC (`permissions` del scope `ascenso-permissions`):**
  - `programas:leer` para consultas internas (`GET /condiciones`, `GET /disponibilidad`, etc.).
  - `programas:asignar_cupos` para las 4 rutas `POST` del ciclo de reservas.
  - Sin token autenticado → `401 Unauthorized`.
  - Sin permiso requerido → `403 Forbidden` (`ProblemDetails` con `codigo: "PERMISO_DENEGADO"`).
- **Cabeceras en las 4 rutas `POST`:**
  - `Idempotency-Key` (**obligatoria**): cadena no vacía de máximo `200` caracteres, sin caracteres de control. Si falta o es inválida → `400 Bad Request` (`codigo: "IDEMPOTENCY_KEY_REQUERIDA"`).
  - `X-Correlation-Id` (**recomendada / propagada**): UUID de trazabilidad distribuida. Si viene informada como UUID válido distinto de vacío, `MS-PRG` la propaga al `MovimientoPresupuestario` y a los eventos de integración (`PresupuestoProgramaReservado`, `PresupuestoProgramaConfirmado`, `ReservaPresupuestoLiberada`); si falta o no es UUID válido, `MS-PRG` genera un `UUIDv7` sin rechazar la solicitud.

---

## 2. Rutas oficiales del ciclo de reservas

| Operación | Método y Ruta | Permiso | Éxito HTTP | Cuerpo |
| :--- | :--- | :--- | :--- | :--- |
| Crear reserva atómica (`C2`) | `POST /internal/v1/programas/{programaBecaId:guid}/reservas` | `programas:asignar_cupos` | `201 Created` (`200 OK` en replay) | JSON `ReservarPresupuestoInternoRequest` |
| Confirmar reserva | `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/confirmar` | `programas:asignar_cupos` | `200 OK` | Sin cuerpo |
| Activar reserva | `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/activar` | `programas:asignar_cupos` | `200 OK` | Sin cuerpo |
| Liberar reserva | `POST /internal/v1/programas/{programaBecaId:guid}/reservas/{reservaId:guid}/liberar` | `programas:asignar_cupos` | `200 OK` | Opcional: `{ "motivo": "..." }` |

---

### Continuidad de la cadena

Para una oferta nueva se envían `becaId`, el monto del periodo y un cupo. Para RENOVACION vinculada se envían la solicitud en `referenciaId`, la sucesora en `becaId`, `becaAnteriorId`, `reservaAnteriorId`, `saldoAnterior`, periodo de destino, nuevo monto completo y `cupos=0`. El acuse reproduce los campos de vinculación y la huella cubre sus valores.

MS-PRG contrasta el compromiso de origen con los desembolsos. Se inmoviliza solo `max(0, monto - saldoAnterior)` y solo se devuelve esa diferencia si se libera o expira antes de la activación. Al activar se sustituye el saldo anterior por el nuevo monto y se conserva un cupo. Una continuidad activada requiere un movimiento terminal para cerrar. Estas reglas prevalecen sobre la matriz general para renovaciones vinculadas. Véase el [ciclo financiero](../ms-bec/ciclo-financiero.md).

## 3. Estados serializados y matriz de transiciones

`MS-PRG` serializa los estados del ciclo interno **exactamente** con los códigos consumidos por `ProgramasClient.cs` de `MS-BEC`:

| Estado en dominio (`MS-PRG`) | Valor JSON serializado (oficial) | Significado operativo |
| :--- | :--- | :--- |
| `EstadoReservaPresupuestaria.Reservada` | `PENDIENTE` | Cupo y monto descontados atómicamente (`C2`) con TTL de 5 minutos (`expiraEn`). |
| `EstadoReservaPresupuestaria.Confirmada` | `CONFIRMADA` | Oferta emitida y confirmada; excluida de expiración automática por TTL. |
| `EstadoReservaPresupuestaria.Activada` | `ACTIVADA` | Beca activada; saldo transferido de `presupuestoReservado` a `comprometidoBecasActivas` y cupo de `cuposReservados` a `cuposOcupados` **sin doble descuento** (`RN-PRG-03`). |
| `EstadoReservaPresupuestaria.Liberada` | `LIBERADA` | Estado terminal; cupo y saldo restituidos al disponible (por liberación explícita o por `EXPIRACION_AUTOMATICA_TTL`). |

### Matriz de transiciones válidas y bloqueos

| Estado actual | Operación | Resultado | Efecto en bolsas |
| :--- | :--- | :--- | :--- |
| `PENDIENTE` (`ExpiraEn > ahoraUtc`) | `POST .../confirmar` | `200 OK` → `CONFIRMADA` | Mantiene saldo en `presupuestoReservado` y cupos en `cuposReservados`. |
| `PENDIENTE` (`ExpiraEn <= ahoraUtc`, antes del job) | `POST .../confirmar` | `409 Conflict` (`RESERVA_EXPIRADA`) | Sin cambios ni fila en `idempotencia_operaciones`. |
| `CONFIRMADA` (incluso si `ExpiraEn <= ahoraUtc`) | `POST .../activar` | `200 OK` → `ACTIVADA` | `presupuestoReservado -= monto`, `comprometidoBecasActivas += monto`, `cuposReservados -= cupos`, `cuposOcupados += cupos`. Disponible intacto. Encola `PresupuestoProgramaConfirmado` v1 en Outbox. |
| `PENDIENTE` (vigente o vencida antes del job) o `CONFIRMADA` | `POST .../liberar` | `200 OK` → `LIBERADA` | `presupuestoReservado -= monto`, `cuposReservados -= cupos`. Restituye disponible. Encola `ReservaPresupuestoLiberada`. |
| `ACTIVADA` (sin cierre terminal previo) | `POST .../liberar` | `200 OK` → `LIBERADA` | `comprometidoBecasActivas -= monto`, `cuposOcupados -= cupos`. Restituye disponible. Encola `ReservaPresupuestoLiberada`. |
| `ACTIVADA` (ya liquidada por `REVOCACION_BECA` o `CONCLUSION_BECA`) | `POST .../liberar` (clave nueva) | `409 Conflict` (`RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO`) | Sin cambios (evita doble contabilidad). |
| `LIBERADA` (expirada por job o liberada) | `confirmar` / `activar` / `liberar` (clave nueva) | `409 Conflict` (`TRANSICION_ESTADO_RESERVA_INVALIDA`) | Sin cambios. |
| `PENDIENTE` | `POST .../activar` | `409 Conflict` (`TRANSICION_ESTADO_RESERVA_INVALIDA`) | Sin cambios. |
| `ACTIVADA` | `POST .../confirmar` / `POST .../activar` (clave nueva) | `409 Conflict` (`TRANSICION_ESTADO_RESERVA_INVALIDA`) | Sin cambios. |

---

## 4. Catálogo de códigos de error (`ProblemDetails`)

Todas las respuestas de error siguen RFC 7807 (`application/problem+json`) con `extensions.codigo`:

| HTTP | `codigo` | Cuándo ocurre |
| :--- | :--- | :--- |
| `400` | `IDEMPOTENCY_KEY_REQUERIDA` | Falta `Idempotency-Key`, está vacía, supera 200 caracteres o contiene caracteres de control. |
| `400` | `TIPO_REFERENCIA_INVALIDO` / `MONTO_RESERVA_INVALIDO` / `CUPOS_RESERVA_INVALIDOS` / `VALIDACION_INVALIDA` | Error de validación de payload en `POST /reservas` o identificadores vacíos. |
| `401` | — | Token ausente, expirado, firma inválida o sin audiencia `ascenso-api`. |
| `403` | `PERMISO_DENEGADO` | Token autenticado sin permiso `programas:asignar_cupos`. |
| `404` | `PROGRAMA_BECA_NO_ENCONTRADO` | `programaBecaId` no existe en `MS-PRG`. |
| `404` | `RESERVA_PRESUPUESTARIA_NO_ENCONTRADA` | `reservaId` no existe dentro del programa indicado. |
| `409` | `SIN_CUPO_O_PRESUPUESTO` | `POST /reservas`: sin cupos o presupuesto disponible suficiente (incluyendo contención concurrente `C2`). |
| `409` | `IDEMPOTENCY_KEY_CONFLICTO` | Reutilización de una `Idempotency-Key` ya completada para la misma operación con un payload/recurso distinto. |
| `409` | `RESERVA_EXPIRADA` | `POST /confirmar` sobre una reserva `PENDIENTE` cuyo `expiraEn <= ahoraUtc` antes de que corra el job de expiración. |
| `409` | `TRANSICION_ESTADO_RESERVA_INVALIDA` | Transición no permitida desde el estado actual (incluye reservas ya expiradas por job en estado `LIBERADA` o ya `ACTIVADA`). |
| `409` | `RESERVA_YA_LIQUIDADA_POR_MOVIMIENTO` | `POST /liberar` sobre reserva `ACTIVADA` cuya referencia ya tiene cierre terminal (`REVOCACION_BECA` o `CONCLUSION_BECA`). |
| `409` | `ESTADO_PROGRAMA_INVALIDO_PARA_OPERACION` | El programa no está en estado operativo (`ACTIVO` o `CONFIGURADO`). |

> **Aclaración contractual sobre `422 CONVENIO_VENCIDO`:**
> La validación de vigencia del convenio universitario (`422 CONVENIO_VENCIDO`) se ejecuta en `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId=...&periodoId=...`, que es la precondición de emisión de oferta en `MS-BEC`. El payload de `POST /internal/v1/programas/{programaBecaId}/reservas` no transporta `universidadAliadaId` ni `carreraId`, por lo que `POST /reservas` no devuelve `422 CONVENIO_VENCIDO`. El mapeo de `422 CONVENIO_VENCIDO` en `ProgramasClient.CrearRechazoAsync` se conserva como compatibilidad defensiva sin requerir cambios en el payload.

---

## 5. Idempotencia, retención y recuperación ante ACK perdido

- **Tabla y unicidad:** `programas.idempotencia_operaciones` con índice único `ux_idempotencia_operaciones_clave_operacion` sobre `(clave_idempotencia, operacion)`.
  - Operaciones registradas: `PROGRAMA_RESERVAR`, `PROGRAMA_RESERVA_CONFIRMAR`, `PROGRAMA_RESERVA_ACTIVAR`, `PROGRAMA_RESERVA_LIBERAR`.
  - Huella criptográfica: SHA-256 canónico sobre la operación y los parámetros relevantes del request (`programaBecaId`, `referenciaTipo`, `referenciaId`, `periodoAcademicoId`, `monto`, `cupos`, `reservaId`, `motivo`).
- **Política de retención actual:** los registros se persisten en la misma transacción que la mutación y actualmente se retienen sin purga automática (con índice `ix_idempotencia_operaciones_fecha_creacion` preparado para una política futura de depuración ≥ 30 días).
- **Recuperación ante ACK perdido:**
  1. **Fallo antes de persistir:** cualquier error de validación o negocio (`400`, `404`, `409 SIN_CUPO_O_PRESUPUESTO`, `409 RESERVA_EXPIRADA`, etc.) hace rollback y **no** guarda fila en `programas.idempotencia_operaciones`.
  2. **Fallo después de persistir (ACK HTTP perdido):** el cliente reintenta con exactamente la misma `Idempotency-Key` y el mismo payload; `MS-PRG` devuelve `200 OK` con el JSON originalmente persistido sin duplicar cupos, saldos, movimientos ni mensajes en el Outbox.
  3. **Colisión concurrente:** ante dos peticiones simultáneas con la misma `(clave_idempotencia, operacion)` y mismo payload, `IdempotenciaOperacionStore` captura la violación de `ux_idempotencia_operaciones_clave_operacion`, revierte la transacción perdedora y devuelve el resultado comprometido por la ganadora.
  4. **Reserva expirada durante el reintento:**
     - Si el cliente reintenta `POST /reservas` con la **misma `Idempotency-Key`** después de que el job expiró la reserva por TTL, `MS-PRG` devuelve el acuse cacheado de creación (`200 OK`, sin volver a descontar saldo ni cupo) y el siguiente `POST /confirmar` (con su propia clave `confirmar-{ofertaId}`) es rechazado limpiamente con `409 TRANSICION_ESTADO_RESERVA_INVALIDA`.
     - Si el cliente intenta `POST /confirmar` con una clave nueva sobre una reserva vencida antes del job, recibe `409 RESERVA_EXPIRADA` sin registrar clave de idempotencia.

---

## 6. Esquemas OpenAPI 3.1 y ejemplos reales

```yaml
openapi: 3.1.0
info:
  title: MS-PRG — API Interna de Reservas Presupuestarias
  version: 1.0.0
components:
  securitySchemes:
    KeycloakS2S:
      type: oauth2
      flows:
        clientCredentials:
          tokenUrl: /realms/ascenso/protocol/openid-connect/token
          scopes:
            programas:asignar_cupos: Reservar, confirmar, activar y liberar cupos y presupuesto
  schemas:
    ReservarPresupuestoInternoRequest:
      type: object
      required: [referenciaTipo, referenciaId, periodoAcademicoId, monto, cupos]
      properties:
        referenciaTipo:
          type: string
          enum: [OFERTA_BECA, RENOVACION]
        referenciaId:
          type: string
          format: uuid
        periodoAcademicoId:
          type: string
          format: uuid
        monto:
          type: number
          format: decimal
          exclusiveMinimum: 0
        cupos:
          type: integer
          minimum: 0
        becaId:
          type: ["string", "null"]
          format: uuid
        becaAnteriorId:
          type: ["string", "null"]
          format: uuid
        reservaAnteriorId:
          type: ["string", "null"]
          format: uuid
        saldoAnterior:
          type: ["number", "null"]
          minimum: 0
          multipleOf: 0.01
    LiberarReservaInternaRequest:
      type: object
      properties:
        motivo:
          type: ["string", "null"]
    ReservaPresupuestoInternaDto:
      type: object
      required: [reservaId, estado, monto, cupos, expiraEn]
      properties:
        reservaId:
          type: string
          format: uuid
        estado:
          type: string
          enum: [PENDIENTE, CONFIRMADA, ACTIVADA, LIBERADA]
        monto:
          type: number
          format: decimal
        cupos:
          type: integer
        becaId:
          type: ["string", "null"]
          format: uuid
        becaAnteriorId:
          type: ["string", "null"]
          format: uuid
        reservaAnteriorId:
          type: ["string", "null"]
          format: uuid
        saldoAnterior:
          type: ["number", "null"]
          minimum: 0
          multipleOf: 0.01
        expiraEn:
          type: string
          format: date-time
```

### Ejemplo 1: Crear reserva (`201 Created`)

```http
POST /internal/v1/programas/01966000-0000-7000-8000-000000000801/reservas HTTP/1.1
Authorization: Bearer <token-s2s-aud-ascenso-api-programas:asignar_cupos>
Idempotency-Key: oferta-01966000-0000-7000-8000-000000000809
X-Correlation-Id: 01966000-0000-7000-8000-000000000899
Content-Type: application/json

{
  "referenciaTipo": "OFERTA_BECA",
  "referenciaId": "01966000-0000-7000-8000-000000000809",
  "periodoAcademicoId": "01966000-0000-7000-8000-000000000802",
  "monto": 2000.00,
  "cupos": 1
}
```

```http
HTTP/1.1 201 Created
Content-Type: application/json

{
  "reservaId": "01966000-0000-7000-8000-000000000850",
  "estado": "PENDIENTE",
  "monto": 2000.00,
  "cupos": 1,
  "expiraEn": "2026-06-15T10:05:00+00:00"
}
```

### Ejemplo 2: Confirmar (`200 OK`), Activar (`200 OK`) y Liberar (`200 OK`)

```http
POST /internal/v1/programas/01966000-0000-7000-8000-000000000801/reservas/01966000-0000-7000-8000-000000000850/activar HTTP/1.1
Authorization: Bearer <token-s2s-aud-ascenso-api-programas:asignar_cupos>
Idempotency-Key: activar-01966000-0000-7000-8000-000000000809
X-Correlation-Id: 01966000-0000-7000-8000-000000000899
```

```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "reservaId": "01966000-0000-7000-8000-000000000850",
  "estado": "ACTIVADA",
  "monto": 2000.00,
  "cupos": 1,
  "expiraEn": "2026-06-15T10:05:00+00:00"
}
```

# Contratos de Eventos de Integración de `MS-PRG`

**Estado de este documento:** oficial e implementado en `MS-PRG` (cierre formal de **Tarea 1.6**).
El contrato legible por máquina en AsyncAPI 3.0.0 se encuentra en [asyncapi.json](./asyncapi.json).

---

## 1. Transporte, Outbox, reentrega y deduplicación

- **Broker y transporte:** RabbitMQ sobre MassTransit (`Mensajeria:Transporte = "RabbitMq"` en entornos desplegados; `"InMemory"` en pruebas aisladas).
- **Garantía de publicación:** MassTransit Entity Framework Core Outbox sobre PostgreSQL (`programas.outbox_state`, `programas.outbox_message`). Cada evento se persiste en la misma transacción que la mutación de dominio en `ProgramaBeca`, garantizando atomicidad (rollback = `0` mensajes en Outbox) y entrega ***at-least-once***.
- **Deduplicación en eventuales consumidores:** todo mensaje incluye un `eventId` único (UUIDv7) generado a partir del hecho de dominio. Los consumidores deben implementar Inbox/idempotencia por `eventId` para tolerar reentregas sin duplicar efectos.
- **Trazabilidad:** `correlationId` propaga el `X-Correlation-Id` recibido en la solicitud HTTP interna (o un UUIDv7 generado si no vino informado).
- **Privacidad:** los eventos de presupuesto de `MS-PRG` no contienen PII (nombres, correos, documentos civiles ni datos socioeconómicos).

---

## 2. Contrato oficial v1: `PresupuestoProgramaConfirmado`

- **Exchange RabbitMQ:** `Ascenso.Programas:PresupuestoProgramaConfirmado`
- **Tipo de exchange:** `fanout` (MassTransit)
- **Routing key:** `""` (vacía; enrutamiento por fanout)
- **Versión del contrato:** `1` (`version = 1`)
- **Momento exacto de publicación:**
  - **Flujo interno oficial (`MS-BEC` / `RF-16`):** al ejecutarse `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar` (`ActivarReservaInternaCommandHandler`), dentro de la misma transacción EF Core que transiciona la reserva `CONFIRMADA → ACTIVADA` (`estadoReserva = "ACTIVADA"`).
  - **Flujo clásico (`/api/v1`):** `ConfirmarReservaPresupuestoCommandHandler` mantiene compatibilidad estructural emitiendo el mismo contrato v1 con `estadoReserva = "CONFIRMADA"` y `presupuestoEjecutadoResultante` actualizado.
- **No duplicación en productor:** un replay idempotente de `POST /activar` con la misma `Idempotency-Key` devuelve `200 OK` desde `programas.idempotencia_operaciones` sin volver a encolar el evento; un intento con clave nueva sobre una reserva ya `ACTIVADA` responde `409 TRANSICION_ESTADO_RESERVA_INVALIDA` sin publicar en Outbox.

### Esquema del payload (`PresupuestoProgramaConfirmado` v1)

| Campo JSON (camelCase) | Tipo | Descripción |
| :--- | :--- | :--- |
| `eventId` | `string` (`uuid`) | Identificador único del evento (clave de deduplicación/Inbox). |
| `programaBecaId` | `string` (`uuid`) | Identificador del `ProgramaBeca`. |
| `reservaId` | `string` (`uuid`) | Identificador de la `ReservaPresupuestaria` activada/confirmada. |
| `referenciaExternaId` | `string` (`uuid`) | Identificador de la referencia externa (`ofertaId` o `solicitudRenovacionId`). |
| `periodoAcademicoId` | `string` | Identificador del período académico (UUID en formato `"D"` en el flujo interno). |
| `montoConfirmado` | `number` (`decimal`) | Monto de la reserva activada/confirmada (2 decimales, USD). |
| `presupuestoEjecutadoResultante` | `number` (`decimal`) | Saldo real acumulado en `PresupuestoEjecutado` tras la operación (en `/activar` no se altera porque el dinero pasa a `comprometidoBecasActivas`). |
| `comprometidoBecasActivasResultante` | `number` (`decimal`) | Saldo real acumulado en `ComprometidoBecasActivas` tras la operación. |
| `presupuestoDisponibleResultante` | `number` (`decimal`) | Saldo disponible resultante del programa (`PresupuestoDisponible`) tras la operación. |
| `estadoReserva` | `string` | Estado resultante de la reserva (`"ACTIVADA"` en flujo interno `/activar`; `"CONFIRMADA"` en flujo clásico `/api/v1`). |
| `cuposOcupadosResultantes` | `integer` | Total de `CuposOcupados` del programa tras la operación. |
| `version` | `integer` | Versión del contrato del evento (`1`). |
| `correlationId` | `string` (`uuid`) | Identificador de correlación propagado desde `X-Correlation-Id` (o UUIDv7 generado). |
| `occurredAt` | `string` (`date-time` UTC) | Instante UTC en que ocurrió la transición de dominio. |

### Ejemplo de mensaje serializado (cuerpo `message` del sobre MassTransit)

```json
{
  "eventId": "01966000-0000-7000-8000-000000000991",
  "programaBecaId": "01966000-0000-7000-8000-000000000801",
  "reservaId": "01966000-0000-7000-8000-000000000850",
  "referenciaExternaId": "01966000-0000-7000-8000-000000000809",
  "periodoAcademicoId": "01966000-0000-7000-8000-000000000802",
  "montoConfirmado": 2000.00,
  "presupuestoEjecutadoResultante": 0.00,
  "comprometidoBecasActivasResultante": 2000.00,
  "cuposOcupadosResultantes": 1,
  "correlationId": "01966000-0000-7000-8000-000000000899",
  "occurredAt": "2026-09-10T12:02:00+00:00",
  "presupuestoDisponibleResultante": 8000.00,
  "estadoReserva": "ACTIVADA",
  "version": 1
}
```

---

## 3. Decisión formal sobre consumo en `MS-BEC`

**Decisión oficial:** **`MS-BEC` NO consume `PresupuestoProgramaConfirmado` y utiliza exclusivamente la respuesta HTTP síncrona `200 OK` de `POST /internal/v1/programas/{programaBecaId}/reservas/{reservaId}/activar`.**

**Sustento arquitectónico:**
1. **`DEC-08` y §6.2 del [DDD V7](../../Explicacion_del_DDD_V7.md):** establecen que toda coordinación presupuestaria entre `MS-BEC` y `MS-PRG` (condiciones, reservas, confirmaciones, activaciones, liberaciones y movimientos) se realiza mediante REST síncrono idempotente bajo `/internal/v1/...`, prohibiendo tablas espejo de `MS-PRG` en `MS-BEC`.
2. **Recuperación determinista ya implementada en `MS-BEC`:** `MS-BEC` persiste una intención duradera antes de llamar a `/activar`, exige `200 OK` con `estado == "ACTIVADA"` en `ProgramasClient.cs` y reintenta con `Idempotency-Key: activar-{ofertaId}` ante caídas o ACK perdido ([identidad-integraciones.md](../ms-bec/identidad-integraciones.md), [eventos.md](../ms-bec/eventos.md)).
3. **Rol de `PresupuestoProgramaConfirmado`:** queda publicado de forma estable (v1) en el exchange `Ascenso.Programas:PresupuestoProgramaConfirmado` para eventuales proyecciones analíticas o auditoría futura, sin acoplar el flujo transaccional de `MS-BEC`.

---

## 4. Contrato oficial v1 para RF-23: `MovimientoFinancieroPrograma` (`MS-PRG` → `MS-AUD`)

- **Sobre MassTransit:** `EventoIntegracion<MovimientoFinancieroPrograma>` en el espacio de nombres `Ascenso.Contratos.Auditoria` (sin compartir ensamblados entre microservicios).
- **Exchange RabbitMQ:** `Ascenso.Programas:MovimientoFinancieroPrograma`
- **Tipo de exchange:** `fanout` (MassTransit)
- **Routing key:** `""` (vacía; enrutamiento por fanout)
- **Versión del contrato:** `1` (`version = 1` en el sobre)
- **Garantía y orden:** publicación atómica vía EF Core Outbox (`programas.outbox_message`) en toda operación que altere presupuesto o cupos del programa. `MS-AUD` debe deduplicar por `eventId` (Inbox) y aplicar el snapshot solo si `aggregateVersion` es mayor al último `aggregateVersion` proyectado para ese `programaBecaId` (tolerando entrega fuera de orden).
- **Compatibilidad:** `EventoIntegracion<HechoReportable>` (`Ascenso.Auditoria:HechoReportable`) permanece intacto para RF-33, RF-34 y RF-40; el read model de RF-23 en `MS-AUD` se alimenta exclusivamente de `MovimientoFinancieroPrograma` para evitar doble contabilización con `DESEMBOLSO_CONFIRMADO` de `MS-BEC`.

### Matriz de `tipoOperacion` y `tipoCierre` (`DEC-03`)

| `tipoOperacion` | Operación en `MS-PRG` | `becaId` | `reservaId` | `movimientoId` | `tipoCierre` (`DEC-03`) |
| :--- | :--- | :---: | :---: | :---: | :--- |
| `ASIGNACION_PRESUPUESTO` | Asignar presupuesto de donantes | `null` | `null` | Sí | `null` |
| `REAJUSTE_DONANTE` | Reajustar/reducir asignación de donante | `null` | `null` | Sí | `null` |
| `RESERVA_OFERTA` | Crear reserva de oferta de beca | `null` | Sí | Sí | `null` |
| `RESERVA_RENOVACION` | Crear reserva de renovación en curso | `null` | Sí | Sí | `null` |
| `ACTIVACION_RESERVA` | Activar reserva interna / confirmar clásica | `null` | Sí | Sí | `null` |
| `LIBERACION_RESERVA` | Liberar reserva (`/liberar` interno o clásico) | `null` | Sí | Sí | Obligatorio: `OFERTA_RECHAZADA`, `OFERTA_EXPIRADA` o `OFERTA_ANULADA` |
| `EXPIRACION_RESERVA` | Expiración automática por TTL (`ExpirarReservasPendientesJob`) | `null` | Sí | Sí | Obligatorio: `OFERTA_EXPIRADA` |
| `DESEMBOLSO_CONFIRMADO` | Desembolso confirmado (`POST /movimientos-presupuesto`) | Sí | `null` | Sí | `null` |
| `SUSPENSION` | Suspensión temporal de beca (`POST /movimientos-presupuesto`) | Sí | `null` | Sí | `null` |
| `REANUDACION` | Reanudación de beca (`POST /movimientos-presupuesto`) | Sí | `null` | Sí | `null` |
| `REVOCACION` | Revocación definitiva (`POST /movimientos-presupuesto`) | Sí | `null` | Sí | Obligatorio: `REVOCACION_DEFINITIVA` |
| `CONCLUSION_BECA` | Liberación de cupo por conclusión (`POST /cupos/{becaId}/liberaciones`) | Sí | `null` | Sí | `null` |
| `CIERRE_PERIODO` | Cierre contable de período / programa | `null` | `null` | Sí | `null` |

> **Regla `DEC-03`:** Ningún cierre de oferta (`LIBERACION_RESERVA` o `EXPIRACION_RESERVA`) se clasifica jamás como `REVOCACION_DEFINITIVA`.

### `record` C# exacto listo para copiar en `MS-AUD`

Declarar en el espacio de nombres `Ascenso.Contratos.Auditoria` (enlazando la cola de RF-23 al exchange `Ascenso.Programas:MovimientoFinancieroPrograma`):

```csharp
using System.Text.Json.Serialization;

namespace Ascenso.Contratos.Auditoria;

public sealed record class EventoIntegracion<T>
{
    [JsonPropertyName("eventId")]
    public Guid EventId { get; init; }

    [JsonPropertyName("occurredAt")]
    public DateTimeOffset OccurredAt { get; init; }

    [JsonPropertyName("correlationId")]
    public Guid CorrelationId { get; init; }

    [JsonPropertyName("producer")]
    public string Producer { get; init; } = string.Empty;

    [JsonPropertyName("aggregateId")]
    public Guid AggregateId { get; init; }

    [JsonPropertyName("aggregateVersion")]
    public int AggregateVersion { get; init; }

    [JsonPropertyName("version")]
    public int Version { get; init; } = 1;

    [JsonPropertyName("payload")]
    public T Payload { get; init; } = default!;
}

public sealed record MovimientoFinancieroPrograma(
    [property: JsonPropertyName("programaBecaId")] Guid ProgramaBecaId,
    [property: JsonPropertyName("periodoAcademicoId")] string PeriodoAcademicoId,
    [property: JsonPropertyName("becaId")] Guid? BecaId,
    [property: JsonPropertyName("reservaId")] Guid? ReservaId,
    [property: JsonPropertyName("movimientoId")] Guid? MovimientoId,
    [property: JsonPropertyName("tipoOperacion")] string TipoOperacion,
    [property: JsonPropertyName("tipoCierre")] string? TipoCierre,
    [property: JsonPropertyName("monto")] decimal Monto,
    [property: JsonPropertyName("moneda")] string Moneda,
    [property: JsonPropertyName("presupuestoTotalAsignado")] decimal PresupuestoTotalAsignado,
    [property: JsonPropertyName("montoDesembolsadoEjecutado")] decimal MontoDesembolsadoEjecutado,
    [property: JsonPropertyName("comprometidoOfertasPendientes")] decimal ComprometidoOfertasPendientes,
    [property: JsonPropertyName("comprometidoBecasActivas")] decimal ComprometidoBecasActivas,
    [property: JsonPropertyName("comprometidoBecasSuspendidas")] decimal ComprometidoBecasSuspendidas,
    [property: JsonPropertyName("reservasRenovacionEnCurso")] decimal ReservasRenovacionEnCurso,
    [property: JsonPropertyName("presupuestoDisponible")] decimal PresupuestoDisponible,
    [property: JsonPropertyName("ofertasPendientes")] int OfertasPendientes,
    [property: JsonPropertyName("becasActivas")] int BecasActivas,
    [property: JsonPropertyName("becasSuspendidas")] int BecasSuspendidas,
    [property: JsonPropertyName("reservasRenovacion")] int ReservasRenovacion,
    [property: JsonPropertyName("cupoTotal")] int CupoTotal,
    [property: JsonPropertyName("cuposOcupadosActivos")] int CuposOcupadosActivos,
    [property: JsonPropertyName("cuposSuspendidos")] int CuposSuspendidos,
    [property: JsonPropertyName("cuposRetenidosEnOfertas")] int CuposRetenidosEnOfertas);
```

---

## 5. Otros eventos publicados por `MS-PRG`

| Evento | Exchange | Cuándo se publica |
| :--- | :--- | :--- |
| `HechoReportable` (`EventoIntegracion<HechoReportable>`) | `Ascenso.Auditoria:HechoReportable` | Hitos reportables de programas/donantes/aportes consumidos por `MS-AUD` ([eventos de MS-AUD](../ms-aud/eventos.md)). |
| `MovimientoFinancieroPrograma` (`EventoIntegracion<MovimientoFinancieroPrograma>`) | `Ascenso.Programas:MovimientoFinancieroPrograma` | Toda mutación de presupuesto o cupos del programa para la proyección de **RF-23** en `MS-AUD`. |
| `PresupuestoProgramaReservado` | Topología MassTransit de `MS-PRG` | Al crear una reserva en `POST /internal/v1/programas/{id}/reservas`. |
| `ReservaPresupuestoLiberada` | Topología MassTransit de `MS-PRG` | Al liberar una reserva en `POST /liberar` o por `ExpirarReservasPendientesJob` (`EXPIRACION_AUTOMATICA_TTL`). |

# Contrato de Consumo de Eventos Académicos de `MS-BEC` en `MS-PLT` (`RN-PLT-06`, `RN-BEC-05`)

Este documento describe la topología RabbitMQ/MassTransit, la deduplicación transaccional por `eventId`, los campos opcionales de lector tolerante, el cierre de `PlazoVigilado` y la matriz de notificaciones/alertas implementadas en `MS-PLT` para los 4 eventos de seguimiento académico publicados por `MS-BEC` (`RF-24` / `RF-25`).

---

## 1. Topología RabbitMQ / MassTransit

`MS-PLT` consume los 4 eventos desde una cola dedicada enlazada manualmente a los intercambios declarados por `MS-BEC` (`ConfigureConsumeTopology = false` + `Bind(...)`, sin compartir ensamblados entre microservicios):

- **Cola receptora en `MS-PLT`:** `ms-plt.eventos-academicos-becas`
- **Política de reintentos:** exponencial (`5` intentos, `1s`–`30s`, delta `5s`), ignorando errores estructurales de contrato inválido (`NotificacionComiteInvalidaException`, `ArgumentException`).

| Evento (`MS-BEC`) | Exchange RabbitMQ enlazado | `[MessageUrn]` exacto |
| :--- | :--- | :--- |
| `ReporteAcademicoEntregado` | `Ascenso.Becas:ReporteAcademicoEntregado` | `urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ReporteAcademicoEntregado]]` |
| `AlertaReporteAcademicoTardio` | `Ascenso.Becas:AlertaReporteAcademicoTardio` | `urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:AlertaReporteAcademicoTardio]]` |
| `EvaluacionPermanenciaRegistrada` | `Ascenso.Becas:EvaluacionPermanenciaRegistrada` | `urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:EvaluacionPermanenciaRegistrada]]` |
| `ConsecuenciaPermanenciaAplicada` | `Ascenso.Becas:ConsecuenciaPermanenciaAplicada` | `urn:message:Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:ConsecuenciaPermanenciaAplicada]]` |

### Sobre JSON común (`EventoIntegracion<T>`)

```json
{
  "eventId": "01950000-0000-7000-8000-000000007101",
  "occurredAt": "2026-12-20T16:00:00Z",
  "correlationId": "01950000-0000-7000-8000-000000007102",
  "producer": "ms-bec",
  "aggregateId": "01950000-0000-7000-8000-000000007103",
  "aggregateVersion": 1,
  "payload": {}
}
```

---

## 2. Deduplicación transaccional (`plataforma.eventos_integracion_procesados`)

- **Idempotencia por `eventId`:** cada evento procesado se inserta en `plataforma.eventos_integracion_procesados` (`event_id` PK) dentro de la **misma transacción** que el cierre de plazos y la creación de notificaciones.
  - Si RabbitMQ o un puente reentrega el mismo evento con el mismo `eventId` aunque cambie el `MessageId` de transporte de MassTransit, `MS-PLT` detecta el duplicado, confirma el mensaje sin error y no repite efectos.
  - Si la transacción falla antes del `COMMIT`, `event_id` se revierte junto con los cambios de negocio para permitir el reintento limpio.
- **Deduplicación por correlación `(correlationId, becaId)`:** para consecuencias de ciclo de vida (`SUSPENSION` y `REVOCACION`), `MS-PLT` verifica y registra la clave única parcial `CONSECUENCIA_CICLO_VIDA:{correlationId:N}:{becaId:N}` (respaldada por índice `ix_eventos_integracion_procesados_correlacion_beca` e índice único parcial `ux_eventos_integracion_procesados_correlacion`). Si llega otro evento con distinto `eventId` pero misma pareja `(correlationId, becaId)`, `MS-PLT` registra el nuevo `eventId` como procesado y omite emitir una segunda notificación duplicada.

---

## 3. Generalización de `PlazoVigilado` y cierre por reporte entregado (`RN-PLT-06`)

`plataforma.plazos_vigilados` soporta, entre otros, estos dos tipos de plazo (`tipo_plazo`):
- `EVALUACION_COMITE` (flujo vigente de `RF-31`, requiere `convocatoria_id`, `codigo_expediente` y `nombre_programa` no nulos mediante `ck_plazos_vigilados_datos_comite`).
- `ENTREGA_REPORTE_ACADEMICO` (flujo de seguimiento académico, requiere `beca_id` y `periodo_academico_id` no nulos mediante `ck_plazos_vigilados_datos_academicos`, permitiendo `NULL` en los campos de comité e indexado por `ix_plazos_vigilados_beca_periodo`).

Al consumir `ReporteAcademicoEntregado`, `MS-PLT` marca `cumplido = true` y `fecha_cumplimiento` UTC sobre todos los plazos pendientes de tipo `ENTREGA_REPORTE_ACADEMICO` para `(becaId, periodoAcademicoId)`, excluyéndolos de ejecuciones posteriores de recordatorios preventivos.

---

## 4. Payloads, campos opcionales de lector tolerante y matriz de consumidores

`MS-PLT` implementa el **patrón lector tolerante**: si `MS-BEC` omite un campo opcional que todavía no incluye en su payload vigente (`postulanteEstudianteId` o `programaBecaId`), `MS-PLT` persiste la deduplicación por `eventId`, emite un log `Warning` estructurado y confirma el mensaje **sin lanzar excepciones ni enviarlo a colas `*_error`**.

Ninguna notificación ni correo generado incluye PII socioeconómica, nombres, cédulas ni calificaciones (`RN-PLT-05` / `RN-BEC-05`).

| Evento | Campos obligatorios vigentes (`MS-BEC`) | Campos opcionales (lector tolerante) | Efecto en `MS-PLT` | `TipoHitoNotificacion` y prioridad | Si falta campo opcional o destinatario |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `ReporteAcademicoEntregado` | `reporteAcademicoId`, `becaId`, `periodoAcademicoId`, `fechaLimitePeriodo`, `entregaTardia` | `postulanteEstudianteId` (`Guid?`) | Cierra `PlazoVigilado` activo por `(becaId, periodoAcademicoId)` (`cumplido = true`). Resuelve el usuario en Keycloak por `postulanteEstudianteId`. Si no se resuelve, usa los usuarios distintos de los plazos cerrados, excluyendo el ID de postulante sin verificar. | `REPORTE_ACADEMICO_ENTREGADO` (`NORMAL`, `entidadTipo = REPORTE_ACADEMICO`) | Registra `eventId` + `Warning` (`DESTINATARIO_NO_RESOLUBLE`) sin fallar la cola. |
| `AlertaReporteAcademicoTardio` | `reporteAcademicoId`, `becaId`, `programaBecaId`, `periodoAcademicoId`, `fechaLimitePeriodo` | — | Consulta usuarios activos con rol `COORDINADOR_PROGRAMA` asignados a `programaBecaId` en `plataforma.asignaciones_roles` y envía notificación + correo a cada coordinador activo (`RN-BEC-05`). | `ALERTA_REPORTE_ACADEMICO_TARDIO` (`ALTA`, `entidadTipo = REPORTE_ACADEMICO`) | Si no hay coordinadores activos, registra `eventId` + `Warning` (`SIN_COORDINADORES_ACTIVOS`). |
| `EvaluacionPermanenciaRegistrada` | `evaluacionPermanenciaId`, `reporteAcademicoId`, `becaId`, `cumpleCondiciones`, `consecuenciaRecomendada` (`string?`) | `programaBecaId` (`Guid?`) | Si `cumpleCondiciones == true`: solo deduplica (`0` notificaciones). Si `cumpleCondiciones == false` y `programaBecaId` está presente: alerta a los coordinadores activos del programa indicando `consecuenciaRecomendada` e IDs. | `EVALUACION_PERMANENCIA_INCUMPLIMIENTO` (`ALTA`, `entidadTipo = EVALUACION_PERMANENCIA`) | Si falta `programaBecaId`, registra `eventId` + `Warning` (`PROGRAMA_BECA_NO_INFORMADO`). Si no hay coordinadores activos, `Warning` (`SIN_COORDINADORES_ACTIVOS`). |
| `ConsecuenciaPermanenciaAplicada` | `evaluacionPermanenciaId`, `reporteAcademicoId`, `becaId`, `consecuenciaAplicada` | `postulanteEstudianteId` (`Guid?`) | Nunca muta estados de beca. Normaliza `consecuenciaAplicada` a MAYÚSCULAS: para `LLAMADO_ATENCION` notifica si `postulanteEstudianteId` está presente; para `SUSPENSION` / `REVOCACION` aplica deduplicación por `(correlationId, becaId)` evitando avisos dobles con eventos de ciclo de vida de beca. | `CONSECUENCIA_PERMANENCIA_APLICADA` (`ALTA`, `entidadTipo = BECA`) | Si falta `postulanteEstudianteId`, registra `eventId` (y clave de correlación si aplica) + `Warning` (`DESTINATARIO_NO_RESOLUBLE`). Si la consecuencia no es reconocida, `Warning` (`CONSECUENCIA_NO_RECONOCIDA`). |

---

## 5. Compatibilidad y verificación de RF-24

El emisor actual incluye `postulanteEstudianteId` en la entrega. El consumidor
mantiene compatibilidad con mensajes anteriores. El identificador del
postulante no acredita por sí mismo una cuenta de usuario. Si faltan tanto
el titular resuelto como un destinatario válido de plazo, se registra la
advertencia y se conserva el cierre sin enviar a una cuenta inferida.

La [prueba de RF-24](../ms-bec/evidencia-rf24.md) cubre entrega, recordatorio,
cierre, acuse y alerta tardía en local. La evaluación y las consecuencias
de permanencia requieren su propia verificación en RF-25.

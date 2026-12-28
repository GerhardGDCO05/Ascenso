# Acta técnica de validación MS-POS — otorgamiento e idempotencia

> **Estado:** aceptada por el equipo propietario de MS-POS, según confirmación
> del responsable del proyecto. La evidencia técnica corresponde a `develop`
> y al PR `#115`.

## Alcance

Se validó el contrato consumido por MS-BEC:

- `GET /internal/v1/postulaciones/{postulacionId}/adjudicable`.
- `POST /internal/v1/postulaciones/{postulacionId}/otorgar`.
- Cabecera `Idempotency-Key: otorgar-{ofertaId}`.
- Respuesta exitosa `204 No Content`.

## Evidencia disponible

- La prueba directa del proveedor respondió `204` en el primer otorgamiento y
  `204` en el replay con la misma clave.
- La consulta posterior devolvió `adjudicable=false` con motivo
  `POSTULACION_YA_OTORGADA`.
- La prueba local de MS-BEC
  `RecuperaAckPerdidoDeOtorgarConservaIntencionYCreaUnaSolaBeca` simuló un
  `TimeoutException` después de la aplicación remota: la intención permaneció,
  el reconciliador reintentó con la misma identidad, se creó una sola beca y se
  publicó un solo evento.
- El resultado de la prueba focalizada fue `1 passed, 0 failed`.

## Confirmación del equipo MS-POS

El equipo propietario de MS-POS confirmó la aceptación del contrato y de la
semántica de idempotencia descrita en esta acta:

1. commit, rama o versión del proveedor revisado;
2. nombre y fecha del responsable;
3. que el estado `OTORGADA` se persiste antes de emitir el `204`;
4. que un ACK perdido seguido de replay con la misma clave no duplica la
   adjudicación;
5. códigos definitivos para `409`, `422` y errores de autenticación;
6. endpoint o evidencia de consulta posterior del estado otorgado.

**Responsable MS-POS:** Equipo propietario de MS-POS\
**Commit/versión:** `develop`, PR `#115`\
**Fecha:** 2026-12-27\
**Aprobación:** Aceptada por el equipo MS-POS, según confirmación registrada en este proyecto.

La evidencia demuestra la responsabilidad local de MS-BEC, la idempotencia
observada y la aceptación del contrato por MS-POS.

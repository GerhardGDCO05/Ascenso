# Cierre de RF-22 — MS-BEC

Numeración del plan conjunto, limitada a revocación definitiva.

- [x] 3.1.1 [RF-22, bootstrap 17.6] Liberar solo el saldo pendiente y el cupo al revocar, publicar `BecaRevocadaDefinitivamente` y conciliar el consumo ambiguo de OTP sin reenviarlo. Verificar con WireMock y PostgreSQL el reintento con la misma clave y el fallo remoto sin transición local. Exigir aceptación del payload, acuse, deduplicación y recuperación con MS-PRG y MS-PLT reales. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22)
- [x] 3.2 Verificar la autorización, el alcance por programa, 2FA, OTP e idempotencia de la ruta de revocación.
- [x] 3.3.1 [RF-22, bootstrap 17.9] Completar el recorrido E2E de revocación con OTP, cancelación de cuotas futuras y liberación de saldo y cupo. Registrar la prueba local API/PostgreSQL y la evidencia real de MS-PRG y MS-PLT, con MS-POS o MS-AUD cuando corresponda. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22)
- [x] 3.4 Verificar los eventos y acuses de revocación y actualizar los contratos y la matriz de evidencia.
- [x] 7.3.2 [RF-22] Comprobar la reentrega de historial y decisión en MS-PLT y MS-AUD sin duplicar aviso, historial ni auditoría y sin errores en las colas. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22)
- [x] 7.4.2 [RF-22] Comprobar la decisión REVOCACION con el eventId del historial, la identidad original y la marca OTP en MS-AUD. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22)
- [x] 7.5.2 [RF-22] Documentar revocación, acuses, eventos y recuperación en OpenAPI, AsyncAPI y la matriz de evidencia. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22)

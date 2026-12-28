# Cierre de RF-21 — MS-BEC

Numeración del plan conjunto, limitada a suspensión y reanudación.

- [x] 3.1 [RF-21, bootstrap 17.6] Verificar los movimientos de suspensión y reanudación con MS-PRG, incluida la recuperación del acuse y la idempotencia (3.5). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21)
- [x] 3.2 Verificar permisos, alcance, 2FA e idempotencia en suspensión y reanudación.
- [x] 3.3 [RF-21, bootstrap 17.9] Demostrar mediante API, PostgreSQL y MS-PRG real que la suspensión bloquea cuotas y pagos y que la reanudación restituye cuotas, saldo y cupo (3.6). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21)
- [x] 3.4 Actualizar los contratos y la evidencia de suspensión y reanudación.
- [x] 3.5 [RF-21, tramo de 3.1] Trasladar saldo y cupo al suspender y reanudar. Verificar con MS-PRG real la pérdida del acuse, consulta por clave, recuperación sin doble movimiento y bloqueo de pagos mientras haya coordinación pendiente.
- [x] 3.6 [RF-21, tramo de 3.3] Ejecutar con Keycloak y API ambos ciclos (revisión programada e indefinida), bloquear la ejecución, reanudar cuotas, comprobar saldo, cupos, idempotencia y detalle autorizado de subsanación en «Mis becas».
- [x] 3.7 [RF-21, avisos e historial de 7.3 y 7.4] Comprobar en MS-PLT los avisos al becario y en MS-AUD la deduplicación de historial y decisión por evento. Verificar reentregas y ausencia de datos de subsanación en el bus.
- [x] 3.8 [RF-21, tramo de 7.1–7.3] Acordar y demostrar con MS-PLT un único plazo por `suspensionId` para revisión con fecha, su recordatorio y cierre al reanudar, sin plazo para la indefinida. Verificar también reentregas. [Acuerdo y prueba con MS-PLT](../../../../docs/contratos/ms-bec/evidencia-rf.md#plazo-rf21).
- [x] 7.1 [RF-21, bootstrap 21.4] Acordar con MS-PLT el plazo de revisión por `suspensionId`, resolver el titular mediante Keycloak y comprobar el recordatorio real (3.8). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#plazo-rf21)
- [x] 7.2 [RF-21, bootstrap 21.4] Verificar el alta con fecha y el cierre por reanudación, sin duplicados ni plazo de suspensión indefinida o sin fecha (3.8). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#plazo-rf21)
- [x] 7.3 [RF-21, bootstrap 21.6] Verificar reentregas de suspensión y reanudación con MS-PLT y MS-AUD sin duplicar correo, plazo, historial ni decisión (3.7 y 3.8). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21)
- [x] 7.4 [RF-21, bootstrap 18.10 y 21.6] Verificar las decisiones `SUSPENSION` y `REANUDACION` con el identificador del hecho, sin datos personales y con deduplicación en MS-AUD (3.7). [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21)
- [x] 7.5 [RF-21] Contrastar los eventos y campos de revisión de AsyncAPI con la implementación y documentar los contratos, las pruebas y la evidencia de suspensión y reanudación. [Evidencia](../../../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21)

# Bitácora de cierre de RF-19 a RF-27

28 de diciembre de 2026. Rama `feature/rf27-pausa-aplazamiento-becas`, base `f46c9b4` con RF-26 integrado.

- Se consolidaron los contratos de MS-BEC, la causa de indisponibilidad de la política en MS-PRG y los recordatorios de pausa de MS-PLT. Las aceptaciones delegadas y los identificadores de las pruebas figuran en la [evidencia de RF-27](../../../../docs/contratos/ms-bec/evidencia-rf27.md).
- Se probó la recuperación tras un 503. En el recorrido conjunto se verificó una suspensión, una reanudación, un único plazo cerrado y la proyección de cada estado. La copia de Plataforma requirió la migración de revisión de suspensión.
- Se corrigió la publicación del importe y moneda del pago confirmado y del hecho de finalización por revocación. El catálogo reserva la reversión de un pago confirmado hasta que el DDD la defina.
- La [matriz de verificación](../../../../docs/contratos/ms-bec/evidencia-rf.md#verificación-transversal-del-28-de-diciembre-de-2026) distingue el ciclo completo local de las integraciones reales por tramos. Se registraron 1.213 pruebas correctas, una opcional omitida y cobertura del 88,75 %.
- OpenSpec registró 92 de 92 tareas y validación estricta del cambio. La sincronización comprende diez capacidades de MS-BEC, MS-PLT y MS-PRG.

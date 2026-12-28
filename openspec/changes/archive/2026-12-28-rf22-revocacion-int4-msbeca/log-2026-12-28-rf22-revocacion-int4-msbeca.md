# Bitácora de cierre de RF-22 — MS-BEC

28 de diciembre de 2026. Rama `feature/rf22-revocacion-definitiva-ms-beca`, base `6575167` de `develop`.

## Resultados

- La pérdida controlada de respuestas de OTP y registro financiero produjo un 503. Hangfire recuperó el acuse sin repetir el movimiento. La beca quedó revocada y la cuota cancelada.
- MS-PRG liberó 1.000 USD y un cupo sin alterar el presupuesto ejecutado. El reenvío idéntico devolvió el mismo movimiento y el cambio de importe devolvió 409.
- MS-PLT y MS-AUD procesaron la reentrega sin duplicar avisos, decisiones ni historial.
- Pasaron 1.151 pruebas de MS-BEC. Se omitió la prueba opcional de Firebase. Compilación sin advertencias, formato y validación estricta del plan correctos.

[Resultados de la integración y trazabilidad](../../../../docs/contratos/ms-bec/evidencia-rf.md#revocacion-rf22).

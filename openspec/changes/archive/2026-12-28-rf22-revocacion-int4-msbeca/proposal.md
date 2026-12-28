## Why

El [PRD](../../../../docs/Enunciado/PRD%20Desarrollo.md) y el [DDD](../../../../docs/Explicacion_del_DDD_V7.md) exigen que la revocación definitiva sea irreversible, justificada y autorizada. Si se pierde una respuesta, el proceso debe recuperar el resultado sin duplicar la liberación de recursos.

## What Changes

- Recuperar el consumo de OTP y el acuse financiero por clave.
- Cancelar cuotas futuras, conservar lo pagado y liberar el saldo pendiente y el cupo.
- Documentar los contratos, la trazabilidad y la prueba de reentrega.

## Capabilities

Cierre documental de RF-22. Los escenarios compartidos permanecen en el cambio activo `rf19-rf27-int4-msbeca`.

## Impact

MS-BEC coordina la operación con MS-PLT y MS-PRG. MS-AUD registra el historial y la decisión. El cambio no modifica el código de esos servicios.

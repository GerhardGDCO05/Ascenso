## Contexto

La frecuencia mensual o semestral y el destinatario (becario o institución) son independientes. MS-BEC consulta a MS-PRG y contrasta el periodo por ID con MS-PLT.

## Decisiones verificadas

- El job reconcilia becas activas sin calendario. Repetirlo conserva un solo calendario por beca y periodo.
- La programación manual compara frecuencia, destinatario, fechas y cuotas con el plan. Una discrepancia devuelve `409`. La falta de plan o de periodo verificable devuelve `503`. Los rechazos no guardan calendario ni eventos.
- El dominio aplica RN-BEC-03 al programar y ejecutar. Los excesos del monto aprobado devuelven `422 EXCEDE_OFERTA`.
- El plan inicial y el de renovación exigen que ambos identificadores coincidan con el solicitado y que el intervalo institucional tenga duración positiva y contenga el plan. Se admiten periodos no actuales.

## Trazabilidad

Véanse el [contrato de desembolsos](../../../../docs/contratos/ms-bec/desembolsos-api.md) y el [plan de origen](../../rf19-rf27-int4-msbeca/tasks.md). Las tareas 2.1 y 2.2 de confirmación de pagos siguen abiertas.

# Bitácora de RF-21 — MS-PLT

El 28 de diciembre de 2026 se verificó la tarea 3.8 en la rama `feature/rf21-suspension-reanudacion-desembolsos-ms-beca`. El solicitante confirmó el acuerdo del equipo de MS-PLT.

## Resultados

- PostgreSQL 17 aplicó la migración `20261228061213_AgregarRevisionSuspension` en una base temporal. El índice único protege la referencia de cada revisión.
- Nueve entregas de RabbitMQ y dos barridos a siete días generaron un solo recordatorio en Mailpit. Tras reanudar, el barrido a dos días no envió otro. Se comprobaron la suspensión indefinida y el cierre antes de la apertura.
- La primera ejecución usó un resolvedor de prueba. Una segunda ejecución temporal utilizó Keycloak local y los tipos compilados de MS-BEC. Se invocó el trabajo con reloj controlado.
- Pasaron 761 pruebas de MS-PLT, formato, TypeScript y ESLint. La API permitió cambiar los días y desactivar el recordatorio por programa.

## Despliegue

Aplicar la migración antes de habilitar el consumidor. La ejecución programada depende de la configuración de Hangfire, Keycloak Admin, RabbitMQ y SMTP del entorno.

[Contrato de hitos](../../../../docs/contratos/ms-plt/hitos-postulante-becario.md) · [Evidencia de integración](../../../../docs/contratos/ms-bec/evidencia-rf.md#plazo-rf21).

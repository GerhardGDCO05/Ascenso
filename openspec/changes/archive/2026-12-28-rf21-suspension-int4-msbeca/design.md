## Decisiones verificadas

Las operaciones exigen rol, alcance y 2FA. MS-BEC bloquea la beca y registra una intención durable antes de llamar a MS-PRG. Si pierde la respuesta, consulta la clave y valida la huella antes de confirmar la transición y su Outbox. Las cuotas suspendidas no admiten ejecución ni reintento.

El titular consulta motivo y requisitos en «Mis becas». El evento de historial desencadena el aviso inmediato. El plazo de revisión se identifica por `suspensionId` y se cierra al reanudar. Una suspensión sin fecha no abre plazo.

## Alcance

La revocación definitiva con OTP pertenece a RF-22. Las pausas de RF-27 tienen un plazo propio. El archivo conserva únicamente las verificaciones de RF-21.

[API](../../../../docs/contratos/ms-bec/desembolsos-api.md) · [Eventos](../../../../docs/contratos/ms-bec/eventos.md).

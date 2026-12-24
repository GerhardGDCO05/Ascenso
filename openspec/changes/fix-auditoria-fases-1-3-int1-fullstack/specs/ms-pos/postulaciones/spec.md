# Spec Delta

## ADDED Requirements

### Requirement: Validación fail-closed de 2FA en anulación y alcance por programa sin bloquear titularidad
El sistema `MS-POS` SHALL exigir verificación de segundo factor (2FA) por defecto (`true`) en la anulación excepcional de elegibilidad, permitiendo desactivación únicamente mediante configuración explícita. Además, SHALL aplicar el alcance `programa_ids` de forma *fail-closed* para accesos administrativos no globales sin bloquear nunca al postulante titular sobre su propia postulación.

#### Scenario: Anulación rechazada cuando falta el segundo factor por defecto
- **WHEN** un coordinador autenticado sin evidencia de 2FA en el token invoca la anulación excepcional de elegibilidad con la configuración por defecto
- **THEN** el sistema responde `403 Forbidden` con `codigo = SEGUNDO_FACTOR_REQUERIDO` y mensaje de negocio sin mencionar infraestructura interna

#### Scenario: Acceso administrativo denegado si coordinador no global carece de `programa_ids`
- **WHEN** un coordinador sin alcance global y con lista `programa_ids` nula o vacía solicita el detalle, archivo o verificación de una postulación ajena
- **THEN** el sistema deniega el acceso con `403 Forbidden` o `404 Not Found` según corresponda sin exponer el expediente

#### Scenario: Titular con rol dual de coordinador conserva acceso a su propia postulación
- **WHEN** un usuario con rol de coordinador restringido a otro programa consulta su propia postulación donde es el postulante titular
- **THEN** el sistema responde `200 OK` con su expediente completo

### Requirement: Validación de ventana de convocatoria en resumen previo al envío y mensajes sin fugas técnicas
El sistema `MS-POS` SHALL evaluar `convocatoria.EstaAbiertaEn(ahora)` mediante `TimeProvider` inyectado al construir el resumen previo al envío, y SHALL devolver motivos y mensajes de excepción en español de negocio sin exponer nombres internos de microservicios, proveedores de identidad ni claves técnicas.

#### Scenario: Resumen previo al envío indica bloqueo tras el cierre de la convocatoria
- **WHEN** el postulante consulta `GET /api/v1/borradores-postulacion/{id}/resumen-envio` después de la fecha y hora de cierre de la convocatoria
- **THEN** el sistema responde `200 OK` con `puedeEnviar = false` e indica que la convocatoria ya cerró

#### Scenario: Motivo de historial y errores libres de jerga técnica
- **WHEN** el sistema registra un otorgamiento en el historial o devuelve una excepción de integración o segundo factor
- **THEN** los textos visibles al usuario no contienen `MS-PRG`, `MS-BEC`, `Keycloak` ni `Idempotency-Key` crudo

### Requirement: Concurrencia optimista con mensaje de dominio en español
El sistema `MS-POS` SHALL traducir los conflictos de concurrencia de persistencia a un error de dominio `409 Conflict` con mensaje comprensible en español, sin filtrar el mensaje técnico en inglés del motor de persistencia.

#### Scenario: Conflicto de actualización concurrente devuelve mensaje en español
- **WHEN** dos operaciones intentan modificar la misma postulación con la misma versión y la segunda falla por concurrencia
- **THEN** el sistema responde `409 Conflict` con mensaje de dominio en español sin texto en inglés de EF Core

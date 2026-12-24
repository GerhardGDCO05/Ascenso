# Spec Delta

## ADDED Requirements

### Requirement: Alcance por programa, verificación 2FA y resolución exclusiva de actor JWT
El sistema `MS-PRG` SHALL aplicar alcance `programa_ids` en lecturas y mutaciones de convocatorias para roles no globales (excluyendo `DIRECCION` y `AUDITOR_*`), exigir 2FA configurable (*fail-closed* `true` por defecto) en mutaciones críticas, y resolver el identificador de actor exclusivamente desde el JWT (`sub`/`NameIdentifier`).

#### Scenario: Acceso denegado a convocatoria fuera del alcance `programa_ids`
- **WHEN** un coordinador con `programa_ids` restringido consulta o modifica una convocatoria de otro programa
- **THEN** el sistema responde `403 Forbidden` sin exponer ni modificar datos

#### Scenario: Actor resuelto solo desde el token JWT
- **WHEN** una solicitud HTTP incluye un GUID de actor en el cuerpo distinto al claim `sub` del JWT (o carece de claim `sub` válido)
- **THEN** el sistema ignora el valor del cuerpo y usa el claim `sub` autenticado, o responde `401 Unauthorized` si falta o es inválido

### Requirement: Máquina de estados declarativa, cierre manual, cancelación y concurrencia optimista
El agregado `Convocatoria` SHALL centralizar todas sus transiciones de estado en un método privado `TransicionarEstado(...)` respaldado por `MaquinaEstadosConvocatoria` (verificado por prueba de arquitectura), exponer cierre manual y cancelación con permisos PBAC, y validar `VersionEsperada` dentro de la transacción (`409 Conflict`).

#### Scenario: Cierre manual o cancelación controlada por máquina de estados
- **WHEN** un usuario autorizado invoca el cierre manual de una convocatoria `PUBLICADA` o la cancelación de una convocatoria en estado permitido
- **THEN** el sistema valida la transición en `MaquinaEstadosConvocatoria`, actualiza el estado de forma atómica y emite el evento de auditoría correspondiente

#### Scenario: Rechazo de edición o publicación por versión desactualizada
- **WHEN** un comando de convocatoria o documento envía una `VersionEsperada` distinta a la versión persistida dentro de la transacción
- **THEN** el sistema responde `409 Conflict` con `codigo = CONFLICTO_CONCURRENCIA`

### Requirement: Reloj inyectable, consistencia de borde mismo día, disponibilidad real y mensajes limpios
El sistema `MS-PRG` SHALL inyectar `IRelojConvocatorias` en todos los manejadores de convocatorias, evaluar el borde mismo día (`FechaCierre` vs `FechaInicioEvaluacion`) en zona horaria `America/Caracas`, validar cupos acumulados, `PresupuestoDisponible > 0` y `convenio.FechaInicio <= fechaReferencia`, y devolver `ProblemDetails` sin nombres internos ni enums crudos.

#### Scenario: Fecha de cierre e inicio de evaluación en el mismo día calendario
- **WHEN** una convocatoria define `FechaCierre` e `FechaInicioEvaluacion` en la misma fecha calendario de `America/Caracas`
- **THEN** el sistema acepta la cronología cumpliendo la regla `>=` de forma coherente con el frontend

#### Scenario: Validación de cupos acumulados, presupuesto disponible y vigencia de convenio
- **WHEN** se intenta crear, editar o publicar una convocatoria cuya suma de cupos excede el programa, cuyo programa tiene `PresupuestoDisponible <= 0` o cuyo convenio inicia después de la fecha de referencia
- **THEN** el sistema responde `422 Unprocessable Entity` con detalle claro en español sin mencionar `MS-PLT`, claves de configuración ni enums en mayúsculas

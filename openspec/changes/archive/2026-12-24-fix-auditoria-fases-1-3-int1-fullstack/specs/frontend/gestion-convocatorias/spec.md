# Spec Delta

## ADDED Requirements

### Requirement: Consistencia de fechas en zona horaria America/Caracas y validación cronológica con límites
La interfaz `/convocatorias` SHALL convertir, formatear y enviar todas las fechas del cronograma usando exclusivamente la zona horaria `America/Caracas` (sin `iso.slice(0, 10)` sobre UTC), aplicando atributos `min`/`max` dinámicos y validación cronológica en español antes de enviar.

#### Scenario: Editar y guardar una convocatoria sin alterar fechas
- **WHEN** un coordinador abre para edición una convocatoria existente y guarda sin cambiar fechas
- **THEN** las 5 fechas permanecen exactamente iguales en `America/Caracas` sin desplazarse `+1 día`

#### Scenario: Fechas fuera de secuencia bloqueadas en cliente
- **WHEN** el usuario selecciona una fecha fuera del rango cronológico permitido
- **THEN** los controles de fecha deshabilitan valores inválidos y la validación explica el motivo exacto antes de invocar al servidor

### Requirement: Prevención de conflictos de código duplicado, selectores elegibles y confirmación al eliminar documentos
La interfaz `/convocatorias` SHALL ofrecer un campo **Código** editable pre-llenado con sugerencia automática, restringir los selectores a periodos `VIGENTE` (conservando el actual al editar), programas habilitados y universidades/carreras elegibles, y solicitar confirmación explícita antes de eliminar un documento requerido.

#### Scenario: Resolución directa de conflicto de código duplicado
- **WHEN** el servidor devuelve `409 CODIGO_CONVOCATORIA_DUPLICADO` al crear una convocatoria
- **THEN** el usuario puede editar el campo **Código** en el mismo modal y reintentar sin quedar atrapado

#### Scenario: Confirmación previa al eliminar documento requerido
- **WHEN** el usuario presiona eliminar en un documento requerido del drawer
- **THEN** la interfaz muestra un modal de confirmación antes de ejecutar el borrado en `MS-PRG`

### Requirement: Estado en vivo en acciones de convocatoria, vista de detalle en borrador y borrador local por usuario
La interfaz `/convocatorias` SHALL permitir **Ver detalle** en `BORRADOR` a usuarios con `convocatorias:leer`, mostrar `cuposDisponibles` reales en edición, refrescar el estado vivo en el modal de publicación y drawer de documentos (incluyendo opción `4 MB`), aislar el borrador de `localStorage` por usuario limpiándolo al cerrar sesión, y alertar ante fallos de catálogos.

#### Scenario: Aislamiento de borrador local entre sesiones de distintos usuarios
- **WHEN** un usuario cierra sesión desde la aplicación
- **THEN** el borrador temporal de convocatoria almacenado para ese usuario se limpia y no queda visible para el siguiente usuario

#### Scenario: Lectura de borrador y alerta ante catálogo fallido
- **WHEN** un usuario con solo `convocatorias:leer` abre una convocatoria `BORRADOR` o falla la carga de un catálogo auxiliar
- **THEN** puede abrir la vista **Ver detalle** en modo solo lectura y recibe una alerta clara cuando un catálogo no pudo cargarse

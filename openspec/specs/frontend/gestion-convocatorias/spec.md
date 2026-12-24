# frontend/gestion-convocatorias Specification

## Purpose
TBD - created by archiving change pantallas-convocatorias-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Gestión y Consulta de Convocatorias (RF-02.1)
El personal interno autorizado con permiso `convocatorias:leer` MUST poder consultar las convocatorias registradas en una vista paginada y filtrable en `/convocatorias`, y crear o editar convocatorias en estado Borrador según sus permisos (`convocatorias:crear`, `convocatorias:editar`).

#### Scenario: Consulta filtrada y paginada de convocatorias
- **WHEN** un usuario interno autorizado ingresa a `/convocatorias` y filtra por programa de beca, estado o texto de búsqueda
- **THEN** el frontend consulta `GET /api/v1/convocatorias` vía proxy BFF `prg`
- **AND** muestra la tabla paginada con nombres legibles de programa y periodo académico, ventana de postulación, cupos y estado en formato título sin tarjetas KPI redundantes

#### Scenario: Creación y edición de convocatoria en borrador sin UUIDs manuales
- **WHEN** un usuario con permiso `convocatorias:crear` o `convocatorias:editar` abre el modal de convocatoria
- **THEN** selecciona por nombre el Programa de Beca (`MS-PRG`), el Periodo Académico vigente o programado (`MS-PLT`), las Universidades aliadas permitidas y sus Carreras elegibles
- **AND** define cronograma completo, cupos, revisión documental previa y criterios de elegibilidad (promedio, edad, tope de ingreso familiar)
- **AND** si la convocatoria ya no está en estado Borrador, el sistema bloquea su edición

### Requirement: Configuración de Documentos Requeridos por Convocatoria (RF-03.1)
El personal interno autorizado MUST poder consultar los documentos requeridos de cualquier convocatoria desde un drawer lateral y realizar altas, ediciones y bajas mientras la convocatoria permanezca en estado Borrador.

#### Scenario: CRUD de documentos requeridos en estado Borrador
- **WHEN** un usuario con permiso `convocatorias:editar` abre el drawer de documentos de una convocatoria en estado Borrador
- **THEN** puede agregar, editar o eliminar documentos especificando tipo, nombre, descripción opcional, obligatoriedad, formatos permitidos (`PDF`, `JPG`, `PNG`) y tamaño máximo (`1–5 MB`)
- **AND** si la convocatoria ya fue publicada o cerrada, el drawer se muestra en modo solo lectura

### Requirement: Publicación Oficial de Convocatoria (RF-02.1)
El personal interno con permiso `convocatorias:publicar` MUST poder publicar una convocatoria en estado Borrador mediante confirmación explícita, validando que cuente con al menos un documento requerido.

#### Scenario: Publicación controlada desde modal de confirmación
- **WHEN** un usuario con permiso `convocatorias:publicar` selecciona Publicar en una convocatoria en estado Borrador
- **THEN** el modal muestra el resumen de programa, periodo, fechas, cupos y cantidad de documentos configurados
- **AND** impide confirmar si no existen documentos requeridos configurados
- **AND** al confirmar, ejecuta `POST /api/v1/convocatorias/{id}/publicar` y actualiza el estado a Publicada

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

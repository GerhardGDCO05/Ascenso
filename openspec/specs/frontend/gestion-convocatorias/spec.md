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

# Spec Delta: frontend/becas

## ADDED Requirements

### Requirement: Historial Longitudinal de Becas Conectado a Auditoría (`RF-18` / `RF-28`)
La sección `/becas/historial` SHALL consumir los contratos reales del servicio de auditoría a través del proxy `"aud"` (`/api/proxy/aud/api/v1/historial/becarios`, `/api/proxy/aud/api/v1/historial/becarios/{postulanteId}` y `/api/proxy/aud/api/v1/historial/mi-historial`), reemplazando el endpoint inexistente `api/v1/becas/historial`, para presentar becas con su último estado, línea de tiempo de hechos cronológicos y alertas de doble beneficio cuando existan.

#### Scenario: Consulta administrativa de becarios por programa y/o periodo
- **GIVEN** un usuario autenticado con rol de coordinación, dirección o administración financiera en `/becas/historial`
- **WHEN** la vista carga el listado o aplica filtros de `programaId` y/o `periodoId`
- **THEN** consulta `GET /api/proxy/aud/api/v1/historial/becarios` con paginación y filtros válidos
- **AND** muestra las becas devueltas (`EstadoBecaDto`) con postulante, beca, cadena, programa, periodo, estado actual y fecha de último cambio
- **AND** permite abrir la ficha integral de la persona seleccionada.

#### Scenario: Consulta de ficha integral de una persona con alertas de doble beneficio
- **GIVEN** un usuario autenticado con rol administrativo que consulta un `postulanteId` válido desde la tabla o desde el buscador de ficha
- **WHEN** la vista invoca `GET /api/proxy/aud/api/v1/historial/becarios/{postulanteId}` (con `periodoId` y paginación opcionales)
- **THEN** renderiza todas las becas de la persona con su último estado, la línea de tiempo paginada de hechos (`HechoHistorialDto`) y un aviso explícito con las alertas de doble beneficio (`AlertasDobleBeneficio`) cuando `tieneConflictoDobleBeneficio` sea verdadero.

#### Scenario: Consulta del historial propio por un becario
- **GIVEN** un usuario autenticado con rol `BECARIO` (sin rol administrativo de auditoría) en `/becas/historial`
- **WHEN** la vista carga el historial
- **THEN** consulta `GET /api/proxy/aud/api/v1/historial/mi-historial` con paginación
- **AND** renderiza únicamente su línea de tiempo cronológica de hechos (`HechoHistorialDto`) sin intentar consultar endpoints administrativos restringidos.

#### Scenario: Degradación controlada ante error de servicio o permisos
- **GIVEN** una consulta de historial en `/becas/historial` donde el servicio de auditoría responde `403`, `502` o `503`
- **WHEN** la vista recibe el error
- **THEN** muestra un aviso explícito en español sin inventar registros ni exponer nombres técnicos de microservicios.

# ms-pos/consulta-y-visor-postulaciones Specification

## Purpose
TBD - created by archiving change pantallas-revision-doc-int1-frontend. Update Purpose after archive.

## Requirements

### Requirement: Listado Paginado de Postulaciones para Equipo Interno
El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones` protegido por la política PBAC `LecturaPostulacionesEquipo` (`postulaciones:leer_todas` o `postulaciones:revisar_documentos`), soportando paginación y filtros por `convocatoriaId`, `estado` y `busqueda` (código, nombres, apellidos o documento de identidad), y respetando el alcance `programa_ids` para roles no globales.

#### Scenario: Consulta paginada con filtrado por programa para Coordinador
- **GIVEN** un Coordinador de Programa autenticado con permiso `postulaciones:revisar_documentos` y claim `programa_ids` restringido a un programa específico
- **WHEN** consulta `GET /api/v1/postulaciones?pagina=1&tamanioPagina=20`
- **THEN** el sistema responde `200 OK` con `elementos` únicamente de ese programa, datos legibles del postulante y contadores documentales (`totalDocumentos`, `documentosAprobados`, `documentosPendientes`, `documentosRechazados`, `documentosPlazoVencido`, `requiereSubsanacion`)

#### Scenario: Acceso denegado para usuarios sin permisos de lectura global ni revisión
- **GIVEN** un postulante autenticado sin `postulaciones:leer_todas` ni `postulaciones:revisar_documentos`
- **WHEN** consulta `GET /api/v1/postulaciones`
- **THEN** el sistema responde `403 Forbidden`

### Requirement: Lectura Administrativa de Detalle de Postulación
El endpoint `GET /api/v1/postulaciones/{postulacionId}` SHALL permitir la consulta tanto al postulante titular como al personal interno con `postulaciones:leer_todas` o `postulaciones:revisar_documentos` (respetando `programa_ids` para roles no globales), incluyendo `postulante` con el resumen de datos clave sin romper la compatibilidad con consumidores existentes.

#### Scenario: Coordinador consulta expediente dentro de su alcance
- **GIVEN** un usuario interno con permiso `postulaciones:revisar_documentos` y alcance sobre el programa de la postulación
- **WHEN** solicita `GET /api/v1/postulaciones/{postulacionId}`
- **THEN** el sistema responde `200 OK` con el detalle completo, sus documentos, historial de estados y resumen `postulante`

#### Scenario: Aislamiento por programa para Coordinador fuera de alcance
- **GIVEN** un Coordinador cuyo claim `programa_ids` no incluye el `ProgramaBecaId` de la postulación
- **WHEN** solicita `GET /api/v1/postulaciones/{postulacionId}`
- **THEN** el sistema responde `404 Not Found` con `codigo = POSTULACION_NO_ENCONTRADA`

### Requirement: Streaming Binario de Documentos Congelados y Versiones Históricas
El sistema `MS-POS` SHALL exponer `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo` con parámetro opcional `version`, respaldado por `AbrirLecturaAsync` en `IAlmacenamientoArchivosBorrador` (implementado en adaptadores `Local` y `Firebase`), entregando el archivo con `Content-Type` real y `Content-Disposition: inline`.

#### Scenario: Descarga inline de versión histórica por equipo autorizado
- **GIVEN** un documento con versiones `1` y `2` en `HistorialDocumentoPostulacion`
- **WHEN** un revisor autorizado solicita `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo?version=1`
- **THEN** el sistema responde `200 OK` con los bytes exactos de la versión `1`, su `Content-Type` real y `Content-Disposition: inline`

#### Scenario: Versión inexistente o acceso no autorizado
- **GIVEN** una solicitud de un usuario sin titularidad ni alcance autorizado, o una versión inexistente
- **WHEN** invoca `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo`
- **THEN** el sistema responde `404 Not Found`

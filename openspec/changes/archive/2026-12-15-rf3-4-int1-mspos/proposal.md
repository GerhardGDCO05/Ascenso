# Proposal: Revisión Documental, Subsanación de Documentos Rechazados y Reapertura Excepcional (HU 3.4 / RF-03, DEC-09, RN-POS-03, RN-POS-08, RF-29, RF-30, RF-35)

## Why

Tras el envío formal y congelamiento inicial de documentos (HU 3.3), `MS-POS` necesita gestionar la compuerta de revisión documental manual dentro de `EN_VERIFICACION`: permitir que el Coordinador de programa (sin conflicto de interés) apruebe o rechace documentos con motivo obligatorio y fecha límite de corrección, habilitar al postulante a subir nuevas versiones inmutables incluso tras el cierre global de la convocatoria mientras el plazo de subsanación siga vigente, vencer automáticamente los plazos expirados hacia `NO_ELEGIBLE` (`DOCUMENTACION_NO_SUBSANADA`), habilitar la reapertura excepcional con trazabilidad RF-35 y avanzar automáticamente a `EN_EVALUACION` al aprobar todos los documentos obligatorios.

## What Changes

- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Alinear `EstadoPostulacion` a los 7 estados exactos del PRD (`RECIBIDA`, `EN_VERIFICACION`, `EN_EVALUACION`, `NO_ELEGIBLE`, `OTORGADA`, `RECHAZADA`, `RETIRADA`).
  - Alinear `EstadoDocumentoPostulacion` a los 6 estados exactos del DDD V7 (`CARGADO`, `EN_REVISION`, `APROBADO`, `RECHAZADO`, `CORREGIDO`, `NO_SUBSANADO`).
  - Agregar `EstadoElegibilidadAutomatica` (`Pendiente`, `Aprobada`, `AnuladaPorExcepcion`, `Rechazada`) y `CausaNoElegibilidad` (`ReglaElegibilidad`, `DocumentacionNoSubsanada`).
  - Crear entidad inmutable `HistorialDocumentoPostulacion` (versionado `v1`, `v2`, ..., `vN+1` sin borrar versiones previas).
  - Extender `Postulacion` y `DocumentoPostulacion` con aprobación, rechazo con motivo y plazo, subsanación versionada, vencimiento automático hacia `NO_ELEGIBLE`, reapertura excepcional hacia `EN_VERIFICACION` y avance automático a `EN_EVALUACION`.
  - Nuevos eventos de dominio `DocumentoPostulacionRechazadoEvento`, `DocumentoPostulacionSubsanadoEvento` y `SubsanacionDocumentalReabiertaEvento`, y excepciones de dominio específicas.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Comandos y handlers: `AprobarDocumentoPostulacion`, `RechazarDocumentoPostulacion`, `SubsanarDocumentoPostulacion`, `ReabrirSubsanacionDocumental` y `VencerSubsanacionDocumentos`.
  - Validación de no conflicto de interés del coordinador (`IVerificadorConflictoInteresDecisor`), validación de archivo corregido (`ValidadorArchivoSoporte` <= 5 MB, PDF/PNG/JPG), auditoría inmutable RF-35 (`IPublicadorAuditoria`) y publicación de eventos (`IPublicadorEventosPostulacion`).
  - Enriquecer `PostulacionDto` y `DocumentoPostulacionDto` con motivo de rechazo, fecha límite, `PuedeSubsanar`, `VersionActual`, `CausaNoElegibilidad` e historial de versiones.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):**
  - Nuevas columnas en `postulaciones` y `documentos_postulacion`, tabla `postulaciones.historial_documentos_postulacion` (índice único `(documento_postulacion_id, numero_version)`), concurrencia optimista (`version`) en `Postulacion` y `DocumentoPostulacion`, y migración EF Core `RevisionSubsanacionYReaperturaDocumental`.
  - `VencerSubsanacionDocumentosJob` implementado como `BackgroundService` nativo de .NET (configurable, sin Hangfire).
- **API (`Ascenso.Postulaciones.Api`):**
  - `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/aprobar` (`COORDINADOR_PROGRAMA`)
  - `POST /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/rechazar` (`COORDINADOR_PROGRAMA`)
  - `PUT /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/subsanar` (`[FromForm] SubsanarDocumentoPostulacionRequest`, postulante propietario)
  - `POST /api/v1/postulaciones/{postulacionId}/reabrir-subsanacion` (`COORDINADOR_PROGRAMA`)

## Capabilities

### New Capabilities

- Ninguna capacidad raíz nueva; extiende `ms-pos/postulaciones`.

### Modified Capabilities

- `ms-pos/postulaciones`: añade revisión documental del coordinador, subsanación versionada con plazo de gracia, vencimiento automático a `NO_ELEGIBLE`, reapertura excepcional y avance automático a `EN_EVALUACION`.

## Impact

- Alcance exclusivo en `Apps/services/ms-postulaciones/` (`Domain`, `Application`, `Infrastructure`, `Api` y proyectos de prueba).
- No modifica `MS-PRG`, `MS-BEC` ni módulos de otros integrantes.
- Incluye migración EF Core con actualización segura de estados previos (`CONGELADO -> CARGADO`, `VERIFICADO -> APROBADO`) y verificación de todas las fábricas de pruebas de integración.

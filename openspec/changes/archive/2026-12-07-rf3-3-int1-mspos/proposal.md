# Proposal: Envío Formal de Postulación y Congelamiento de Documentos (HU 3.3 / RF-03, RF-01, RF-02, RF-29, RF-35)

## Why

Con las Historias 2.2, 3.1 y 3.2, el postulante puede iniciar o retomar un `BorradorPostulacion` y adjuntar sus documentos de soporte de manera incremental. Sin embargo, todavía no existe el paso de formalización que valide la completitud de los documentos obligatorios, revalide los prerrequisitos en tiempo real (perfil completo, vigencia de convocatoria `<= 23:59:59 UTC-4` y no doble beneficio), congele los documentos en modo solo lectura, cierre el borrador y cree la entidad oficial `Postulacion` en estado `Recibida` con trazabilidad y publicación del evento `PostulacionRecibida`.

## What Changes

- **Dominio (`Ascenso.Postulaciones.Domain`):**
  - Nuevos enums `EstadoPostulacion` (inicia en `Recibida`) y `EstadoDocumentoPostulacion` (`Congelado`, `Verificado`, `Rechazado`).
  - Nuevo agregado raíz `Postulacion` con código inmutable de comprobante (`POST-YYYY-XXXXXXXX`), referencia al borrador/postulante/convocatoria/programa/periodo, `Estado = Recibida`, `FechaEnvio` y colección inmutable de `DocumentoPostulacion` congelados (`Congelado = true`).
  - Evento de dominio `PostulacionRecibidaEvento`.
  - Nuevas excepciones `DocumentosObligatoriosIncompletosException` (`422 DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS`) y `PostulacionDuplicadaException` (`409 POSTULACION_DUPLICADA`).
  - Nuevos puertos `IPostulacionRepository` e `IPublicadorEventosPostulacion`.
- **Aplicación (`Ascenso.Postulaciones.Application`):**
  - Consulta `ObtenerResumenPrevioEnvioQuery` que expone datos clave del postulante, documentos obligatorios y opcionales cargados, lista exacta de documentos obligatorios faltantes y `PuedeEnviar`.
  - Comando `EnviarPostulacionCommand` que revalida perfil completo, vigencia síncrona (`<= 23:59:59 UTC-4`), no doble beneficio, completitud obligatoria y unicidad; ejecuta atómicamente el cierre del borrador (`ENVIADO` con bloqueo optimista) y la creación de `Postulacion` (`RECIBIDA`) con documentos congelados; registra trazabilidad (`IPublicadorAuditoria`) y publica `PostulacionRecibida` (`IPublicadorEventosPostulacion`) tras confirmar la transacción.
  - Consultas `ListarMisPostulacionesQuery` y `ObtenerMiPostulacionQuery` para consultar postulaciones enviadas y su comprobante/documentos congelados.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):**
  - Persistencia PostgreSQL para `postulaciones.postulaciones` (índices únicos `ux_postulaciones_postulante_convocatoria` y `ux_postulaciones_codigo`) y `postulaciones.documentos_postulacion` (índice único `(postulacion_id, documento_requerido_id)`).
  - Migración EF Core `PostulacionesYCongelamientoDocumentos`.
  - Traducción en `TraductorExcepcionesPersistencia` de duplicidad `(postulante_id, convocatoria_id)` -> `PostulacionDuplicadaException` (`409`) y `DbUpdateConcurrencyException` sobre borrador -> `BorradorNoEditableException` (`409`).
  - Repositorio `PostulacionRepository` y adaptador por defecto `PublicadorEventosPostulacionSinOperacion`.
- **API (`Ascenso.Postulaciones.Api`):**
  - `GET /api/v1/borradores-postulacion/{borradorId}/resumen-envio`
  - `POST /api/v1/borradores-postulacion/{borradorId}/enviar` (`201 Created`)
  - `GET /api/v1/postulaciones/mias`
  - `GET /api/v1/postulaciones/{postulacionId}`

## Capabilities

### New Capabilities

- `ms-pos/postulaciones`: Resumen previo al envío, formalización atómica de `Postulacion` en estado `Recibida`, congelamiento de `DocumentoPostulacion`, control de concurrencia/idempotencia, trazabilidad y publicación del evento `PostulacionRecibida`, además de consulta de postulaciones propias.

### Modified Capabilities

- Ninguna spec existente requiere cambios incompatibles (`ms-pos/borradores-postulacion` ya contempla el estado `ENVIADO` y el rechazo `409 BORRADOR_NO_EDITABLE` / `POSTULACION_DUPLICADA`).

## Impact

- Alcance exclusivo en `Apps/services/ms-postulaciones/` (`Domain`, `Application`, `Infrastructure`, `Api` y proyectos de prueba).
- No modifica `MS-PRG`, `MS-BEC` ni módulos de otros integrantes.
- Requiere nueva migración EF Core en `postulaciones` y registro de los nuevos dobles DI (`IPostulacionRepository`, `IPublicadorEventosPostulacion`) en todas las fábricas de pruebas de integración de `MS-POS`.

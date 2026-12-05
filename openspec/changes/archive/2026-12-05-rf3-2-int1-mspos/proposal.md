# Propuesta: rf3-2-int1-mspos (HU 3.2 — Carga y Gestión de Documentos de Soporte en el Borrador)

## Why

Una vez que el postulante inicia o retoma su `BorradorPostulacion` (HU 2.2), necesita adjuntar, previsualizar, reemplazar o eliminar individualmente los documentos obligatorios y opcionales exigidos por la convocatoria (HU 3.1) antes del envío formal (HU 3.3). Esta carga debe ser incremental para tolerar conectividad limitada (RNF de accesibilidad), almacenarse de forma privada en Firebase Storage con URLs firmadas temporales y validarse estrictamente en servidor contra los requisitos de formato, integridad y tamaño máximo (`5 MB`) mientras la convocatoria siga vigente (`23:59:59 UTC-4`).

## What Changes

- **Dominio (`Ascenso.Postulaciones.Domain`)**:
  - Nueva entidad hija `DocumentoSoporteBorrador` dentro de `BorradorPostulacion` (`Id`, `BorradorPostulacionId`, `DocumentoRequeridoId`, `NombreArchivoOriginal`, `TipoMime`, `TamanioBytes`, `RutaAlmacenamiento`, `HashSha256`, `FechaCarga`).
  - Nuevas excepciones de dominio: `BorradorNoEditableException` (`409 BORRADOR_NO_EDITABLE`), `DocumentoSoporteInvalidoException` (`422 DOCUMENTO_SOPORTE_INVALIDO`) y `DocumentoSoporteNoEncontradoException` (`404 DOCUMENTO_SOPORTE_NO_ENCONTRADO`).
  - Servicio de dominio `ValidadorArchivoSoporte`: valida tamaño (`> 0` y `<= min(requisito.TamanioMaximoMb, 5) * 1024 * 1024`), tipo MIME permitido y firma de cabecera (*magic bytes* para PDF, JPG y PNG) para rechazar archivos corruptos o disfrazados.
  - Métodos de comportamiento en la raíz `BorradorPostulacion`: `RegistrarOReemplazarDocumento(...)`, `EliminarDocumento(...)` y `ObtenerDocumento(...)` (bloqueados con `409` si el borrador no está `EN_PROGRESO`).
  - Nuevo puerto `IAlmacenamientoArchivosBorrador` (`SubirAsync`, `GenerarUrlFirmadaLecturaAsync`, `EliminarAsync`) y actualización de `IBorradorPostulacionRepository` (`ObtenerParaActualizarPorIdAsync`).
- **Aplicación (`Ascenso.Postulaciones.Application`)**:
  - `CargarDocumentoBorradorCommand` + validador + handler: valida propiedad del borrador (`404`), estado `EN_PROGRESO` (`409`), vigencia síncrona de la convocatoria en `MS-PRG` con `TimeProvider` (`422 CONVOCATORIA_CERRADA`), existencia del requisito (`404`), validación del archivo (`422`), sube a Firebase Storage, persiste atómicamente y elimina el objeto reemplazado en Firebase (*best-effort*, sin Hangfire).
  - `EliminarDocumentoBorradorCommand` + validador + handler: valida propiedad, estado y vigencia; elimina el metadato en PostgreSQL y borra el archivo en Firebase.
  - `ObtenerPrevisualizacionDocumentoQuery` + validador + handler: valida propiedad del borrador y retorna una URL firmada temporal (`Url`, `ExpiraEn`).
  - Enriquecimiento de `BorradorPostulacionDto` con `DocumentosCargados` y el indicador de completitud (`ObligatoriosCargados`, `TotalObligatorios`).
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`)**:
  - Configuración EF Core `DocumentoSoporteBorradorConfiguracion` (tabla `postulaciones.documentos_soporte_borrador`, FK a `borradores_postulacion`, `CHECK (tamanio_bytes > 0 AND tamanio_bytes <= 5242880)` e índice único compuesto `ux_documentos_soporte_borrador_documento_requerido` sobre `(borrador_postulacion_id, documento_requerido_id)`), traducción en `TraductorExcepcionesPersistencia` y migración EF Core.
  - Adaptadores `AlmacenamientoFirebaseArchivos` (Google Cloud Storage / Firebase con acceso privado y URLs firmadas temporales) y `AlmacenamientoLocalArchivos` (configurable para desarrollo/pruebas), más `OpcionesAlmacenamientoBorrador`.
- **API (`Ascenso.Postulaciones.Api`)**:
  - Endpoints en `BorradoresPostulacionController` (`[Authorize]`):
    - `PUT /api/v1/borradores-postulacion/{borradorId:guid}/documentos/{documentoRequeridoId:guid}` (`multipart/form-data`)
    - `DELETE /api/v1/borradores-postulacion/{borradorId:guid}/documentos/{documentoRequeridoId:guid}`
    - `GET /api/v1/borradores-postulacion/{borradorId:guid}/documentos/{documentoRequeridoId:guid}/previsualizacion`
  - Configuración `Almacenamiento` sin secretos en `appsettings.json`.
- **Alcance excluido**:
  - Sin Hangfire ni workers en segundo plano.
  - No se modifica `MS-PRG`, `MS-BEC` ni módulos del Integrante 2.
  - El envío formal de la postulación pertenece a la HU 3.3.

## Capabilities

### Modified Capabilities
- `ms-pos/borradores-postulacion`: Incorporar carga, reemplazo atómico, eliminación, previsualización con URL firmada temporal e indicador de completitud de documentos de soporte en `BorradorPostulacion`.

## Impact

- Microservicio afectado: `Apps/services/ms-postulaciones/` únicamente.
- Base de datos: nueva tabla `postulaciones.documentos_soporte_borrador` en esquema `postulaciones` con índice único `(borrador_postulacion_id, documento_requerido_id)`.
- Pruebas de integración: registrar sustituto por defecto de `IAlmacenamientoArchivosBorrador` en `PostulacionesWebApplicationFactory` y fábricas de integración.

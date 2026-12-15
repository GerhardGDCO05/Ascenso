# Design: Revisión Documental, Subsanación y Reapertura Excepcional (HU 3.4)

## Context

`MS-POS` ya posee el agregado `Postulacion` con sus `DocumentoPostulacion` (HU 3.3), el servicio de validación de archivos `ValidadorArchivoSoporte` (PDF/PNG/JPG, `<= 5 MB`), el puerto de almacenamiento `IAlmacenamientoArchivosBorrador` (Local/Firebase), la consulta de convocatorias `IConvocatoriasClient` (que expone `FechaLimiteSubsanacionDocumentos`), la verificación de conflicto de interés `IVerificadorConflictoInteresDecisor` y los puertos post-commit `IPublicadorAuditoria` e `IPublicadorEventosPostulacion`.

## Goals / Non-Goals

**Goals:**
- Garantizar la adherencia estricta a los **7 estados oficiales** del PRD para `EstadoPostulacion` y los **6 estados exactos** del DDD V7 para `EstadoDocumentoPostulacion` (`CARGADO`, `EN_REVISION`, `APROBADO`, `RECHAZADO`, `CORREGIDO`, `NO_SUBSANADO`).
- Cumplir el orden de compuertas (`DEC-09` / `RN-POS-08`): solo el `COORDINADOR_PROGRAMA` sin conflicto de interés puede aprobar, rechazar o reabrir documentos cuando `Postulacion.Estado == EN_VERIFICACION` y `ElegibilidadAutomatica ∈ { Aprobada, AnuladaPorExcepcion }`.
- Preservar el historial inmutable en `HistorialDocumentoPostulacion` (`v1` al congelar, `vN+1` al subsanar sin eliminar archivos previos en Firebase Storage).
- Permitir la subsanación del documento rechazado (o reabierto) mientras `ahora <= fechaLimiteCorreccion`, independientemente de si `Convocatoria.FechaCierre` ya expiró (`RN-POS-03`).
- Bloquear la carga extemporánea con `409 PLAZO_SUBSANACION_VENCIDO` y procesar vencimientos automáticos mediante `VencerSubsanacionDocumentosJob` (`BackgroundService` nativo de .NET, sin Hangfire) hacia `NO_SUBSANADO` + `NO_ELEGIBLE` (`DOCUMENTACION_NO_SUBSANADA`).
- Permitir `ReabrirSubsanacionDocumental` únicamente cuando `Estado == NO_ELEGIBLE` y `CausaNoElegibilidad == DOCUMENTACION_NO_SUBSANADA`, exigiendo justificación `>= 10` caracteres y nueva fecha límite futura, devolviendo a `EN_VERIFICACION` y habilitando la carga únicamente de documentos en `NO_SUBSANADO`.
- Transicionar automáticamente de `EN_VERIFICACION` a `EN_EVALUACION` cuando todos los documentos obligatorios queden en `APROBADO` y la elegibilidad automática haya sido aprobada o anulada.

**Non-Goals:**
- No implementa el motor automático de elegibilidad (HU 4.1) ni `AnularElegibilidad` (solo expone `EstadoElegibilidadAutomatica` y `HabilitarVerificacionDocumental` para que HU 4.1 se conecte limpiamente).
- No agrega Hangfire ni modifica `MS-PRG` o `MS-BEC`.

## Decisions

1. **Versionado inmutable y preservación de archivos en Firebase Storage:**
   - Al crearse `DocumentoPostulacion` en el envío formal, nace en estado `CARGADO` (`Congelado = true`, `VersionActual = 1`) y registra la entrada inicial (`NumeroVersion = 1`) en `HistorialDocumentoPostulacion`.
   - Al subsanar (`RECHAZADO -> CORREGIDO` o `NO_SUBSANADO -> CORREGIDO` tras reapertura), se sube el archivo nuevo a una ruta nueva (`postulaciones/{postulacionId}/{documentoRequeridoId}/v{version}/{uuidv7}.{ext}`), **no** se elimina el archivo de la versión previa (evidencia histórica inmutable), se incrementa `VersionActual` y se agrega la entrada `vN+1` a `HistorialDocumentoPostulacion`. Si falla `GuardarCambiosAsync`, sí se limpia el archivo recién subido (huérfano de la transacción fallida).
2. **Reapertura sin perder el estado `NO_SUBSANADO` (`NO_SUBSANADO -> CORREGIDO`):**
   - Siguiendo literalmente el DDD V7 línea 1633 (`NO_SUBSANADO → CORREGIDO solo mediante ReabrirSubsanacionDocumental, que asigna una nueva fechaLimiteCorreccion`), al ejecutar `ReabrirSubsanacionDocumental` la postulación vuelve de `NO_ELEGIBLE` a `EN_VERIFICACION`, los documentos en `NO_SUBSANADO` conservan su estado `NO_SUBSANADO` pero reciben `Congelado = false` y la nueva `FechaLimiteCorreccion` futura (y los documentos `APROBADO` o `CARGADO` siguen congelados). Cuando el postulante sube la corrección dentro de la nueva fecha límite, el documento transiciona `NO_SUBSANADO → CORREGIDO` (`Congelado = true`) creando `vN+1`.
3. **Concurrencia optimista en `Postulacion` y `DocumentoPostulacion`:**
   - Ambos heredan de `EntidadAuditable` con `Version` configurada como concurrency token (`IsConcurrencyToken()`). Cualquier colisión simultánea entre una subida tardía del postulante y el vencimiento automático lanza `DbUpdateConcurrencyException` -> `ExcepcionConflictoConcurrencia` (`409`), protegiendo la integridad del estado.
4. **Job en segundo plano sin Hangfire:**
   - `VencerSubsanacionDocumentosCommandHandler` ejecuta la lógica de negocio (fácilmente verificable en pruebas unitarias y de integración).
   - `VencerSubsanacionDocumentosJob` (`BackgroundService` en `Infrastructure`) lo invoca periódicamente con `PeriodicTimer`, desactivable mediante `SubsanacionDocumentos:JobHabilitado = false` en pruebas.

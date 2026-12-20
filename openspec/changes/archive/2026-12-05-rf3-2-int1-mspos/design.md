# Diseño Técnico: rf3-2-int1-mspos (HU 3.2 — Carga y Gestión de Documentos en el Borrador)

## Contexto y Arquitectura

En `MS-POS` (`Apps/services/ms-postulaciones/`), `BorradorPostulacion` es la raíz del agregado para la preparación incremental de la postulación (DEC-01). Los requisitos documentales (`DocumentoRequeridoConvocatoria`) se consultan en tiempo real desde `MS-PRG` vía `IConvocatoriasClient.ObtenerPorIdAsync`, y los archivos binarios se almacenan de forma privada en Firebase Storage detrás del puerto `IAlmacenamientoArchivosBorrador`.

## Decisiones de Diseño

1. **Agregado `BorradorPostulacion` y entidad hija `DocumentoSoporteBorrador`**:
   - `BorradorPostulacion` mantiene `private readonly List<DocumentoSoporteBorrador> _documentos = [];` expuesto como `IReadOnlyCollection<DocumentoSoporteBorrador> Documentos`.
   - `RegistrarOReemplazarDocumento(...)`:
     - Valida `EstaEnProgreso()` (si no, lanza `BorradorNoEditableException` `409 BORRADOR_NO_EDITABLE`).
     - Si ya existe un `DocumentoSoporteBorrador` con el mismo `DocumentoRequeridoId`, lo actualiza en sitio (conservando el registro único) y retorna `RutaAnterior` para que la capa de aplicación elimine el objeto previo en Firebase tras el commit.
     - Si no existe, crea una nueva instancia `DocumentoSoporteBorrador` y la agrega a `_documentos`.
   - `EliminarDocumento(Guid documentoRequeridoId, Guid usuarioId, DateTimeOffset fecha)`:
     - Valida `EstaEnProgreso()`, busca el documento (si no existe, lanza `DocumentoSoporteNoEncontradoException` `404`), lo remueve de `_documentos` y retorna su `RutaAlmacenamiento` para limpieza en Firebase.

2. **Validación estricta de archivos (`ValidadorArchivoSoporte`)**:
   - Tamaño: `tamanioBytes > 0` y `tamanioBytes <= Math.Min(requisito.TamanioMaximoMb, 5) * 1024L * 1024L` (tope duro de `5 MB` = `5,242,880` bytes).
   - Tipo MIME: normalizado `Trim().ToLowerInvariant()` y perteneciente a `requisito.TiposMimePermitidos`.
   - Integridad de cabecera (*magic bytes*):
     - `application/pdf`: comienza con `%PDF-` (`0x25 0x50 0x44 0x46 0x2D`).
     - `image/jpeg` / `image/jpg`: comienza con `0xFF 0xD8 0xFF`.
     - `image/png`: comienza con `0x89 0x50 0x4E 0x47 0x0D 0x0A 0x1A 0x0A`.
   - Cualquier incumplimiento lanza `DocumentoSoporteInvalidoException` (`422 DOCUMENTO_SOPORTE_INVALIDO`).

3. **Almacenamiento en Firebase Storage y limpieza de huérfanos (sin Hangfire)**:
   - Puerto `IAlmacenamientoArchivosBorrador` en `Domain/Interfaces/`:
     - `SubirAsync(Stream contenido, string tipoMime, string rutaLogica, CancellationToken)` → retorna `ResultadoArchivoAlmacenado(RutaAlmacenamiento, HashSha256, TamanioBytes)`.
     - `GenerarUrlFirmadaLecturaAsync(string rutaAlmacenamiento, TimeSpan vigencia, CancellationToken)` → retorna `UrlPrevisualizacionDocumento(Url, ExpiraEn)`.
     - `EliminarAsync(string rutaAlmacenamiento, CancellationToken)`.
   - Al subir/reemplazar: primero se sube el archivo nuevo a una ruta lógica única `borradores/{borradorId:D}/{documentoRequeridoId:D}/{Guid.CreateVersion7():D}{extension}`; luego se guarda en PostgreSQL (`GuardarCambiosAsync`). Si falla PostgreSQL, se intenta limpiar el archivo recién subido (*compensación best-effort*). Si PostgreSQL confirma y había una `RutaAnterior`, se elimina la `RutaAnterior` (*best-effort* logueando advertencia si falla, sin tumbar la respuesta exitosa).
   - En `Infrastructure`: `AlmacenamientoFirebaseArchivos` (usando `Google.Cloud.Storage.V1` + `UrlSigner` con vigencia configurable por defecto 15 min) y `AlmacenamientoLocalArchivos` cuando `Almacenamiento:Proveedor = Local` (desarrollo/pruebas locales).

4. **Persistencia y concurrencia**:
   - `BorradorPostulacionRepository` incluye `.Include(b => b.Documentos)` en `ObtenerPorIdAsync`, `ObtenerParaActualizarPorIdAsync` (con tracking para mutaciones) y `ObtenerPorPostulanteYConvocatoriaAsync`.
   - Tabla `postulaciones.documentos_soporte_borrador` con índice único compuesto `ux_documentos_soporte_borrador_documento_requerido` sobre `(borrador_postulacion_id, documento_requerido_id)` y `CHECK (tamanio_bytes > 0 AND tamanio_bytes <= 5242880)`.

5. **Indicador de completitud en `BorradorPostulacionDto`**:
   - `BorradorPostulacionDto` incluye `DocumentosCargados` (`IReadOnlyList<DocumentoSoporteBorradorDto>`), `ObligatoriosCargados` (`int`) y `TotalObligatorios` (`int`) calculados cruzando los requisitos de la convocatoria con los documentos cargados en el borrador.

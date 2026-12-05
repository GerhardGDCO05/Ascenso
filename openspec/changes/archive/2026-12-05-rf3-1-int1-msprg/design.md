# Diseño Técnico: rf3-1-int1-msprg (HU 3.1 — Configuración de Documentos Requeridos)

## Contexto y Frontera

`Convocatoria` y sus entidades hijas `DocumentoRequerido` residen en `MS-PRG` (`Apps/services/ms-prg/`, esquema `programas`), según `docs/Explicacion_del_DDD_V7.md` y la HU 2.1 ya implementada. `MS-POS` consume esta lista en solo lectura mediante `IConvocatoriasClient` (HU 2.1 y HU 2.2) y la usará como base de validación en las HU 3.2 y 3.3 (carga en Firebase).

## Decisiones de Diseño

1. **Invariantes en la raíz del agregado `Convocatoria` y entidad `DocumentoRequerido`**:
   - Todas las mutaciones (`AgregarDocumento`, `EditarDocumento`, `QuitarDocumento`) pasan por `Convocatoria` invocando `AsegurarBorrador()` (lanza `ConvocatoriaNoEditableException` `409 CONVOCATORIA_NO_EDITABLE` si `Estado != EstadoConvocatoria.Borrador`).
   - `DocumentoRequerido` encapsula sus invariantes en `Crear(...)` y `Actualizar(...)`:
     - `TipoDocumento` obligatorio (`<= 60` caracteres, normalizado `Trim().ToUpperInvariant()`).
     - `Nombre` obligatorio (`<= 200` caracteres, `Trim()`).
     - `Descripcion` opcional (`<= 1000` caracteres, `Trim()` o `null`).
     - `TiposMimePermitidos` al menos 1 elemento no vacío (normalizados `Trim().ToLowerInvariant()`, sin duplicados).
     - `TamanioMaximoMb` estrictamente en `[1, 5]` (`DocumentoRequerido.TamanioMaximoPermitidoMb = 5`).
   - `Convocatoria` valida que no exista otro `DocumentoRequerido` (excluyendo el propio `documentoId` al editar) con el mismo `Nombre` usando `StringComparison.OrdinalIgnoreCase`, lanzando `DocumentoRequeridoDuplicadoException` (`409 DOCUMENTO_REQUERIDO_DUPLICADO`).

2. **Integridad y concurrencia en PostgreSQL**:
   - Índice único compuesto `ux_documentos_requeridos_convocatoria_nombre` sobre `(convocatoria_id, nombre)` en `programas.documentos_requeridos`.
   - `CHECK` `ck_documento_requerido_tamanio_positivo` actualizado a `tamanio_maximo_mb BETWEEN 1 AND 5`.
   - `ProgramasDbContext.GuardarCambiosAsync` intercepta `PostgresException` con `SqlState == 23505` y `ConstraintName == "ux_documentos_requeridos_convocatoria_nombre"` para lanzar `DocumentoRequeridoDuplicadoException` (`409`).
   - Nota de migración: reemplazar `ck_documento_requerido_tamanio_positivo` y agregar `ux_documentos_requeridos_convocatoria_nombre` en una migración limpia sobre `Convocatorias`.

3. **Casos de uso CQRS-Lite**:
   - `EditarDocumentoRequeridoCommand` + `EditarDocumentoRequeridoCommandValidator` + `EditarDocumentoRequeridoCommandHandler`: inyecta `IRelojConvocatorias` para pasar `_reloj.Ahora` al agregado de forma determinista y devuelve `DocumentoRequeridoDto` (`200 OK`).
   - `ConsultarDocumentosRequeridosQuery(Guid ConvocatoriaId)` + `ConsultarDocumentosRequeridosQueryHandler`: lee la convocatoria y devuelve `IReadOnlyList<DocumentoRequeridoDto>` ordenados por `Nombre`.
   - `AgregarDocumentoRequeridoCommandValidator`: ajustar `InclusiveBetween(1, 5)` y validar que `TiposMimePermitidos` contenga al menos un formato no vacío.

4. **Endpoints REST y Seguridad (`ConvocatoriasController`)**:
   - `GET /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos` (`[Authorize(Policy = PermisosConvocatoria.Leer)]`, `200`, `401`, `403`, `404`).
   - `PUT /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}` (`[Authorize(Policy = PermisosConvocatoria.Editar)]`, `200`, `400`, `401`, `403`, `404`, `409`).
   - `POST` y `DELETE` ya existentes conservan sus rutas y políticas (`PermisosConvocatoria.Editar`).

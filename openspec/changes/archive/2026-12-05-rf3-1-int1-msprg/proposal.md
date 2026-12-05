# Propuesta: rf3-1-int1-msprg (HU 3.1 — Configuración de Documentos Requeridos por Convocatoria)

## Why

La base de `Convocatoria` y `DocumentoRequerido` en `MS-PRG` (HU 2.1) ya permite agregar y quitar documentos requeridos en estado `BORRADOR`, pero aún no cubre por completo la **Historia 3.1 (RF-03)**:
1. Falta la operación de **edición** de un documento requerido existente (`PUT /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos/{documentoId}`) y la **consulta** directa de la lista (`GET /api/v1/convocatorias/{convocatoriaId}/documentos-requeridos`).
2. No se valida el **tope máximo de 5 MB** (`1 <= TamanioMaximoMb <= 5`) en dominio, validador ni restricción `CHECK` de PostgreSQL (actualmente permite hasta 50 MB / sin cota superior en BD).
3. No existe validación ni restricción única de **nombre duplicado dentro de la misma convocatoria** (`(convocatoria_id, nombre)` en PostgreSQL) para prevenir duplicados o colisiones concurrentes.

Completar estas capacidades en `MS-PRG` congela la configuración documental al publicar la convocatoria y deja listo el catálogo que `MS-POS` ya consume en HU 2.2 y validará al cargar soportes en HU 3.2 y 3.3.

## What Changes

- **Dominio (`Ascenso.Programas.Domain`)**:
  - Nueva excepción `DocumentoRequeridoDuplicadoException` (`409 Conflict`, código `DOCUMENTO_REQUERIDO_DUPLICADO`).
  - Actualizar `DocumentoRequerido`: restringir `TamanioMaximoMb` al rango `[1, 5]` (constante `TamanioMaximoPermitidoMb = 5`) y agregar método `Actualizar(...)` para editar tipo, nombre, descripción/instrucciones, obligatoriedad, formatos MIME permitidos y tamaño máximo.
  - Actualizar `Convocatoria`: validar unicidad de nombre (insensible a mayúsculas/minúsculas) en `AgregarDocumento(...)` y agregar `EditarDocumento(...)` restringido al estado `BORRADOR`.
- **Aplicación (`Ascenso.Programas.Application`)**:
  - Ajustar `AgregarDocumentoRequeridoCommandValidator` a `InclusiveBetween(1, 5)` y formatos MIME no vacíos/no en blanco.
  - Agregar `EditarDocumentoRequeridoCommand`, `EditarDocumentoRequeridoCommandValidator` y `EditarDocumentoRequeridoCommandHandler`.
  - Agregar `ConsultarDocumentosRequeridosQuery` y `ConsultarDocumentosRequeridosQueryHandler`.
  - Registrar los nuevos handlers en `DependencyInjection.cs`.
- **Infraestructura (`Ascenso.Programas.Infrastructure`)**:
  - Actualizar `DocumentoRequeridoConfiguracion`: `CHECK` `tamanio_maximo_mb BETWEEN 1 AND 5` e índice único compuesto `ux_documentos_requeridos_convocatoria_nombre` sobre `(convocatoria_id, nombre)`.
  - Traducir violaciones de `ux_documentos_requeridos_convocatoria_nombre` en `ProgramasDbContext.GuardarCambiosAsync` a `DocumentoRequeridoDuplicadoException` (`409`).
  - Generar migración EF Core `DocumentosRequeridosRestriccionesHu31`.
- **API (`Ascenso.Programas.Api`)**:
  - Exponer `GET /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos` (`[Authorize(Policy = PermisosConvocatoria.Leer)]`) y `PUT /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}` (`[Authorize(Policy = PermisosConvocatoria.Editar)]`) en `ConvocatoriasController`.
- **Alcance excluido**:
  - No se modifica `MS-POS` ni `MS-BEC`.
  - La carga real de archivos en Firebase Storage pertenece a las HU 3.2 y 3.3 (`MS-POS`).

## Capabilities

### Modified Capabilities
- `ms-prg/convocatorias`: Completar la configuración CRUD (creación, edición, eliminación y consulta) de `DocumentoRequerido` en estado `BORRADOR`, tope de 5 MB, unicidad `(convocatoria_id, nombre)` y bloqueo estricto tras la publicación.

## Impact

- Microservicio afectado: `Apps/services/ms-prg/` únicamente.
- Contratos hacia `MS-POS`: se mantiene intacto el DTO `DocumentoRequeridoDto` consumido por `MS-POS` en `GET /internal/v1/convocatorias/abiertas` y `GET /internal/v1/convocatorias/{id}`.
- Base de datos: nueva migración en esquema `programas` sobre la tabla `documentos_requeridos`.

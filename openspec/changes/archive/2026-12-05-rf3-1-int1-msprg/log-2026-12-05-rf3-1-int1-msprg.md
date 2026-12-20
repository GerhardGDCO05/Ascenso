# Bitácora de archivo: rf3-1-int1-msprg

**Fecha:** 2026-12-05  
**Microservicio:** MS-PRG  
**Change:** `rf3-1-int1-msprg`

## Resultado

Se completó en `MS-PRG` la **Historia 3.1 (RF-03)**: configuración granular (creación, edición, eliminación y consulta) de documentos requeridos por convocatoria en estado `BORRADOR`, con bloqueo en `PUBLICADA` o posterior (`409 CONVOCATORIA_NO_EDITABLE`).

- **Dominio**: nueva excepción `DocumentoRequeridoDuplicadoException` (`409 DOCUMENTO_REQUERIDO_DUPLICADO`), tope máximo `1..5` MB (`TamanioMaximoPermitidoMb = 5`) y método `Actualizar(...)` en `DocumentoRequerido`, validación de unicidad por nombre y `EditarDocumento(...)` en `Convocatoria`.
- **Aplicación**: `EditarDocumentoRequeridoCommand` (+ validador y handler con `IRelojConvocatorias`), `ConsultarDocumentosRequeridosQuery` (+ handler) y ajuste del validador de creación al tope de `5` MB y formatos MIME no vacíos.
- **Infraestructura**: `CHECK` `tamanio_maximo_mb BETWEEN 1 AND 5`, índice único compuesto `ux_documentos_requeridos_convocatoria_nombre` sobre `(convocatoria_id, nombre)`, traducción de unicidad en `ProgramasDbContext` y migración EF Core `20261205202651_DocumentosRequeridosRestriccionesHu31`.
- **API**: endpoints `GET /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos` y `PUT /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}` en `ConvocatoriasController`.

La spec delta se sincronizó en `openspec/specs/ms-prg/convocatorias/spec.md`.

## Verificación

- `dotnet build Apps\services\ms-prg\Ascenso.Programas.sln --configuration Release --warnaserror`: correcto, 0 errores y 0 advertencias.
- `dotnet test Apps\services\ms-prg\Ascenso.Programas.sln --configuration Release --no-build`: 240 pruebas correctas (`Domain.Tests`: 97, `Application.Tests`: 61, `ArchitectureTests`: 9, `IntegrationTests`: 73).
- `openspec validate rf3-1-int1-msprg --strict`: válido.

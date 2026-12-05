# Tasks

> Convenciones para todas las tareas: rutas relativas a `Apps/services/ms-prg/`; namespaces *file-scoped*; nombres de dominio en español; sin setters públicos; todo método asíncrono recibe y propaga `CancellationToken`; `TreatWarningsAsErrors` activo.

## 1. Dominio: tope 5 MB, edición, unicidad de nombre y excepción `409`

- [x] 1.1 Crear `Ascenso.Programas.Domain/Excepciones/DocumentoRequeridoDuplicadoException.cs` (`409 Conflict`, código `DOCUMENTO_REQUERIDO_DUPLICADO`).
- [x] 1.2 Actualizar `Ascenso.Programas.Domain/Convocatorias/Entidades/DocumentoRequerido.cs`: agregar constante `TamanioMaximoPermitidoMb = 5`, validar rango `1..5` (rechazando `<= 0` y `> 5` con `DocumentoRequeridoInvalidoException`) y agregar método `Actualizar(...)`.
- [x] 1.3 Actualizar `Ascenso.Programas.Domain/Convocatorias/Agregados/Convocatoria.cs`: validar unicidad de nombre (insensible a mayúsculas/minúsculas y espacios laterales) en `AgregarDocumento(...)` y agregar `EditarDocumento(...)` restringido a `EstadoConvocatoria.Borrador` (excluyendo el propio `documentoId` al validar duplicado).
- [x] 1.4 Agregar pruebas unitarias atómicas de dominio en `tests/Ascenso.Programas.Domain.Tests/Convocatorias/ConvocatoriaTests.cs` (una regla por prueba, bordes exactos `0`, `1`, `5`, `6` MB, formatos vacíos/en blanco, nombre duplicado con distinto casing, edición conservando/cambiando nombre en `BORRADOR` y rechazo `409` en `PUBLICADA`/`CERRADA`); verificar con `dotnet test tests/Ascenso.Programas.Domain.Tests`.

## 2. Aplicación: edición y consulta de documentos requeridos

- [x] 2.1 Actualizar `AgregarDocumentoRequeridoCommandValidator.cs` para restringir `TamanioMaximoMb` con `InclusiveBetween(1, 5)` y validar que `TiposMimePermitidos` no contenga solo cadenas vacías.
- [x] 2.2 Crear `EditarDocumentoRequeridoCommand.cs`, `EditarDocumentoRequeridoCommandValidator.cs` y `EditarDocumentoRequeridoCommandHandler.cs` (inyectando `IRelojConvocatorias` para fecha determinista) en `Ascenso.Programas.Application/Convocatorias/Comandos/EditarDocumentoRequerido/`.
- [x] 2.3 Crear `ConsultarDocumentosRequeridosQuery.cs` y `ConsultarDocumentosRequeridosQueryHandler.cs` en `Ascenso.Programas.Application/Convocatorias/Consultas/ConsultarDocumentosRequeridos/`, y registrar ambos handlers nuevos en `Ascenso.Programas.Application/DependencyInjection.cs`.
- [x] 2.4 Agregar pruebas unitarias atómicas en `tests/Ascenso.Programas.Application.Tests/Convocatorias/` cubriendo `EditarDocumentoRequeridoCommandHandler`, `ConsultarDocumentosRequeridosQueryHandler` y bordes de `1..5` MB en validadores (verificando resultado y estado observable sin `Verify`/`Received` sobre consultas); verificar con `dotnet test tests/Ascenso.Programas.Application.Tests` y `tests/Ascenso.Programas.ArchitectureTests`.

## 3. Infraestructura: restricción `1..5` MB, índice único y migración

- [x] 3.1 Actualizar `Ascenso.Programas.Infrastructure/Persistence/Configuraciones/DocumentoRequeridoConfiguracion.cs` (`CHECK` `tamanio_maximo_mb BETWEEN 1 AND 5` e índice único `ux_documentos_requeridos_convocatoria_nombre` sobre `(convocatoria_id, nombre)`) y traducir la violación del índice en `ProgramasDbContext.cs` a `DocumentoRequeridoDuplicadoException`.
- [x] 3.2 Generar la migración EF Core `DocumentosRequeridosRestriccionesHu31` en `Ascenso.Programas.Infrastructure/Persistence/Migrations/` y verificar compilación con `dotnet build Ascenso.Programas.sln --configuration Release --warnaserror`.
- [x] 3.3 Agregar pruebas de persistencia contra PostgreSQL real verificando el índice único `(convocatoria_id, nombre)` y el `CHECK` de `1..5` MB; ejecutar `dotnet test tests/Ascenso.Programas.IntegrationTests --filter "Convocatoria|DocumentoRequerido"`.

## 4. API, OpenAPI y verificación integral

- [x] 4.1 Exponer `GET /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos` y `PUT /api/v1/convocatorias/{convocatoriaId:guid}/documentos-requeridos/{documentoId:guid}` en `Ascenso.Programas.Api/Controllers/v1/ConvocatoriasController.cs`.
- [x] 4.2 Agregar pruebas de integración HTTP (creación, edición, listado, eliminación en `BORRADOR`; `400` por tamaño `> 5` MB / sin formatos; `409` por nombre duplicado y por mutación en `PUBLICADA`; `403` sin permiso) en `tests/Ascenso.Programas.IntegrationTests/Api/ConvocatoriasApiIntegrationTests.cs`.
- [x] 4.3 Ejecutar `dotnet build Apps/services/ms-prg/Ascenso.Programas.sln --configuration Release --warnaserror`, `dotnet test Apps/services/ms-prg/Ascenso.Programas.sln --configuration Release --no-build` y `openspec validate rf3-1-int1-msprg --strict`.

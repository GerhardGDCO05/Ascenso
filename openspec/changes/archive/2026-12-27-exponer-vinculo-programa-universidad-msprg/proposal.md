# Proposal

## Why

El flujo de entrega de reportes académicos por el rol `ENLACE_UNIVERSIDAD` (`POST /api/v1/becas/{becaId}/reportes-academicos` en `MS-BEC`) permanece bloqueado en fallo cerrado (`403`) porque `MS-PRG` aún no expone un contrato interno que certifique el vínculo entre un `ProgramaBeca` y una `UniversidadAliada` junto con su vigencia operativa, vigencia de convenio y usuario enlace. Con la confirmación de `MS-PLT` sobre la **Opción A** (emitir el claim `universidad_id` en el JWT de `ENLACE_UNIVERSIDAD`), `MS-PRG` ya dispone de todos los datos en su dominio (`ProgramaBeca` y `UniversidadAliada`) para exponer este endpoint sin migraciones EF Core ni tablas espejo, destrabando la integración de `MS-BEC` y cerrando las aclaraciones contractuales pendientes.

## What Changes

- **Nuevo endpoint interno en `MS-PRG` (`ProgramasInternosController`)**:
  - `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`
  - Protegido con token S2S de Keycloak y política PBAC `programas:leer` (`401 Unauthorized` / `403 PERMISO_DENEGADO`).
  - Validación de parámetros (`400 SOLICITUD_INVALIDA` si `programaBecaId` o `universidadAliadaId` es `Guid.Empty`).
  - Diferenciación explícita de `404 Not Found` (`ProblemDetails`) con `PROGRAMA_BECA_NO_ENCONTRADO` y `UNIVERSIDAD_ALIADA_NO_ENCONTRADA`.
  - Respuesta `200 OK` con `{ programaBecaId, universidadAliadaId, programaEstado, universidadActiva, tieneConvenioVigente, vinculadaAlPrograma, usuarioEnlaceId }` evaluada con fecha UTC del servidor (`IRelojConvocatorias` / `DateTimeOffset.UtcNow`), devolviendo siempre el `programaEstado` real (sin convertir programas no activos en `404`) y sin loguear ni propagar `usuarioEnlaceId` fuera de esta API interna S2S.
- **Capa de Aplicación e Infraestructura de `MS-PRG`**:
  - Consulta CQRS-Lite `ObtenerVinculoProgramaUniversidadInternoQuery`, su manejador `ObtenerVinculoProgramaUniversidadInternoQueryHandler` y DTO `VinculoProgramaUniversidadInternoDto`.
  - Extensión del puerto `IProgramaInternoReader` y su adaptador `ProgramaInternoReader` (`AsNoTracking`, cargando `ProgramaBeca` y `UniversidadAliada` con `Convenios`).
  - Soporte en `UniversidadAliadaNoEncontradaException` para emitir el código contractual `UNIVERSIDAD_ALIADA_NO_ENCONTRADA` sin alterar el código existente `UNIVERSIDAD_NO_ENCONTRADA` usado por los endpoints previos de universidades.
- **Actualización de contratos y documentación de handoff**:
  - Actualización de `docs/contratos/ms-prg/vinculo-programa-universidad.md` marcando el endpoint como implementado en `MS-PRG`, incorporando la Opción A de `MS-PLT`, la semántica exacta de los 4 campos de evaluación, el reloj UTC, la restricción de privacidad de `usuarioEnlaceId`, la responsabilidad de `MS-BEC` de validar la pertenencia a la beca concreta y la sección final **"Resumen de integración (Handoff para MS-BEC y MS-PLT)"**.
  - Actualización de `docs/contratos/ms-bec/acuerdos-pendientes.md` reflejando que `MS-PRG` ya expuso el endpoint y los pasos pendientes en `MS-PLT` y `MS-BEC`.
- **Pruebas unitarias e integración**:
  - Pruebas unitarias en `Ascenso.Programas.Application.Tests` y pruebas HTTP/integración en `ContratosInternosApiIntegrationTests.cs` (más verificación de lectura real EF Core con PostgreSQL/Testcontainers) cubriendo todos los escenarios `200`, `400`, `401`, `403` y `404`.

## Capabilities

### New Capabilities

_(Ninguna; el nuevo contrato amplía la capacidad existente de contratos internos de programas en `MS-PRG`.)_

### Modified Capabilities

- `ms-prg/programas`: Agregar el requerimiento de contrato interno de consulta de vínculo programa–universidad (`GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo`), especificando su autorización PBAC (`programas:leer`), validación de entrada (`400`), códigos diferenciados de `404`, semántica exacta de los campos calculados con reloj UTC y restricción de privacidad sobre `usuarioEnlaceId`.

## Impact

- **Código afectado (exclusivamente en `Apps/services/ms-prg/`)**:
  - `Ascenso.Programas.Domain`: extensión compatible hacia atrás en `UniversidadAliadaNoEncontradaException` (sin nuevas tablas, columnas ni migraciones EF Core).
  - `Ascenso.Programas.Application`: nuevo caso de uso `ObtenerVinculoProgramaUniversidadInterno`, nuevo DTO en `ProgramaInternoDtos.cs`, nuevo método en `IProgramaInternoReader.cs` y registro DI en `DependencyInjection.cs`.
  - `Ascenso.Programas.Infrastructure`: implementación del método de lectura `AsNoTracking` en `ProgramaInternoReader.cs`.
  - `Ascenso.Programas.Api`: nueva acción en `ProgramasInternosController.cs`.
  - `tests/`: pruebas unitarias en `Ascenso.Programas.Application.Tests` y de integración en `Ascenso.Programas.IntegrationTests`.
- **Documentación contractual afectada**:
  - `docs/contratos/ms-prg/vinculo-programa-universidad.md`
  - `docs/contratos/ms-bec/acuerdos-pendientes.md`
- **Fuera de alcance**: no se modifica `Apps/services/ms-becas/`, `Apps/services/ms-plt/`, `frontend/`, migraciones EF Core ni `openspec/roadmaps/`.

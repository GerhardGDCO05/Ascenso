# Bitácora de Cierre — `pbac-hu3-4-int1-mspos`

- **Fecha:** 2026-12-20
- **Rama:** `refactor/ms-pos-hu3-4-pbac-revisar-documentos` (base `origin/develop` `2d4ed965`)
- **Microservicio:** `MS-POS` (`Apps/services/ms-postulaciones/`)
- **Objetivo:** Migrar los 3 endpoints de revisión y reapertura documental de **HU 3.4** (`aprobar`, `rechazar` y `reabrir-subsanacion`) de la política heredada por rol (`PoliticasAutorizacionRubricas.CoordinadorPrograma`) a PBAC estricto (`postulaciones:revisar_documentos`), sin afectar los módulos del Integrante 2.

## Cambios aplicados
- `PoliticasAutorizacionDocumentosPostulacion.cs`: evaluación pura del claim `permissions` para `postulaciones:revisar_documentos` (claim plano, múltiples claims, arreglo JSON y listas delimitadas).
- `Program.cs`: registro de la política `RevisionDocumentosPostulacion`.
- `ManejadorResultadoAutorizacionRubricas.cs`: mapeo de `RevisionDocumentosPostulacion` a `"la revisión documental de postulaciones"` para respuestas `403 PERMISO_DENEGADO`.
- `PostulacionesController.cs`: migración de `POST /documentos/{id}/aprobar`, `POST /documentos/{id}/rechazar` y `POST /reabrir-subsanacion`.
- Pruebas: `PoliticasAutorizacionDocumentosPostulacionTests.cs` y actualización/ampliación de `PostulacionesControllerTests.cs` (rol personalizado `ASISTENTE_DOCUMENTAL`, denegación `403` por rol sin permiso PBAC, prioridad `401` anónima y bordes de parseo).

## Auditoría y Verificación Final (CI `Release --warnaserror`)
- **Fábricas revisadas:** `PostulacionesWebApplicationFactory`, `EnsambladoApiTests`, `SwaggerApiTests`, `Controllers/`, `Seguridad/` y suites `RF06`–`RF10` / `RF39`.
- `dotnet restore --locked-mode`: OK
- `dotnet build --no-restore --configuration Release --warnaserror`: 0 advertencias, 0 errores
- `dotnet format --verify-no-changes --no-restore` (archivos tocados): OK
- `Domain.Tests`: **864/864**
- `Application.Tests`: **758/758**
- `ArchitectureTests`: **11/11**
- `IntegrationTests` (suite completa): **960/960**
- **Total:** **2,593/2,593 pruebas superadas** (`0` fallidas, `0` omitidas)
- `openspec validate pbac-hu3-4-int1-mspos --strict`: válido

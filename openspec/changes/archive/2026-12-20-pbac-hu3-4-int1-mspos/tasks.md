# Tasks: Migración a PBAC estricto (`postulaciones:revisar_documentos`) en HU 3.4 de MS-POS

> **Instrucciones de ejecución:**
> - Este cambio es estrictamente de capa API y pruebas de integración en `Apps/services/ms-postulaciones/` (sin cambios en Dominio, Aplicación ni Infraestructura, y sin tocar ningún módulo del Integrante 2).
> - Cumplir estrictamente `.agents/rules/ms-postulaciones-verificacion-y-ci.md` y `docs/est_ndar_de_testing_net_ddd_hexagonal .md`: revisar todas las fábricas de `Ascenso.Postulaciones.IntegrationTests`, usar relojes deterministas, 1 regla por prueba y ejecutar la suite completa de integración en `Release`.

---

## 1. Grupo 1 — Política PBAC y Manejador de Autorización (`Ascenso.Postulaciones.Api/Seguridad`)

- [x] 1.1 Crear `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Seguridad/PoliticasAutorizacionDocumentosPostulacion.cs`:
  - Declarar `ClaimPermissions = "permissions"`, `RevisionDocumentos = "RevisionDocumentosPostulacion"` y `PermisoRevisarDocumentos = "postulaciones:revisar_documentos"`.
  - Implementar `RequerirPermiso(this AuthorizationPolicyBuilder builder, string permisoRequerido)` exigiendo usuario autenticado y `TienePermiso(ctx.User, permisoRequerido)`.
  - Implementar `TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)` soportando múltiples claims `permissions`, arreglos JSON (`["postulaciones:revisar_documentos"]`) y listas separadas por espacio o coma, normalizando con `.Trim().ToLowerInvariant()`.
- [x] 1.2 Registrar la política `PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos` en `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Program.cs` dentro de `AddAuthorization`.
- [x] 1.3 Registrar `[PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos] = "la revisión documental de postulaciones"` en `_recursosPorPolitica` de `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Seguridad/ManejadorResultadoAutorizacionRubricas.cs`.

---

## 2. Grupo 2 — Endpoints de HU 3.4 en `PostulacionesController`

- [x] 2.1 En `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Controllers/v1/PostulacionesController.cs`, reemplazar `[Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]` por `[Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos)]` únicamente en:
  - `AprobarDocumento` (`POST {postulacionId:guid}/documentos/{documentoRequeridoId:guid}/aprobar`)
  - `RechazarDocumento` (`POST {postulacionId:guid}/documentos/{documentoRequeridoId:guid}/rechazar`)
  - `ReabrirSubsanacion` (`POST {postulacionId:guid}/reabrir-subsanacion`)

---

## 3. Grupo 3 — Pruebas de Integración, Auditoría de Fábricas y CI Completo (`ms-postulaciones`)

- [x] 3.1 Actualizar las 3 pruebas existentes de HU 3.4 con acceso autorizado en `Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/Controllers/PostulacionesControllerTests.cs` (`PostAprobarDocumento_...`, `PostRechazarDocumento_CoordinadorConConflictoInteres_...`, `PostReabrirSubsanacion_...`) para autenticar el cliente con `CrearClienteConClaims(..., permisos: [PoliticasAutorizacionDocumentosPostulacion.PermisoRevisarDocumentos])`.
- [x] 3.2 Agregar pruebas dedicadas de PBAC estricto (1 regla por prueba):
  - En `PostulacionesControllerTests.cs` (o clase dedicada en `Seguridad/PoliticasAutorizacionDocumentosPostulacionTests.cs`):
    - Acceso permitido a `aprobar`, `rechazar` y `reabrir-subsanacion` con un **rol personalizado** (ej. `"ASISTENTE_DOCUMENTAL"`) que porte el permiso `postulaciones:revisar_documentos` (demostrando OCP).
    - Rechazo `403 Forbidden` con `codigo = "PERMISO_DENEGADO"` en los 3 endpoints cuando el token trae únicamente `roles = ["COORDINADOR_PROGRAMA"]` sin el permiso `postulaciones:revisar_documentos`.
    - Parseo de `permissions` en formato claim plano, arreglo JSON y lista delimitada, y rechazo cuando falta el permiso o contiene un permiso distinto (`postulaciones:leer_todas`).
- [x] 3.3 Auditar todas las fábricas de pruebas en `Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/` (`WebApplicationFactory<Program>`, `IClassFixture`, `ConfigureTestServices`, `WithWebHostBuilder`, `Controllers/`, `Seguridad/`, `SwaggerApiTests.cs`, `EnsambladoApiTests.cs`).
- [x] 3.4 Ejecutar los 5 pasos exactos de CI para `Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln` en `Release --warnaserror` (incluyendo suite completa de `Ascenso.Postulaciones.IntegrationTests.csproj`) + `dotnet format --verify-no-changes` sobre los archivos tocados + `git diff --check` + `openspec validate pbac-hu3-4-int1-mspos --strict`.

---

## Correcciones de Auditoría

- [x] A.1 Reforzar cobertura de bordes y prioridad conforme a `docs/est_ndar_de_testing_net_ddd_hexagonal .md`: agregar pruebas de múltiples claims `permissions` independientes y bordes vacíos (`""`, `"   "`, `"[]"`) en `PoliticasAutorizacionDocumentosPostulacionTests`, agregar prueba `401 Unauthorized` para peticiones anónimas sobre los 3 endpoints de HU 3.4 (prioridad `401` sobre `403`) y usar literales fijos de fecha en los nuevos tests de `PostulacionesControllerTests`.

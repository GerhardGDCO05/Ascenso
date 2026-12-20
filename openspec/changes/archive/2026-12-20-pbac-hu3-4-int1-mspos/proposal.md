# Proposal: Migración a PBAC estricto (`postulaciones:revisar_documentos`) en endpoints de HU 3.4 de MS-POS

## Why

Los tres endpoints de revisión y reapertura documental de **HU 3.4** en `MS-POS` (`aprobar`, `rechazar` y `reabrir-subsanacion` de `PostulacionesController`) se implementaron inicialmente reutilizando la política heredada por rol `PoliticasAutorizacionRubricas.CoordinadorPrograma` (`RequireRole("COORDINADOR_PROGRAMA")`). Esto genera dos problemas:
1. Incumple el Principio Abierto/Cerrado (OCP) de **HU 37.1** y el estándar oficial en `docs/est_ndar_de_permisos_y_realm.md`, impidiendo que un rol personalizado configurado en `MS-PLT` con el permiso `postulaciones:revisar_documentos` opere estos endpoints sin cambios de código.
2. Ante un `403 Forbidden`, `ManejadorResultadoAutorizacionRubricas` respondía un `ProblemDetails` mencionando `"las rúbricas de evaluación"` por compartir política con el módulo de rúbricas del Integrante 2.

## What Changes

- **Política PBAC dedicada en `Ascenso.Postulaciones.Api/Seguridad/`:**
  - Crear `PoliticasAutorizacionDocumentosPostulacion.cs` con:
    - `public const string ClaimPermissions = "permissions";`
    - `public const string RevisionDocumentos = "RevisionDocumentosPostulacion";`
    - `public const string PermisoRevisarDocumentos = "postulaciones:revisar_documentos";`
    - Helper puro `TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)` que soporte claims `permissions` emitidos tanto como múltiples claims planos como arreglo JSON (`["postulaciones:revisar_documentos"]`) o lista delimitada, normalizando espacios y mayúsculas/minúsculas.
- **Registro en `Program.cs` y `ManejadorResultadoAutorizacionRubricas.cs`:**
  - Registrar `PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos` exigiendo usuario autenticado + permiso atómico `postulaciones:revisar_documentos` (PBAC estricto, sin roles quemados).
  - Registrar `[PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos] = "la revisión documental de postulaciones"` en `ManejadorResultadoAutorizacionRubricas` para emitir `403 Forbidden` con `codigo = "PERMISO_DENEGADO"` y detalle exacto del recurso.
- **Endpoints de HU 3.4 en `PostulacionesController.cs`:**
  - Cambiar `[Authorize(Policy = PoliticasAutorizacionRubricas.CoordinadorPrograma)]` por `[Authorize(Policy = PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos)]` únicamente en:
    - `POST /api/v1/postulaciones/{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/aprobar`
    - `POST /api/v1/postulaciones/{postulacionId:guid}/documentos/{documentoRequeridoId:guid}/rechazar`
    - `POST /api/v1/postulaciones/{postulacionId:guid}/reabrir-subsanacion`
- **Pruebas en `Ascenso.Postulaciones.IntegrationTests`:**
  - Actualizar las pruebas de HU 3.4 en `PostulacionesControllerTests.cs` para enviar el claim `permissions = postulaciones:revisar_documentos`.
  - Agregar pruebas unitarias/integración dedicadas cubriendo: acceso concedido con rol personalizado + permiso `postulaciones:revisar_documentos` (OCP), rechazo `403 PERMISO_DENEGADO` cuando se envía solo `roles = COORDINADOR_PROGRAMA` sin el permiso PBAC, rechazo `403` para `MIEMBRO_COMITE`, y parseo de `permissions` en formato arreglo JSON / múltiples claims.

## Capabilities

### New Capabilities
- Ninguna capacidad nueva; se refina la autorización de una capacidad existente de `ms-pos`.

### Modified Capabilities
- `ms-pos/postulaciones`: migra los requisitos de autorización de revisión documental (`aprobar`, `rechazar`) y reapertura excepcional (`reabrir-subsanacion`) de rol quemado `COORDINADOR_PROGRAMA` a permiso atómico PBAC `postulaciones:revisar_documentos`.

## Impact

- **Alcance estricto:** únicamente `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/`, `Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/` y `openspec/`.
- **Cero impacto sobre el Integrante 2:** no se modifica `PoliticasAutorizacionRubricas` ni ninguno de los 8 controllers ni las políticas de `RF-06` a `RF-10` o `RF-39`.
- **Cero cambios de dominio, aplicación o base de datos:** no requiere migraciones ni nuevos puertos DI.
- **Requisito de Keycloak:** el permiso `postulaciones:revisar_documentos` ya existe en `deploy/keycloak/ascenso-realm.json` y en la semilla de `MS-PLT`; al levantar el ecosistema con Keycloak real debe estar asignado al rol/usuario que opere revisión documental.

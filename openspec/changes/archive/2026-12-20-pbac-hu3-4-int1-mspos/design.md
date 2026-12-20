# Design: Migración a PBAC estricto (`postulaciones:revisar_documentos`) en HU 3.4 de MS-POS

## Context

En `MS-POS`, los endpoints de revisión documental (`POST /aprobar`, `POST /rechazar`, `POST /reabrir-subsanacion`) fueron creados durante HU 3.4 reutilizando `PoliticasAutorizacionRubricas.CoordinadorPrograma` (`RequireRole("COORDINADOR_PROGRAMA")`). Mientras tanto, `MS-PRG` (`convocatorias:*`) y `MS-PLT` (`roles:gestionar`, `usuarios:asignar_roles`, `mensajeria:*`, `calendario:*`) ya aplican PBAC estricto sobre el claim `permissions`. Este cambio homogeniza los 3 endpoints de HU 3.4 del Integrante 1 con PBAC estricto sin tocar los módulos del Integrante 2 ni alterar contratos HTTP/OpenAPI.

## Goals / Non-Goals

**Goals:**
- Desacoplar los 3 endpoints de HU 3.4 en `PostulacionesController` de `PoliticasAutorizacionRubricas.CoordinadorPrograma`.
- Validar únicamente el permiso atómico `postulaciones:revisar_documentos` en el claim `permissions` (soportando múltiples claims individuales, arreglo JSON y listas delimitadas por espacio/coma, consistente con `MS-PLT` y `MS-PRG`).
- Emitir `403 Forbidden` con `ProblemDetails` (`codigo = "PERMISO_DENEGADO"`) referenciando `"la revisión documental de postulaciones"` mediante `ManejadorResultadoAutorizacionRubricas`.
- Verificar que un usuario con un rol personalizado nuevo (ej. `ASISTENTE_DOCUMENTAL`) y el permiso `postulaciones:revisar_documentos` pueda operar los 3 endpoints sin modificar código (OCP), mientras un usuario con solo el rol `COORDINADOR_PROGRAMA` sin ese permiso reciba `403 Forbidden`.

**Non-Goals:**
- No migrar políticas de los módulos del Integrante 2 (`Rubricas`, `Comites`, `Asignaciones`, `Evaluaciones`, `Rankings`, `ResultadosConsolidados`, `ListaEspera`, `ConflictosInteres`).
- No modificar `AnulacionElegibilidad` (`RF-04`) ni `ObtenerVerificacionElegibilidad` (fuera del alcance de HU 3.4).
- No modificar `deploy/keycloak/ascenso-realm.json` ni otros microservicios.
- No agregar nuevas dependencias DI ni tocar `Domain`, `Application` ni `Infrastructure`.

## Decisions

### 1. Clase dedicada `PoliticasAutorizacionDocumentosPostulacion`
- **Ubicación:** `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Seguridad/PoliticasAutorizacionDocumentosPostulacion.cs`.
- **Contrato:**
  - `ClaimPermissions = "permissions"`
  - `RevisionDocumentos = "RevisionDocumentosPostulacion"`
  - `PermisoRevisarDocumentos = "postulaciones:revisar_documentos"`
  - Extensión `RequerirPermiso(this AuthorizationPolicyBuilder builder, string permisoRequerido)` que aplica `.RequireAuthenticatedUser().RequireAssertion(ctx => TienePermiso(ctx.User, permisoRequerido))`.
  - Método `TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)`: evalúa `usuario.FindAll(ClaimPermissions)`, soporta valores simples (`"postulaciones:revisar_documentos"`), arreglos JSON (`["postulaciones:revisar_documentos"]`) y listas separadas por coma o espacio, normalizando con `.Trim().ToLowerInvariant()`.
- **Por qué no reutilizar un helper privado dentro de `PostulacionesController`:** mantener la lógica de políticas dentro de `Seguridad/` garantiza cohesión, reutilización futura para otros permisos `postulaciones:*` y testabilidad directa sin acoplamiento al controller.

### 2. Registro limpio en `ManejadorResultadoAutorizacionRubricas`
- **Decisión:** agregar `[PoliticasAutorizacionDocumentosPostulacion.RevisionDocumentos] = "la revisión documental de postulaciones"` en `_recursosPorPolitica` de `ManejadorResultadoAutorizacionRubricas.cs`.
- **Beneficio:** corrige el mensaje erróneo previo (`"...sobre las rúbricas de evaluación"`) y mantiene el contrato uniforme `403 Forbidden` + `codigo = "PERMISO_DENEGADO"` en toda la API de `MS-POS`.

### 3. Reglas de verificación en `MS-POS`
- No se agregan puertos ni handlers nuevos; aun así, se auditan todas las fábricas de `Ascenso.Postulaciones.IntegrationTests` (`PostulacionesWebApplicationFactory`, `EnsambladoApiTests`, `SwaggerApiTests`, `Controllers/`, `Seguridad/`) y se ejecuta la suite completa de integración en `Release` conforme a `.agents/rules/ms-postulaciones-verificacion-y-ci.md`.

## Risks / Trade-offs

- **[Riesgo] Pruebas en vivo contra Keycloak sin el permiso asignado:** al usar PBAC estricto, si un entorno local de Keycloak no asigna `postulaciones:revisar_documentos` al coordinador, `MS-POS` devolverá `403`. Mitigación: el permiso ya existe en `deploy/keycloak/ascenso-realm.json` (línea 347) y en la semilla de `MS-PLT` (`CatalogoRbacSistema.PermisoPostulacionesRevisarDocumentos` asignado a `DIRECCION` y `COORDINADOR_PROGRAMA`).

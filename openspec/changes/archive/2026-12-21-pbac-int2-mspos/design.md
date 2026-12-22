# Design: Migración a PBAC estricto en los 8 módulos de evaluación del Integrante 2 (`ms-postulaciones`)

## Context

`ms-postulaciones` ya cuenta con un precedente probado de PBAC estricto introducido por el PR #92 (`2026-12-20-pbac-hu3-4-int1-mspos`): `PoliticasAutorizacionDocumentosPostulacion` evalúa el claim `permissions` del JWT (claim plano, múltiples claims, arreglo JSON o lista delimitada por coma/espacio, normalizados a minúsculas) con `.RequireAuthenticatedUser()` para priorizar `401 Unauthorized` sobre `403 Forbidden`, y `ManejadorResultadoAutorizacionRubricas` formatea el `403` como `ProblemDetails` con `codigo = "PERMISO_DENEGADO"`.

Los 7 códigos atómicos del bloque de evaluación (`rubricas:gestionar`, `evaluaciones:calificar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`) ya existen tanto en `CatalogoRbacSistema` (`MS-PLT`) como en `ascenso-permissions` dentro de `deploy/keycloak/ascenso-realm.json`. Sin embargo, los 8 controladores públicos del Integrante 2 y 3 handlers de `Application` (`ObtenerConflictosInteresPostulacionQueryHandler`, `ResolverCasoLimiteRankingCommandHandler`, `RegistrarConflictoInteresCommandHandler`) siguen acoplados a nombres literales de rol vía `RequireRole(...)` e `IRolesUsuarioActual`.

Verificación en el repositorio (`git grep -n "IRolesUsuarioActual"`):
- Ningún archivo de producción ni de pruebas del Integrante 1 referencia `IRolesUsuarioActual` ni `RolesUsuarioActualJwt`.
- Los únicos consumidores de `IRolesUsuarioActual` son los 3 handlers del Integrante 2, `RolesUsuarioActualJwt.cs`, `Program.cs`, `InyeccionDependenciasTests.cs`, los 3 tests unitarios de `Application.Tests`, los 3 tests PostgreSQL de `RF10`/`RF39`, `RolesUsuarioActualJwtTests.cs` y 2 líneas de registro manual en `SwaggerApiTests.cs` (líneas 889 y 969).
- Por otro lado, `PoliticasAutorizacionRubricas.RolCoordinadorPrograma` y `PoliticasAutorizacionConsolidacion.RolDireccion` **sí** son referenciadas por archivos protegidos del Integrante 1 (`PostulacionesController.cs`, `PoliticasAutorizacionElegibilidad.cs`, `PostulacionesControllerTests.cs`, `PoliticasAutorizacionDocumentosPostulacionTests.cs`) y por las dos políticas internas en `Program.cs` (`ConsultaAdjudicabilidadInterna`, `RegistroVacanteListaEsperaInterna`).

## Goals / Non-Goals

**Goals:**
- Unificar la evaluación del claim `permissions` en un evaluador compartido (`EvaluadorPermisosPbac`) sin duplicar el método de extensión `RequerirPermiso(this AuthorizationPolicyBuilder, string)` (evitando `CS0121`) ni alterar la firma pública o las pruebas de `PoliticasAutorizacionDocumentosPostulacion`.
- Migrar a PBAC estricto las 18 políticas públicas de los 8 controladores del Integrante 2 (40 endpoints) usando exclusivamente los 7 códigos oficiales del catálogo de evaluación, sin aceptar `evaluaciones:registrar_propia` en `OR`.
- Corregir el `403` en `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` mediante la política dedicada `ConsultaExcepcionEvaluadorUnico` (`comites:gestionar` OR `asignaciones:autorizar_excepcion`), registrada también en `_recursosPorPolitica` de `ManejadorResultadoAutorizacionRubricas`.
- Sustituir `IRolesUsuarioActual` / `RolesUsuarioActualJwt` por el puerto ISP `IPermisosUsuarioActual` (`TienePermiso(string)`) y su adaptador `PermisosUsuarioActualJwt` respaldado por `EvaluadorPermisosPbac`.
- Preservar intactos el contrato `403 ProblemDetails` (`codigo = "PERMISO_DENEGADO"`), `Domain` (C# puro sin modificaciones), `Infrastructure`, las constantes `Rol*` compartidas con el Integrante 1 y las políticas internas de `PostulacionesInternasController` y `ListaEsperaInternaController`.
- Actualizar la suite de pruebas unitarias y de integración (`Application.Tests` e `IntegrationTests`) cubriendo rol personalizado OCP, rechazo `403` para rol legado sin claim `permissions`, prioridad `401` anónimo y bordes de parseo PBAC.

**Non-Goals:**
- No modificar `PostulacionesController.cs`, `PostulacionesInternasController.cs`, `ListaEsperaInternaController.cs` ni `PoliticasAutorizacionElegibilidad.cs`.
- No modificar `Ascenso.Postulaciones.Domain`, `Ascenso.Postulaciones.Infrastructure`, migraciones EF Core ni `packages.lock.json`.
- No modificar `Apps/services/ms-plt/`, `deploy/keycloak/` ni `frontend/`.
- No introducir `evaluaciones:registrar_propia` en ninguna política ni en `Application`.
- No ejecutar `git commit`, `git push` ni `git reset`.

## Decisions

### 1. Evaluador PBAC compartido (`EvaluadorPermisosPbac`) sin colisión `CS0121`
- **Archivo nuevo:** `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Seguridad/EvaluadorPermisosPbac.cs` (namespace `Ascenso.Postulaciones.Api.Seguridad`).
- **Responsabilidad (SRP + DRY):** centralizar el parseo del claim `permissions` y la evaluación booleana/compuesta de permisos para que tanto las políticas de ASP.NET Core como `PermisosUsuarioActualJwt` y `PoliticasAutorizacionDocumentosPostulacion` compartan exactamente una fuente de verdad.
- **API pública:**
  - `public const string ClaimPermissions = "permissions";`
  - `public static bool TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)`: valida argumentos, normaliza `permisoRequerido.Trim().ToLowerInvariant()`, recorre `usuario.FindAll(ClaimPermissions)` y usa `ExtraerValores(string?)` (arreglo JSON con `JsonSerializer.Deserialize<string[]>` y respaldo por delimitadores `,` / espacio, idéntico a PR #92).
  - `public static bool TieneAlgunoDePermisos(ClaimsPrincipal usuario, params string[] permisosRequeridos)`: valida `usuario` no nulo, `permisosRequeridos` no nulo/vacío y cada elemento no nulo/en blanco; retorna `true` si alguno coincide con `TienePermiso`.
  - `public static AuthorizationPolicyBuilder RequerirAlgunoDePermisos(this AuthorizationPolicyBuilder builder, params string[] permisosRequeridos)`: valida argumentos y aplica `.RequireAuthenticatedUser().RequireAssertion(contexto => TieneAlgunoDePermisos(contexto.User, permisosRequeridos))`.
- **Prevención explícita de `CS0121` y compatibilidad con Integrante 1:**
  - `EvaluadorPermisosPbac` **NO** define ningún método de extensión `RequerirPermiso(this AuthorizationPolicyBuilder, string)`.
  - `PoliticasAutorizacionDocumentosPostulacion` conserva exactamente su firma pública (`ClaimPermissions`, `RevisionDocumentos`, `PermisoRevisarDocumentos`, `RequerirPermiso(this AuthorizationPolicyBuilder, string)` y `TienePermiso(ClaimsPrincipal, string)`), delegando únicamente el cuerpo de `TienePermiso` a `EvaluadorPermisosPbac.TienePermiso(usuario, permisoRequerido)` para eliminar duplicación sin romper ni una línea de `PoliticasAutorizacionDocumentosPostulacionTests.cs`.
  - En `Program.cs`, las políticas de 1 permiso llaman a `policy.RequerirPermiso(...)` (sin ambigüedad) y las políticas `OR` de 2 permisos llaman a `policy.RequerirAlgunoDePermisos(...)`.

### 2. Matriz exacta de constantes de permisos, políticas y `_recursosPorPolitica`
Todas las constantes de permisos viven junto a las constantes de política en `Api/Seguridad/` (manteniendo las constantes `Rol*` existentes para compatibilidad con Integrante 1 y políticas internas):

| Controlador | Endpoints | Política (`[Authorize(Policy = ...)]`) | Permiso(s) PBAC | Recurso en `ManejadorResultadoAutorizacionRubricas` |
|---|---|---|---|---|
| `RubricasController` | `POST /`, `POST/PUT/DELETE .../criterios`, `POST .../publicar`, `POST .../clonar` (6) | `PoliticasAutorizacionRubricas.CoordinadorPrograma` | `rubricas:gestionar` | `"las rúbricas de evaluación"` |
| `RubricasController` | `GET /api/v1/rubricas/{id}` (1) | `PoliticasAutorizacionRubricas.LecturaRubrica` | `rubricas:gestionar` OR `evaluaciones:calificar` | `"las rúbricas de evaluación"` |
| `ComitesEvaluadoresController` | 5 endpoints del controlador | `PoliticasAutorizacionComites.GestionComitesEvaluadores` | `comites:gestionar` | `"los comités evaluadores"` |
| `AsignacionesEvaluacionController` | `POST /`, `GET /postulaciones/{id}`, `GET /comites/{id}/carga` (3) | `PoliticasAutorizacionAsignaciones.GestionAsignacionesEvaluacion` | `comites:gestionar` | `"las asignaciones de evaluación"` |
| `AsignacionesEvaluacionController` | `GET /mis-asignaciones` (1) | `PoliticasAutorizacionAsignaciones.ConsultaMisAsignaciones` | `evaluaciones:calificar` | `"las asignaciones de evaluación"` |
| `AsignacionesEvaluacionController` | `POST /postulaciones/{id}/excepcion-evaluador-unico` (1) | `PoliticasAutorizacionAsignaciones.AutorizacionExcepcionEvaluadorUnico` | `asignaciones:autorizar_excepcion` | `"las asignaciones de evaluación"` |
| `AsignacionesEvaluacionController` | `GET /postulaciones/{id}/excepcion-evaluador-unico` (1) | `PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico` *(nueva)* | `comites:gestionar` OR `asignaciones:autorizar_excepcion` | `"las asignaciones de evaluación"` *(nueva entrada)* |
| `EvaluacionesController` | `PUT .../borrador`, `POST .../enviar`, `GET /asignaciones/{id}`, `GET /mis-evaluaciones`, `GET /postulaciones/{id}/coevaluadores` (5) | `PoliticasAutorizacionEvaluaciones.GestionMisEvaluaciones` | `evaluaciones:calificar` | `"las evaluaciones de postulaciones"` |
| `EvaluacionesController` | `GET /postulaciones/{id}` (1) | `PoliticasAutorizacionEvaluaciones.SupervisionEvaluaciones` | `comites:gestionar` | `"las evaluaciones de postulaciones"` |
| `ResultadosConsolidadosController` | `POST /postulaciones/{id}`, `POST .../discrepancia/revisar` (2) | `PoliticasAutorizacionConsolidacion.GestionConsolidacion` | `evaluaciones:consolidar` | `"los resultados consolidados y alertas de discrepancia"` |
| `ResultadosConsolidadosController` | `GET /postulaciones/{id}`, `GET /convocatorias/{id}` (2) | `PoliticasAutorizacionConsolidacion.ConsultaConsolidacion` | `evaluaciones:leer_resultados` | `"los resultados consolidados y alertas de discrepancia"` |
| `RankingsController` | `GET /convocatorias/{id}` (1) | `PoliticasAutorizacionConsolidacion.ConsultaConsolidacion` | `evaluaciones:leer_resultados` | `"los resultados consolidados y alertas de discrepancia"` |
| `RankingsController` | `POST /convocatorias/{id}/confirmar` (1) | `PoliticasAutorizacionConsolidacion.GestionConsolidacion` | `evaluaciones:consolidar` | `"los resultados consolidados y alertas de discrepancia"` |
| `RankingsController` | `POST /convocatorias/{id}/casos-limite/resolver` (1) | `PoliticasAutorizacionConsolidacion.ResolucionCasosLimiteRanking` | `evaluaciones:consolidar` OR `evaluaciones:calificar` | `"los resultados consolidados y alertas de discrepancia"` |
| `ListaEsperaController` | `GET /convocatorias/{id}`, `GET /convocatorias/{id}/siguiente` (2) | `PoliticasAutorizacionListaEspera.ConsultaListaEspera` | `evaluaciones:leer_resultados` | `"la lista de espera de postulaciones"` |
| `ListaEsperaController` | `POST .../vacantes-liberadas`, `POST .../entradas/{id}/promover`, `POST .../promover-siguiente` (3) | `PoliticasAutorizacionListaEspera.GestionListaEspera` | `evaluaciones:consolidar` | `"la lista de espera de postulaciones"` |
| `ConflictosInteresController` | `POST /postulaciones/{id}/conflictos-interes` (1) | `PoliticasAutorizacionConflictosInteres.RegistroConflictoInteres` | `evaluaciones:calificar` OR `comites:gestionar` | `"los conflictos de interés"` |
| `ConflictosInteresController` | `GET /postulaciones/{id}/conflictos-interes` (1) | `PoliticasAutorizacionConflictosInteres.ConsultaConflictosInteresPostulacion` | `evaluaciones:calificar` OR `conflictos_interes:gestionar` | `"los conflictos de interés"` |
| `ConflictosInteresController` | `GET /conflictos-interes` (1) | `PoliticasAutorizacionConflictosInteres.ListadoAlertasConflictosInteres` | `conflictos_interes:gestionar` | `"los conflictos de interés"` |
| `ConflictosInteresController` | `POST .../delegacion` (1) | `PoliticasAutorizacionConflictosInteres.GestionDelegacionConflictoInteres` | `conflictos_interes:gestionar` | `"los conflictos de interés"` |

**Preservación explícita de constantes y políticas existentes:**
- No eliminar `RolCoordinadorPrograma`, `RolMiembroComite` ni `RolDireccion` de `PoliticasAutorizacionRubricas`, `PoliticasAutorizacionConsolidacion`, `PoliticasAutorizacionListaEspera`, `PoliticasAutorizacionComites`, `PoliticasAutorizacionAsignaciones`, `PoliticasAutorizacionEvaluaciones` ni `PoliticasAutorizacionConflictosInteres` (garantiza cero roturas en Integrante 1 y políticas internas).
- En `Program.cs`, dejar intactas las políticas `ConsultaAdjudicabilidadInterna`, `RegistroVacanteListaEsperaInterna`, `AnulacionElegibilidad` y `RevisionDocumentos`.

### 3. Puerto `IPermisosUsuarioActual` y adaptador `PermisosUsuarioActualJwt` (Clean Architecture / DIP / ISP)
- **Justificación de puerto (Regla de los dos adaptadores):** existen dos implementaciones reales: `PermisosUsuarioActualJwt` en `Api/Seguridad/` (borde externo JWT/HTTP) y dobles de prueba (`Substitute.For<IPermisosUsuarioActual>()` y fakes fijos en pruebas PostgreSQL).
- **Nuevo puerto:** `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Application/Interfaces/IPermisosUsuarioActual.cs`:
  ```csharp
  namespace Ascenso.Postulaciones.Application.Interfaces;

  public interface IPermisosUsuarioActual
  {
      bool TienePermiso(string permiso);
  }
  ```
- **Eliminación limpia (YAGNI):** eliminar `IRolesUsuarioActual.cs` y `RolesUsuarioActualJwt.cs` una vez migrados los 3 handlers, `Program.cs` y las pruebas, ya que ningún otro módulo del repositorio los utiliza.
- **Nuevo adaptador:** `Apps/services/ms-postulaciones/Ascenso.Postulaciones.Api/Seguridad/PermisosUsuarioActualJwt.cs`:
  - Inyecta `IHttpContextAccessor` (valida no nulo en constructor).
  - En `TienePermiso(string permiso)`: lanza `ArgumentException` si `string.IsNullOrWhiteSpace(permiso)`; si `_httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated != true`, retorna `false` (*fail-closed*); en caso contrario delega a `EvaluadorPermisosPbac.TienePermiso(usuario, permiso)`.
  - En `Program.cs`: reemplazar `builder.Services.AddScoped<IRolesUsuarioActual, RolesUsuarioActualJwt>();` por `builder.Services.AddScoped<IPermisosUsuarioActual, PermisosUsuarioActualJwt>();`.
- **Migración exacta de los 3 handlers (Humble Objects en `Application`, cero cambios en `Domain`):**
  1. `ObtenerConflictosInteresPostulacionQueryHandler`:
     - Constante pública: `public const string PermisoConflictosInteresGestionar = "conflictos_interes:gestionar";`
     - `var puedeVerTodos = _permisosUsuarioActual.TienePermiso(PermisoConflictosInteresGestionar);`
  2. `ResolverCasoLimiteRankingCommandHandler`:
     - Constante pública: `public const string PermisoEvaluacionesConsolidar = "evaluaciones:consolidar";`
     - Si `!_permisosUsuarioActual.TienePermiso(PermisoEvaluacionesConsolidar)`, consulta `_consultaJefaturaComiteRepository.EsJefaturaActivaEnConvocatoriaAsync(...)` y lanza `PermisoDenegadoResolucionCasoLimiteException` si es `false`. Mantiene intacto `_verificadorConflictoInteres.TieneConflictoEnPostulacionesAsync(...)` (`RN-POS-06`).
  3. `RegistrarConflictoInteresCommandHandler`:
     - Constantes públicas: `public const string PermisoEvaluacionesCalificar = "evaluaciones:calificar";` y `public const string PermisoComitesGestionar = "comites:gestionar";`
     - Evalúa `var puedeDeclararComoEvaluador = _permisosUsuarioActual.TienePermiso(PermisoEvaluacionesCalificar);` y `var puedeDeclararComoCoordinador = _permisosUsuarioActual.TienePermiso(PermisoComitesGestionar);` y los pasa a `ServicioRegistroConflictoInteres.ResolverRolDeclarante(puedeDeclararComoEvaluador, puedeDeclararComoCoordinador, command.RolDeclaranteSolicitado)`. No modifica `ServicioRegistroConflictoInteres` ni el enum `RolConflicto`, y preserva el `403` para `DIRECCION` (que no tiene ninguno de esos dos permisos).

### 4. Auditoría de fábricas de pruebas y estrategia de testing (regla `ms-postulaciones-verificacion-y-ci.md`)
- **`PostulacionesWebApplicationFactory` y `EnsambladoApiTests`:** `Program.cs` registra `IPermisosUsuarioActual` de manera incondicional (fuera de `if (!string.IsNullOrWhiteSpace(cadenaConexionPostulaciones))`), por lo que el contenedor DI construye todos los handlers en CI sin cadena de conexión. Además, `PostulacionesWebApplicationFactory` ya expone `HeaderPermiso = "X-Test-Permission"` y `CrearClienteConClaims(..., roles: ..., permisos: ...)`, por lo que **no** necesita cambios estructurales.
- **`SwaggerApiTests.cs`:** sus 2 registros explícitos `servicios.AddSingleton(Substitute.For<IRolesUsuarioActual>());` (líneas 889 y 969) deben reemplazarse por `Substitute.For<IPermisosUsuarioActual>()`; el resto de métodos de `SwaggerApiTests` y las fábricas de `Controllers/` (`BorradoresPostulacionControllerTests`, `ConvocatoriasControllerTests`, `PostulacionesControllerTests`, `PostulacionesInternasControllerTests`, `PostulantesControllerTests`) se auditarán y verificarán con la suite completa en `Release`.
- **Reemplazo de `RolesUsuarioActualJwtTests.cs` → `PermisosUsuarioActualJwtTests.cs` + `EvaluadorPermisosPbacTests.cs`:** cubrir constructor nulo, permiso nulo/vacío, sin `HttpContext`, usuario no autenticado, claim plano, múltiples claims, arreglo JSON, listas delimitadas por coma/espacio, normalización de mayúsculas/espacios, `TieneAlgunoDePermisos` y rechazo de rol legado sin `permissions`.
- **Pruebas HTTP de los 8 controladores (`RF06`–`RF10`, `RF39`):** migrar los clientes de prueba a `CrearClienteConClaims(..., permisos: [...])` y verificar explícitamente por módulo:
  1. Acceso autorizado con **rol personalizado OCP** (ej. `"GESTOR_EVALUACION_CUSTOM"`) portando el permiso PBAC requerido.
  2. Rechazo `403 Forbidden` con `codigo = "PERMISO_DENEGADO"` cuando el token trae únicamente roles legados (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `DIRECCION`) sin el claim `permissions`, o cuando porta `evaluaciones:registrar_propia` en lugar de `evaluaciones:calificar`.
  3. Prioridad `401 Unauthorized` ante peticiones anónimas sin token.
  4. Caso específico de `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico` devolviendo `200 OK` al seguir `Location` con solo `asignaciones:autorizar_excepcion`.

## Risks / Trade-offs

- **Cambio semántico deliberado para `DIRECCION` en `consolidacion` y `lista-espera`:** En el esquema anterior por rol, `DIRECCION` tenía `403` en escrituras de consolidación, confirmación y lista de espera; en el catálogo oficial de `MS-PLT` (`CatalogoRbacSistema`) y Keycloak, `DIRECCION` porta `evaluaciones:consolidar`. Al migrar a PBAC estricto, la capacidad queda gobernada exclusivamente por el permiso `evaluaciones:consolidar` vs. `evaluaciones:leer_resultados` (sin hardcodear excepciones por nombre de rol). Las specs delta de `consolidacion` y `lista-espera` reflejan explícitamente esta separación.
- **Tokens emitidos sin scope `ascenso-permissions`:** Cualquier cliente o entorno que envíe JWT solo con `roles` sin el claim `permissions` recibirá `403 PERMISO_DENEGADO` en los 8 controladores migrados. Mitigación: los 7 permisos ya están publicados en `deploy/keycloak/ascenso-realm.json` y `MS-PLT`; el comportamiento *fail-closed* es intencional por diseño PBAC estricto.
- **Cero deuda residual en `IRolesUsuarioActual`:** Al eliminar `IRolesUsuarioActual` en lugar de dejarlo obsoleto, evitamos código muerto y garantizamos que ningún handler nuevo vuelva a acoplarse a nombres literales de rol.

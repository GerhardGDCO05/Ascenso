# Tasks: Migración a PBAC estricto en los 8 módulos de evaluación del Integrante 2 (`ms-postulaciones`)

> **Guardrails de alcance (CRÍTICOS):**
> - Todas las rutas de código y pruebas son relativas a `Apps/services/ms-postulaciones/` salvo indicación explícita.
> - **PROHIBIDO** modificar `Ascenso.Postulaciones.Api/Controllers/v1/PostulacionesController.cs`, `Ascenso.Postulaciones.Api/Controllers/Internal/v1/PostulacionesInternasController.cs`, `Ascenso.Postulaciones.Api/Controllers/Internal/v1/ListaEsperaInternaController.cs`, `Ascenso.Postulaciones.Api/Seguridad/PoliticasAutorizacionElegibilidad.cs`, `Ascenso.Postulaciones.Domain/`, `Ascenso.Postulaciones.Infrastructure/`, migraciones EF Core, `packages.lock.json`, `Apps/services/ms-plt/`, `deploy/keycloak/` o `frontend/`.
> - **PROHIBIDO** aceptar `evaluaciones:registrar_propia` en `OR` en cualquier política o handler.
> - **PROHIBIDO** eliminar las constantes `Rol*` de `PoliticasAutorizacionRubricas` ni de `PoliticasAutorizacionConsolidacion`/`PoliticasAutorizacionListaEspera` (referenciadas por Integrante 1 y políticas internas).
> - **PROHIBIDO** ejecutar `git commit`, `git push` o `git reset`.
> - Usar siempre relojes deterministas (`FakeTimeProvider`) y literales fijos en pruebas; aplicar formato (`dotnet format --include`) solo sobre los archivos creados/modificados.

---

## 1. Evaluador PBAC Compartido y Puerto `IPermisosUsuarioActual` (`Application` y `Api/Seguridad`)

- [x] 1.1 Crear `Ascenso.Postulaciones.Api/Seguridad/EvaluadorPermisosPbac.cs` con `ClaimPermissions = "permissions"`, `TienePermiso(ClaimsPrincipal, string)`, `TieneAlgunoDePermisos(ClaimsPrincipal, params string[])` y la extensión `RequerirAlgunoDePermisos(this AuthorizationPolicyBuilder, params string[])` con `.RequireAuthenticatedUser()`, reutilizando exactamente el parser de claims `permissions` de PR #92 (plano, múltiples claims, arreglo JSON y listas delimitadas por coma/espacio, normalizados a minúsculas) y **sin** definir `RequerirPermiso(this AuthorizationPolicyBuilder, string)` para evitar colisión `CS0121`.
- [x] 1.2 Actualizar `Ascenso.Postulaciones.Api/Seguridad/PoliticasAutorizacionDocumentosPostulacion.cs` para delegar internamente `TienePermiso(...)` a `EvaluadorPermisosPbac.TienePermiso(...)`, preservando intactas todas sus constantes, firmas públicas (`RequerirPermiso`, `TienePermiso`) y pruebas existentes en `PoliticasAutorizacionDocumentosPostulacionTests.cs`.
- [x] 1.3 Crear el puerto ISP `Ascenso.Postulaciones.Application/Interfaces/IPermisosUsuarioActual.cs` (`bool TienePermiso(string permiso);`) y el adaptador `Ascenso.Postulaciones.Api/Seguridad/PermisosUsuarioActualJwt.cs` (inyección de `IHttpContextAccessor`, validación de argumento, comportamiento *fail-closed* si no está autenticado y delegación a `EvaluadorPermisosPbac.TienePermiso`).
- [x] 1.4 Migrar los 3 handlers de `Application` de `IRolesUsuarioActual` a `IPermisosUsuarioActual` sin modificar `Domain`:
  - `Ascenso.Postulaciones.Application/ConflictosInteres/Consultas/ObtenerConflictosInteresPostulacion/ObtenerConflictosInteresPostulacionQueryHandler.cs` (`puedeVerTodos = _permisosUsuarioActual.TienePermiso("conflictos_interes:gestionar")`).
  - `Ascenso.Postulaciones.Application/Consolidacion/Comandos/ResolverCasoLimiteRanking/ResolverCasoLimiteRankingCommandHandler.cs` (si `!_permisosUsuarioActual.TienePermiso("evaluaciones:consolidar")`, exigir `EsJefaturaActivaEnConvocatoriaAsync(...)`, manteniendo `RN-POS-06` e `IVerificadorConflictoInteresDecisor`).
  - `Ascenso.Postulaciones.Application/ConflictosInteres/Comandos/RegistrarConflictoInteres/RegistrarConflictoInteresCommandHandler.cs` (`puedeDeclararComoEvaluador = TienePermiso("evaluaciones:calificar")`, `puedeDeclararComoCoordinador = TienePermiso("comites:gestionar")`, preservando `ServicioRegistroConflictoInteres.ResolverRolDeclarante`, `RolConflicto` y el `403` para `DIRECCION`).
- [x] 1.5 Eliminar los archivos obsoletos `Ascenso.Postulaciones.Application/Interfaces/IRolesUsuarioActual.cs` y `Ascenso.Postulaciones.Api/Seguridad/RolesUsuarioActualJwt.cs` (verificado que no son usados por ningún módulo del Integrante 1).

---

## 2. Políticas PBAC de los 8 Controladores, `ManejadorResultadoAutorizacionRubricas` y `Program.cs` (`Api`)

- [x] 2.1 Declarar las constantes de permisos oficiales en las 7 clases de políticas de `Ascenso.Postulaciones.Api/Seguridad/` (preservando las constantes `Rol*` existentes y los nombres de política actuales):
  - `PoliticasAutorizacionRubricas.cs`: `PermisoGestionarRubricas = "rubricas:gestionar"`, `PermisoCalificarEvaluaciones = "evaluaciones:calificar"`.
  - `PoliticasAutorizacionComites.cs`: `PermisoGestionarComites = "comites:gestionar"`.
  - `PoliticasAutorizacionAsignaciones.cs`: agregar `ConsultaExcepcionEvaluadorUnico = "ConsultaExcepcionEvaluadorUnico"` y constantes `PermisoGestionarComites = "comites:gestionar"`, `PermisoCalificarEvaluaciones = "evaluaciones:calificar"`, `PermisoAutorizarExcepcion = "asignaciones:autorizar_excepcion"`.
  - `PoliticasAutorizacionEvaluaciones.cs`: `PermisoCalificarEvaluaciones = "evaluaciones:calificar"`, `PermisoGestionarComites = "comites:gestionar"`.
  - `PoliticasAutorizacionConsolidacion.cs`: `PermisoLeerResultados = "evaluaciones:leer_resultados"`, `PermisoConsolidarEvaluaciones = "evaluaciones:consolidar"`, `PermisoCalificarEvaluaciones = "evaluaciones:calificar"` (conservando `Rol*`, `ScopeLecturaInterna` y `PermisoLecturaInterna`).
  - `PoliticasAutorizacionListaEspera.cs`: `PermisoLeerResultados = "evaluaciones:leer_resultados"`, `PermisoConsolidarEvaluaciones = "evaluaciones:consolidar"` (conservando `Rol*`, `ScopeEscrituraInterna` y `PermisoEscrituraInterna`).
  - `PoliticasAutorizacionConflictosInteres.cs`: `PermisoCalificarEvaluaciones = "evaluaciones:calificar"`, `PermisoGestionarComites = "comites:gestionar"`, `PermisoGestionarConflictosInteres = "conflictos_interes:gestionar"`.
- [x] 2.2 En `Ascenso.Postulaciones.Api/Controllers/v1/AsignacionesEvaluacionController.cs`, actualizar `[Authorize(Policy = ...)]` únicamente en `ObtenerExcepcionEvaluadorUnico` (`GET postulaciones/{postulacionId:guid}/excepcion-evaluador-unico`) a `PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico` (verificando que los otros 7 controladores conservan intactos sus atributos `[Authorize(Policy = ...)]`).
- [x] 2.3 En `Ascenso.Postulaciones.Api/Seguridad/ManejadorResultadoAutorizacionRubricas.cs`, conservar todas las entradas de `_recursosPorPolitica` y registrar `[PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico] = "las asignaciones de evaluación"`.
- [x] 2.4 En `Ascenso.Postulaciones.Api/Program.cs`:
  - Reemplazar `builder.Services.AddScoped<IRolesUsuarioActual, RolesUsuarioActualJwt>();` por `builder.Services.AddScoped<IPermisosUsuarioActual, PermisosUsuarioActualJwt>();`.
  - Migrar a PBAC estricto (`.RequerirPermiso(...)` y `.RequerirAlgunoDePermisos(...)`) exactamente las 18 políticas públicas de los 8 controladores del Integrante 2 según el mapa de `design.md` (sin aceptar `evaluaciones:registrar_propia`), dejando **intactas** `ConsultaAdjudicabilidadInterna`, `RegistroVacanteListaEsperaInterna`, `AnulacionElegibilidad` y `RevisionDocumentos`.

---

## 3. Pruebas Unitarias de `Application.Tests` y Pruebas Unitarias de Seguridad PBAC

- [x] 3.1 Actualizar `tests/Ascenso.Postulaciones.Application.Tests/Configuracion/InyeccionDependenciasTests.cs` sustituyendo `Substitute.For<IRolesUsuarioActual>()` por `Substitute.For<IPermisosUsuarioActual>()`.
- [x] 3.2 Actualizar las pruebas unitarias de los 3 handlers en `tests/Ascenso.Postulaciones.Application.Tests/`:
  - `RF10_CasosLimiteYListaEspera/ResolverCasoLimiteRankingCommandHandlerTests.cs`: migrar de `IRolesUsuarioActual` a `IPermisosUsuarioActual` (`evaluaciones:consolidar` resuelve directo sin consultar jefatura; sin `evaluaciones:consolidar` exige `EsJefaturaActivaEnConvocatoriaAsync(...)`; preserva `RN-POS-06`).
  - `RF39_ConflictosInteres/ConsultasConflictosInteresQueryHandlerTests.cs`: migrar a `IPermisosUsuarioActual` (`conflictos_interes:gestionar` ve todos; sin él ve únicamente los propios).
  - `RF39_ConflictosInteres/RegistrarConflictoInteresCommandHandlerTests.cs`: migrar a `IPermisosUsuarioActual` (`evaluaciones:calificar` → `Evaluador`, `comites:gestionar` → `Coordinador`, ambos → desambiguación obligatoria `ROL_DECLARANTE_REQUERIDO` o selección válida, solo `conflictos_interes:gestionar` o sin permisos → `ROL_DECLARANTE_NO_AUTORIZADO`).
- [x] 3.3 Crear `tests/Ascenso.Postulaciones.IntegrationTests/Seguridad/EvaluadorPermisosPbacTests.cs` verificando `TienePermiso`, `TieneAlgunoDePermisos` y `RequerirAlgunoDePermisos` (claim plano, múltiples claims, arreglo JSON, listas delimitadas por `,`/espacio, mayúsculas/espacios, entradas vacías/malformadas, rechazo de rol legado sin `permissions`, rechazo de `evaluaciones:registrar_propia` frente a `evaluaciones:calificar`, y prioridad de usuario autenticado).
- [x] 3.4 Reemplazar `tests/Ascenso.Postulaciones.IntegrationTests/RF39_ConflictosInteres/RolesUsuarioActualJwtTests.cs` por `tests/Ascenso.Postulaciones.IntegrationTests/RF39_ConflictosInteres/PermisosUsuarioActualJwtTests.cs` (constructor nulo, permiso nulo/vacío, sin `HttpContext`, usuario no autenticado *fail-closed*, claim plano/múltiple/JSON/delimitado, rechazo con solo `roles`).

---

## 4. Pruebas de Integración (`IntegrationTests`) y Auditoría de Fábricas DI

- [x] 4.1 Auditar **todas** las fábricas de `tests/Ascenso.Postulaciones.IntegrationTests/` (`PostulacionesWebApplicationFactory.cs`, `EnsambladoApiTests.cs`, `Controllers/SwaggerApiTests.cs`, `Controllers/*ControllerTests.cs`, `Seguridad/*`) y actualizar las 2 líneas de `tests/Ascenso.Postulaciones.IntegrationTests/Controllers/SwaggerApiTests.cs` (líneas 889 y 969) reemplazando `Substitute.For<IRolesUsuarioActual>()` por `Substitute.For<IPermisosUsuarioActual>()`.
- [x] 4.2 Actualizar los dobles locales en las 3 suites PostgreSQL que instancian directamente los handlers migrados:
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF10_CasosLimiteYListaEspera/CasosLimitePostgreSqlTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF10_CasosLimiteYListaEspera/ListaEsperaPostgreSqlTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF39_ConflictosInteres/ConflictoInteresPostgreSqlTests.cs`
- [x] 4.3 Migrar a PBAC estricto (reutilizando `PostulacionesWebApplicationFactory.CrearClienteConClaims` / `X-Test-Permission`) las pruebas HTTP de los 8 controladores del Integrante 2, asegurando en cada archivo cobertura de: (a) acceso permitido con rol personalizado OCP que porte el permiso, (b) rechazo `403 PERMISO_DENEGADO` cuando un rol legado NO porta el claim `permissions` (y rechazo de `evaluaciones:registrar_propia` donde aplique), y (c) prioridad `401 Unauthorized` para anónimos:
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF07_Rubricas/RubricasApiIntegrationTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF06_Comites/ComitesApiIntegrationTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF06_Comites/AsignacionesApiIntegrationTests.cs` (incluyendo escenario de `POST .../excepcion-evaluador-unico` seguido de `GET` en el `Location` con solo `asignaciones:autorizar_excepcion` devolviendo `200 OK`)
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF08_Evaluaciones/EvaluacionesApiIntegrationTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF09_Consolidacion/ResultadosConsolidadosApiIntegrationTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF09_Consolidacion/RankingsApiIntegrationTests.cs` (manteniendo intactas las pruebas de `PostulacionesInternasController`)
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF10_CasosLimiteYListaEspera/CasosLimiteApiIntegrationTests.cs`
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF10_CasosLimiteYListaEspera/ListaEsperaApiIntegrationTests.cs` (manteniendo intactas las pruebas de `ListaEsperaInternaController`)
  - `tests/Ascenso.Postulaciones.IntegrationTests/RF39_ConflictosInteres/ConflictosInteresApiIntegrationTests.cs`

---

## 5. Compuerta Obligatoria de Validación y CI (`ms-postulaciones` + OpenSpec)

- [x] 5.1 Verificar aislamiento del diff (`git status` / `git diff --name-only`): confirmar que no se modificó ningún archivo prohibido (`PostulacionesController.cs`, `PostulacionesInternasController.cs`, `ListaEsperaInternaController.cs`, `PoliticasAutorizacionElegibilidad.cs`, `Domain/`, `Infrastructure/`, `packages.lock.json`, `ms-plt/`, `deploy/keycloak/`, `frontend/`).
- [x] 5.2 Ejecutar la compuerta obligatoria completa de CI y OpenSpec con 0 errores y 0 advertencias:
  - `dotnet restore Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --locked-mode`
  - `dotnet build Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln -c Release --no-restore --warnaserror`
  - `dotnet format Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --verify-no-changes --no-restore --include <rutas modificadas>`
  - `dotnet test Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln -c Release --no-build`
  - `openspec validate --all`

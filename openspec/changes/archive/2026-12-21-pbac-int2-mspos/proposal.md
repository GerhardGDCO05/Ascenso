# Proposal: Migración a PBAC estricto en los 8 módulos de evaluación del Integrante 2 (`ms-postulaciones`)

## Why

Los 8 controladores públicos de evaluación del Integrante 2 en `ms-postulaciones` (`Rubricas`, `ComitesEvaluadores`, `AsignacionesEvaluacion`, `Evaluaciones`, `ResultadosConsolidados`, `Rankings`, `ListaEspera` y `ConflictosInteres`) y 3 manejadores de `Application` continúan autorizando y bifurcando lógica mediante nombres literales de roles (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `DIRECCION`) y el puerto `IRolesUsuarioActual`. Esto incumple el Principio Abierto/Cerrado (OCP) de `HU 37.1` y el estándar oficial de `docs/est_ndar_de_permisos_y_realm.md` (ya adoptado en `ms-programas`, `ms-plt` y en HU 3.4 de `ms-postulaciones` vía PR #92), además de provocar un `403 Forbidden` cuando un usuario con capacidad de autorizar la excepción de evaluador único (`DIRECCION`) sigue la cabecera `Location` de su propio `201 Created` en `GET /api/v1/asignaciones-evaluacion/postulaciones/{postulacionId}/excepcion-evaluador-unico`.

## What Changes

- **Evaluador PBAC compartido sin colisiones ni roturas:**
  - Extraer en `Ascenso.Postulaciones.Api/Seguridad/` un evaluador compartido (`EvaluadorPermisosPbac`) que reutilice el mismo parseo del claim `permissions` introducido en `PoliticasAutorizacionDocumentosPostulacion` (claim plano, múltiples claims, arreglo JSON y listas delimitadas por coma o espacio, normalizados a minúsculas) junto con `.RequireAuthenticatedUser()` (prioridad `401` sobre `403`).
  - Exponer `TienePermiso(...)`, `TieneAlgunoDePermisos(...)` y `RequerirAlgunoDePermisos(...)` sin duplicar la extensión `RequerirPermiso(this AuthorizationPolicyBuilder, string)` en el mismo namespace ni alterar la firma pública o las pruebas de `PoliticasAutorizacionDocumentosPostulacion`.
- **Migración a PBAC estricto de los 8 controladores públicos (40 endpoints) usando exclusivamente los 7 códigos oficiales del bloque de evaluación:**
  - `rubricas:gestionar`, `evaluaciones:calificar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar` (sin aceptar `evaluaciones:registrar_propia` en `OR`).
  - **`RubricasController` (7 endpoints):** 6 endpoints de escritura → `rubricas:gestionar`; `GET /api/v1/rubricas/{id}` (`LecturaRubrica`) → `rubricas:gestionar` OR `evaluaciones:calificar`.
  - **`ComitesEvaluadoresController` (5 endpoints):** `GestionComitesEvaluadores` → `comites:gestionar`.
  - **`AsignacionesEvaluacionController` (6 endpoints):** `POST /`, `GET /postulaciones/{postulacionId}`, `GET /comites/{comiteId}/carga` (`GestionAsignacionesEvaluacion`) → `comites:gestionar`; `GET /mis-asignaciones` (`ConsultaMisAsignaciones`) → `evaluaciones:calificar`; `POST /postulaciones/{postulacionId}/excepcion-evaluador-unico` (`AutorizacionExcepcionEvaluadorUnico`) → `asignaciones:autorizar_excepcion`; `GET /postulaciones/{postulacionId}/excepcion-evaluador-unico` (nueva política `ConsultaExcepcionEvaluadorUnico`) → `comites:gestionar` OR `asignaciones:autorizar_excepcion` (corrige el `403` al seguir `Location`).
  - **`EvaluacionesController` (6 endpoints):** 5 endpoints del evaluador (`GestionMisEvaluaciones`) → `evaluaciones:calificar`; `GET /postulaciones/{postulacionId}` (`SupervisionEvaluaciones`) → `comites:gestionar`.
  - **`ResultadosConsolidadosController` (4 endpoints):** 2 endpoints de escritura (`GestionConsolidacion`) → `evaluaciones:consolidar`; 2 endpoints de lectura (`ConsultaConsolidacion`) → `evaluaciones:leer_resultados`.
  - **`RankingsController` (3 endpoints):** `GET /convocatorias/{convocatoriaId}` (`ConsultaConsolidacion`) → `evaluaciones:leer_resultados`; `POST /convocatorias/{convocatoriaId}/confirmar` (`GestionConsolidacion`) → `evaluaciones:consolidar`; `POST /convocatorias/{convocatoriaId}/casos-limite/resolver` (`ResolucionCasosLimiteRanking`) → `evaluaciones:consolidar` OR `evaluaciones:calificar`.
  - **`ListaEsperaController` (5 endpoints):** 2 endpoints de lectura (`ConsultaListaEspera`) → `evaluaciones:leer_resultados`; 3 endpoints de escritura (`GestionListaEspera`) → `evaluaciones:consolidar`.
  - **`ConflictosInteresController` (4 endpoints):** `POST /postulaciones/{postulacionId}/conflictos-interes` (`RegistroConflictoInteres`) → `evaluaciones:calificar` OR `comites:gestionar`; `GET /postulaciones/{postulacionId}/conflictos-interes` (`ConsultaConflictosInteresPostulacion`) → `evaluaciones:calificar` OR `conflictos_interes:gestionar`; `GET /conflictos-interes` (`ListadoAlertasConflictosInteres`) y `POST .../delegacion` (`GestionDelegacionConflictoInteres`) → `conflictos_interes:gestionar`.
- **Preservación del contrato `403 PERMISO_DENEGADO` y compatibilidad con Integrante 1:**
  - Conservar todas las entradas vigentes de `_recursosPorPolitica` en `ManejadorResultadoAutorizacionRubricas.cs` y agregar `PoliticasAutorizacionAsignaciones.ConsultaExcepcionEvaluadorUnico` mapeada a `"las asignaciones de evaluación"`.
  - Preservar las constantes `Rol*` existentes en `PoliticasAutorizacionRubricas`, `PoliticasAutorizacionConsolidacion` y `PoliticasAutorizacionListaEspera` (referenciadas por `PostulacionesController.cs`, `PoliticasAutorizacionElegibilidad.cs`, las políticas internas y las pruebas del Integrante 1).
- **BREAKING (puerto interno de `Application` exclusivo del Integrante 2):** Sustituir `IRolesUsuarioActual` / `RolesUsuarioActualJwt` por `IPermisosUsuarioActual` (`TienePermiso(string)`) / `PermisosUsuarioActualJwt` (respaldado por `EvaluadorPermisosPbac`) en los 3 handlers afectados:
  - `ObtenerConflictosInteresPostulacionQueryHandler`: `puedeVerTodos = TienePermiso("conflictos_interes:gestionar")`.
  - `ResolverCasoLimiteRankingCommandHandler`: si `!TienePermiso("evaluaciones:consolidar")`, exige `EsJefaturaActivaEnConvocatoriaAsync(...)` (conservando `RN-POS-06` y `IVerificadorConflictoInteresDecisor`).
  - `RegistrarConflictoInteresCommandHandler`: `puedeDeclararComoEvaluador = TienePermiso("evaluaciones:calificar")` y `puedeDeclararComoCoordinador = TienePermiso("comites:gestionar")` (preservando el `403` para `DIRECCION` y el enum `RolConflicto`).
- **Actualización de pruebas unitarias y de integración en `ms-postulaciones`:**
  - Actualizar pruebas de `Application.Tests` y `IntegrationTests` (HTTP, PostgreSQL y `SwaggerApiTests.cs`) para validar PBAC estricto: acceso concedido con rol personalizado OCP portando el permiso, rechazo `403 PERMISO_DENEGADO` para rol legado sin claim `permissions`, prioridad `401` para anónimos, y bordes de parseo de `EvaluadorPermisosPbac` y `PermisosUsuarioActualJwt`.

## Capabilities

### New Capabilities
- Ninguna capacidad de negocio nueva; se refina la autorización y trazabilidad PBAC sobre 6 capacidades existentes de `ms-pos`.

### Modified Capabilities
- `ms-pos/rubricas`: migra la autorización de gestión y lectura de rúbricas de roles literales a `rubricas:gestionar` y `rubricas:gestionar` OR `evaluaciones:calificar`.
- `ms-pos/comites`: migra la autorización de comités, asignaciones y excepción de evaluador único a `comites:gestionar`, `evaluaciones:calificar` y `asignaciones:autorizar_excepcion`, habilitando además `comites:gestionar` OR `asignaciones:autorizar_excepcion` en `GET .../excepcion-evaluador-unico`.
- `ms-pos/evaluaciones`: migra la autorización de registro/consulta propia y coevaluadores a `evaluaciones:calificar` y la supervisión por postulación a `comites:gestionar`.
- `ms-pos/consolidacion`: migra la autorización pública de resultados consolidados, discrepancias, ranking y resolución de casos límite a `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `evaluaciones:consolidar` OR `evaluaciones:calificar` (preservando `PostulacionesInternasController` y `RN-POS-06`).
- `ms-pos/lista-espera`: migra la autorización pública de consultas y mutaciones de lista de espera a `evaluaciones:leer_resultados` y `evaluaciones:consolidar` (preservando `ListaEsperaInternaController`).
- `ms-pos/conflictos-interes`: migra la autorización de los 4 endpoints, la derivación de `rolDeclarante` y el alcance de visibilidad por postulación desde roles literales a `evaluaciones:calificar`, `comites:gestionar` y `conflictos_interes:gestionar`.

## Impact

- **Alcance estricto:** únicamente `Apps/services/ms-postulaciones/` (`Ascenso.Postulaciones.Application`, `Ascenso.Postulaciones.Api`, `tests/Ascenso.Postulaciones.Application.Tests`, `tests/Ascenso.Postulaciones.IntegrationTests`) y `openspec/`.
- **Cero impacto sobre Integrante 1 y endpoints internos:** no se modifican `PostulacionesController.cs`, `PostulacionesInternasController.cs`, `ListaEsperaInternaController.cs`, `PoliticasAutorizacionElegibilidad.cs`, ni las firmas públicas o pruebas de `PoliticasAutorizacionDocumentosPostulacion`.
- **Cero cambios en dominio, persistencia, dependencias o infraestructura externa:** no se tocan `Ascenso.Postulaciones.Domain`, `Ascenso.Postulaciones.Infrastructure`, migraciones EF Core, `packages.lock.json`, `Apps/services/ms-plt/`, `deploy/keycloak/` ni `frontend/`.
- **Prerrequisito de identidad ya cumplido:** los 7 permisos atómicos ya existen en `CatalogoRbacSistema` de `MS-PLT` y como client roles dentro de `ascenso-permissions` en `deploy/keycloak/ascenso-realm.json`.

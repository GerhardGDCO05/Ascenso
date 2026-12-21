# Tareas: Catálogo PBAC de Evaluaciones en `MS-PLT` y Keycloak

## 1. Catálogo RBAC en `MS-PLT` (Dominio)

- [x] 1.1 Actualizar `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Rbac/Servicios/CatalogoRbacSistema.cs` agregando las 5 constantes públicas y entradas en `CrearPermisosSemilla()` bajo el módulo `"Evaluaciones"` con UUIDv7 deterministas consecutivos (`01950000-0000-7000-8000-000000000127` a `...0131`), conservando intactos los 26 permisos existentes (total 31):
  - `PermisoComitesGestionar = "comites:gestionar"` (`...0127`, `EsSensible = true`)
  - `PermisoAsignacionesAutorizarExcepcion = "asignaciones:autorizar_excepcion"` (`...0128`, `EsSensible = true`)
  - `PermisoEvaluacionesLeerResultados = "evaluaciones:leer_resultados"` (`...0129`, `EsSensible = false`)
  - `PermisoEvaluacionesConsolidar = "evaluaciones:consolidar"` (`...0130`, `EsSensible = true`)
  - `PermisoConflictosInteresGestionar = "conflictos_interes:gestionar"` (`...0131`, `EsSensible = true`)
- [x] 1.2 Actualizar `CrearRolesSemilla(...)` en `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Rbac/Servicios/CatalogoRbacSistema.cs` aplicando estrictamente la matriz de asignación:
  - `COORDINADOR_PROGRAMA`: agregar los 5 permisos nuevos.
  - `DIRECCION`: agregar `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar` (**NO** asignar `comites:gestionar`).
  - `AUDITOR_INTERNO`: agregar únicamente `evaluaciones:leer_resultados`.
  - Mantener excluidos los 5 permisos nuevos de `ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO` (`RN-PLT-02`).

## 2. Documentación Transversal PBAC

- [x] 2.1 Actualizar `docs/est_ndar_de_permisos_y_realm.md` (§4) incorporando `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar` en el bloque de evaluaciones, agregando la nota breve que aclara que el permiso operativo de calificación consumido por `ms-postulaciones` es `evaluaciones:calificar`, y reflejando la incorporación de `rubricas:gestionar` y los 5 permisos nuevos en `ascenso-permissions`.

## 3. Sincronización de Keycloak y Fixture Local

- [x] 3.1 Actualizar `deploy/keycloak/ascenso-realm.json` agregando en `roles.client["ascenso-permissions"]` los 6 client roles de evaluación (`rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar`), manteniendo el realm compartido sin usuarios ni secretos.
- [x] 3.2 Actualizar `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`:
  - Completar `clientRoles["ascenso-permissions"]` de `coordinador.local` conservando sus permisos actuales de `convocatorias:*` y agregando `programas:leer`, `postulaciones:revisar_documentos`, `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar`.
  - Agregar `miembro-comite.local` (`realmRoles: ["MIEMBRO_COMITE"]`, `requiredActions: ["CONFIGURE_TOTP"]`, `attributes.programa_ids`, `clientRoles["ascenso-permissions"]`: `evaluaciones:calificar`, `convocatorias:leer`, `programas:leer`) siguiendo la convención exacta de `coordinador.local`.
  - Agregar `direccion.local` (`realmRoles: ["DIRECCION"]`, `requiredActions: ["CONFIGURE_TOTP"]`, `clientRoles["ascenso-permissions"]`: `rubricas:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`, `convocatorias:leer`, `programas:leer`) siguiendo la convención exacta de `coordinador.local`.
- [x] 3.3 Regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` ejecutando `python scripts/generar-realm-local.py` y verificar paridad exacta con `python scripts/generar-realm-local.py --check`.

## 4. Pruebas Unitarias e Integración de `MS-PLT`

- [x] 4.1 Actualizar `Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Rbac/RolPermisosDominioTests.cs` verificando los 31 permisos, módulo `"Evaluaciones"` y bandera `EsSensible` de los 5 nuevos permisos, asignación exclusiva de `comites:gestionar` a `COORDINADOR_PROGRAMA` (ausente en `DIRECCION`), asignación de los 4 permisos restantes a `DIRECCION`, asignación exclusiva de `evaluaciones:leer_resultados` a `AUDITOR_INTERNO` y ausencia de los 5 permisos en `ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO`.
- [x] 4.2 Actualizar `Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Rbac/GestionRolesApplicationTests.cs` (línea 456) actualizando la aserción de conteo del catálogo de `26` a `31` permisos.
- [x] 4.3 Actualizar `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Controllers/RolesControllerTests.cs` (línea 50) actualizando la aserción de `GET /api/v1/permisos` de `26` a `31` permisos.
- [x] 4.4 Actualizar `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Persistencia/RbacPostgreSqlTests.cs` (líneas 26 y 39) pasando la aserción de siembra idempotente de `26` a `31` permisos y agregando una prueba de evolución idempotente desde un catálogo previo sin los 5 permisos nuevos de evaluaciones que verifique su inserción, propagación a `COORDINADOR_PROGRAMA`/`DIRECCION`/`AUDITOR_INTERNO`, exclusión en el resto de roles y preservación de revocaciones previas.

## 5. Compuerta de Validación Obligatoria

- [x] 5.1 Verificar restauración bloqueada de `MS-PLT`:
  `dotnet restore Apps/services/ms-plt/Ascenso.Plataforma.sln --locked-mode`
- [x] 5.2 Verificar compilación `Release` con cero advertencias y cero errores en `MS-PLT`:
  `dotnet build Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --no-restore --warnaserror`
- [x] 5.3 Verificar formato únicamente sobre los archivos C# modificados del cambio (sin tocar archivos ajenos):
  `dotnet format Apps/services/ms-plt/Ascenso.Plataforma.sln --verify-no-changes --no-restore --include Apps/services/ms-plt/Ascenso.Plataforma.Domain/Rbac/Servicios/CatalogoRbacSistema.cs Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Rbac/RolPermisosDominioTests.cs Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Rbac/GestionRolesApplicationTests.cs Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Controllers/RolesControllerTests.cs Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Persistencia/RbacPostgreSqlTests.cs`
- [x] 5.4 Ejecutar toda la suite de pruebas de `Apps/services/ms-plt/tests/` en `Release` (Dominio, Aplicación, Arquitectura e Integración PostgreSQL/API/Keycloak):
  `dotnet test Apps/services/ms-plt/Ascenso.Plataforma.sln -c Release --no-build`
- [x] 5.5 Verificar sincronización del fixture local de Keycloak:
  `python scripts/generar-realm-local.py --check`
- [x] 5.6 Validar todos los artefactos y especificaciones OpenSpec:
  `openspec validate --all`
- [x] 5.7 Confirmar mediante `git status` que no se modificó ningún archivo en `Apps/services/ms-postulaciones/`, `frontend/`, `packages.lock.json` ni en `Apps/services/ms-plt/Ascenso.Plataforma.Infrastructure/Persistence/Migrations/`.

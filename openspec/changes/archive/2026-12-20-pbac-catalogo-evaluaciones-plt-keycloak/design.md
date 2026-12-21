# Diseño Técnico: Catálogo PBAC de Evaluaciones en `MS-PLT` y Keycloak

## Context

`MS-PLT` es la fuente única de verdad del catálogo de permisos atómicos (`Permiso`) y de los 9 roles base de sistema (`Rol`), definidos de manera determinista en `CatalogoRbacSistema.cs` (capa `Domain`, C# puro sin dependencias externas) y sembrados en PostgreSQL mediante `InicializadorSemillaRbac.cs` (capa `Infrastructure`). Actualmente el catálogo consta de 26 permisos (`01950000-0000-7000-8000-000000000101` a `...0126`).

En paralelo, Keycloak emite el claim `permissions` (arreglo de strings) usando el mapper `oidc-usermodel-client-role-mapper` del client scope `ascenso-permissions` a partir de los client roles declarados en el cliente `ascenso-permissions` dentro de `deploy/keycloak/ascenso-realm.json`. El adaptador `SincronizadorRolesKeycloakHttp.cs` de `MS-PLT` consulta los client roles existentes vía `GET /admin/realms/{realm}/clients/{clientUuid}/roles` y aplica una política *fail-closed* (`503 DependenciaNoDisponibleException`) si algún código de permiso solicitado no existe previamente en `ascenso-permissions`.

Para desarrollo local, `scripts/generar-realm-local.py` combina `deploy/keycloak/ascenso-realm.json` (sin usuarios ni secretos) con `Apps/services/ms-becas/deploy/local/keycloak-overlay.json` para producir `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json`, y valida paridad exacta mediante `--check`.

## Goals / Non-Goals

**Goals:**
- Ampliar `CatalogoRbacSistema.cs` de 26 a 31 permisos agregando los 5 permisos faltantes del módulo `"Evaluaciones"` con UUIDv7 deterministas consecutivos (`...0127` a `...0131`), respetando estrictamente la matriz de sensibilidad y asignación por rol acordada (`RN-POS-04`, `RN-POS-06`, `RN-PLT-02`).
- Mantener 100 % retrocompatibilidad con los 26 permisos actuales (en particular `rubricas:gestionar`, `evaluaciones:calificar`, `evaluaciones:registrar_propia`, `evaluaciones:aprobar_beca` y `evaluaciones:rechazar_beca`) y con el esquema actual de PostgreSQL (cero migraciones EF Core nuevas).
- Actualizar `docs/est_ndar_de_permisos_y_realm.md` (§4) con los 5 códigos nuevos y la nota operativa sobre `evaluaciones:calificar`.
- Sincronizar `deploy/keycloak/ascenso-realm.json` con `rubricas:gestionar` y los 5 permisos nuevos en `roles.client["ascenso-permissions"]`.
- Actualizar `Apps/services/ms-becas/deploy/local/keycloak-overlay.json` (completar `coordinador.local` y agregar `miembro-comite.local` y `direccion.local`) y regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json`.
- Actualizar y fortalecer las pruebas de dominio, aplicación, controlador y persistencia PostgreSQL en `MS-PLT`.

**Non-Goals:**
- No modificar `Apps/services/ms-postulaciones/` ni `frontend/` (la migración de controladores, políticas PBAC y guardas UI va en cambios OpenSpec separados).
- No modificar `packages.lock.json`, `InicializadorSemillaRbac.cs`, `SincronizadorRolesKeycloakHttp.cs` ni migraciones EF Core existentes.
- No agregar a `deploy/keycloak/ascenso-realm.json` los otros permisos de módulos ajenos a evaluaciones que hoy tampoco están en el realm (p. ej. `desembolsos:confirmar`, `mensajeria:*`, `calendario:*`, `auditoria:leer`, `evaluaciones:registrar_propia`), salvo en un cambio posterior dedicado a sincronización global del realm.

## Decisions

### 1. Extensión aditiva de `CatalogoRbacSistema.cs` en `Domain` (C# puro, YAGNI)

Siguiendo `ascenso-ingenieria-ddd` (OCP, reutilización y cero sobre-ingeniería), solo se añaden 5 constantes públicas, 5 entradas en `CrearPermisosSemilla()` y sus referencias en `CrearRolesSemilla(...)` dentro de `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Rbac/Servicios/CatalogoRbacSistema.cs`:

| UUIDv7 determinista | Constante C# | Código (`recurso:accion`) | Módulo | `EsSensible` | Roles base asignados |
|---|---|---|---|---|---|
| `01950000-0000-7000-8000-000000000127` | `PermisoComitesGestionar` | `comites:gestionar` | `"Evaluaciones"` | `true` | `COORDINADOR_PROGRAMA` (exclusivo; **NO** `DIRECCION`) |
| `01950000-0000-7000-8000-000000000128` | `PermisoAsignacionesAutorizarExcepcion` | `asignaciones:autorizar_excepcion` | `"Evaluaciones"` | `true` | `COORDINADOR_PROGRAMA`, `DIRECCION` |
| `01950000-0000-7000-8000-000000000129` | `PermisoEvaluacionesLeerResultados` | `evaluaciones:leer_resultados` | `"Evaluaciones"` | `false` | `COORDINADOR_PROGRAMA`, `DIRECCION`, `AUDITOR_INTERNO` |
| `01950000-0000-7000-8000-000000000130` | `PermisoEvaluacionesConsolidar` | `evaluaciones:consolidar` | `"Evaluaciones"` | `true` | `COORDINADOR_PROGRAMA`, `DIRECCION` |
| `01950000-0000-7000-8000-000000000131` | `PermisoConflictosInteresGestionar` | `conflictos_interes:gestionar` | `"Evaluaciones"` | `true` | `COORDINADOR_PROGRAMA`, `DIRECCION` |

**Validación de reglas de dominio:**
- Todos los códigos cumplen el patrón `^[a-z][a-z0-9_]*:[a-z][a-z0-9_]*$` validado por `Permiso.Crear(...)` y longitudes máximas (`Codigo <= 100`, `Nombre <= 120`, `Descripcion <= 300`, `Modulo <= 60`).
- Los 6 roles excluidos (`ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE`, `BECARIO`) no reciben ninguno de los 5 permisos, preservando `RN-PLT-02` (aislamiento de evaluadores y finanzas).
- `comites:gestionar` queda excluido de `DIRECCION` por decisión explícita del cambio.
- `asignaciones:autorizar_excepcion` se concede a `COORDINADOR_PROGRAMA` y `DIRECCION` en coherencia con `RN-POS-04` y la delegación por conflicto del coordinador en `RN-POS-06`.
- `PermisoEvaluacionesLeerResultados` tiene `EsSensible = false` (lectura), mientras que los 4 permisos de mutación/gobierno tienen `EsSensible = true` (revocar cualquiera de ellos en un rol activa `RequiereRevocacionSesiones = true` en `Rol.Actualizar(...)`, y asignarlos a un rol personalizado activa `Usuario.Requiere2FA = true` según `ms-plt/usuarios-internos`).

### 2. Verificación de migraciones EF Core y `InicializadorSemillaRbac.cs` (Sin migración requerida)

Tras inspeccionar `PermisoConfiguracion.cs`, `20261216022146_InicialRbacPlataforma.cs` y `InicializadorSemillaRbac.cs`:
- La tabla `plataforma.permisos` almacena `codigo VARCHAR(100)` con índice único `ux_permisos_codigo` y **no tiene `CHECK` por valores fijos ni datos sembrados vía `HasData` en migraciones**.
- `InicializadorSemillaRbac.SembrarAsync(...)` (líneas 15–99) ejecuta siembra evolutiva idempotente:
  1. Inserta únicamente los permisos de `CatalogoRbacSistema.CrearPermisosSemilla()` cuyo `Codigo` aún no existe en `plataforma.permisos`.
  2. Si `permisosNuevos.Length > 0`, recarga los roles de sistema previos (`r.EsSistema && !codigosRolesRecienCreados.Contains(r.Codigo)`) y llama `rolExistente.AsegurarPermisoSemilla(entidadPermiso, CatalogoRbacSistema.FechaSemillaUtc)` **únicamente** para los códigos que están en `codigosPermisosNuevos`, preservando cualquier personalización o revocación previa sobre permisos ya existentes.
- **Conclusión:** No se requiere ninguna migración EF Core ni modificaciones en `InicializadorSemillaRbac.cs`.

### 3. Sincronización de Keycloak y overlay local

1. **`deploy/keycloak/ascenso-realm.json`:**
   - En `roles.client["ascenso-permissions"]`, agregar exactamente los 6 objetos `{ "name": "<permiso>" }` agrupados junto a los permisos de evaluaciones:
     - `rubricas:gestionar`
     - `comites:gestionar`
     - `asignaciones:autorizar_excepcion`
     - `evaluaciones:leer_resultados`
     - `evaluaciones:consolidar`
     - `conflictos_interes:gestionar`
   - No se agregan usuarios ni secretos al realm compartido (validado por `scripts/generar-realm-local.py`).
   - Los 9 roles de realm base mantienen su estructura actual (`composites.realm: ["EXIGE_2FA"]` para los 6 roles internos), sin activar asignaciones globales no acordadas en el realm compartido.
2. **`Apps/services/ms-becas/deploy/local/keycloak-overlay.json`:**
   - Actualizar `coordinador.local.clientRoles["ascenso-permissions"]` conservando `convocatorias:crear`, `convocatorias:leer`, `convocatorias:editar`, `convocatorias:publicar` y agregando `programas:leer`, `postulaciones:revisar_documentos`, `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`.
   - Agregar `miembro-comite.local` con la misma convención de `coordinador.local`:
     - `enabled: true`, `firstName: "Miembro"`, `lastName: "Comite"`, `email: "miembro-comite.local@example.invalid"`, `emailVerified: true`
     - `attributes: { "programa_ids": ["11111111-1111-4111-8111-111111111111"] }` (alcance de programa obligatorio para `MIEMBRO_COMITE` según `CatalogoRbacSistema.EsRolConAlcanceProgramaObligatorio`)
     - `realmRoles: ["MIEMBRO_COMITE"]`, `requiredActions: ["CONFIGURE_TOTP"]`
     - `credentials`: `[{ "type": "password", "value": "MiembroComite_Becas_Local_Only_2026!", "temporary": false }]`
     - `clientRoles["ascenso-permissions"]`: `["evaluaciones:calificar", "convocatorias:leer", "programas:leer"]`
   - Agregar `direccion.local` con la misma convención de `coordinador.local`:
     - `enabled: true`, `firstName: "Direccion"`, `lastName: "Local"`, `email: "direccion.local@example.invalid"`, `emailVerified: true`
     - Sin `programa_ids` (rol de alcance global)
     - `realmRoles: ["DIRECCION"]`, `requiredActions: ["CONFIGURE_TOTP"]`
     - `credentials`: `[{ "type": "password", "value": "Direccion_Becas_Local_Only_2026!", "temporary": false }]`
     - `clientRoles["ascenso-permissions"]`: `["rubricas:gestionar", "asignaciones:autorizar_excepcion", "evaluaciones:leer_resultados", "evaluaciones:consolidar", "conflictos_interes:gestionar", "convocatorias:leer", "programas:leer"]`
3. **Regeneración:** Ejecutar `python scripts/generar-realm-local.py` para regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` y comprobar con `python scripts/generar-realm-local.py --check`.

### 4. Actualización de documentación estándar (`docs/est_ndar_de_permisos_y_realm.md`)

- En §4 (`* **ms-evaluaciones:**`), incorporar `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar` junto a los permisos existentes, y agregar una nota breve aclarando que el permiso operativo de calificación consumido por `ms-postulaciones` es `evaluaciones:calificar`.
- En el párrafo de sincronización hacia Keycloak al final de §4, actualizar la lista de permisos pendientes de sincronizar retirando `rubricas:gestionar` (ya incorporado en `ascenso-permissions`) y dejando constancia de los 6 permisos de evaluación presentes en el realm compartido.

### 5. Estrategia de pruebas en `MS-PLT`

El inventario completo de pruebas en `Apps/services/ms-plt/tests/` detectó exactamente **3 aserciones acopladas al conteo `26`** y **1 suite de dominio con invariantes de matriz**:
1. `RolPermisosDominioTests.cs`: agregar verificaciones explícitas de los 31 permisos, propiedades (`Modulo == "Evaluaciones"`, `EsSensible`) de los 5 nuevos, asignación exacta a `COORDINADOR_PROGRAMA` (los 5), `DIRECCION` (4, sin `comites:gestionar`), `AUDITOR_INTERNO` (solo `evaluaciones:leer_resultados`), y ausencia total de los 5 permisos en `ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO`.
2. `GestionRolesApplicationTests.cs` (línea 456): actualizar `permisos.Should().HaveCount(26)` a `31`.
3. `RolesControllerTests.cs` (línea 50): actualizar `permisos!.Should().HaveCount(26)` a `31`.
4. `RbacPostgreSqlTests.cs` (líneas 26 y 39): actualizar nombre y aserción de `26` a `31` (`InicializadorSemillaRbac_AlEjecutarseDosVeces_EsIdempotenteYSembra31PermisosY9RolesBase`) y agregar prueba de evolución idempotente simulando una BD previa con 26 permisos (sin los 5 nuevos de evaluaciones) para confirmar inserción, propagación exacta a `COORDINADOR_PROGRAMA`/`DIRECCION`/`AUDITOR_INTERNO`, exclusión en los demás roles y preservación de revocaciones previas.

## Risks / Trade-offs

- **Paridad parcial restante entre `CatalogoRbacSistema.cs` (31 permisos) y `deploy/keycloak/ascenso-realm.json` (25 client roles tras este cambio):**
  - *Hallazgo técnico en `SincronizadorRolesKeycloakHttp.cs` (líneas 250–261):* El adaptador verifica que cada permiso del rol sincronizado exista en `GET /clients/{clientUuid}/roles` de `ascenso-permissions` y falla cerrado con `503 DependenciaNoDisponibleException` si falta alguno (no autocrea client roles en Keycloak).
  - *Deuda conocida fuera de alcance:* Tras agregar los 6 permisos de evaluación en este cambio, aún quedarán 7 permisos de `CatalogoRbacSistema.cs` sin declarar en `deploy/keycloak/ascenso-realm.json` (`evaluaciones:registrar_propia`, `desembolsos:confirmar`, `mensajeria:atender_postulaciones`, `mensajeria:atender_becas`, `calendario:gestionar`, `calendario:activar_periodo`, `auditoria:leer`), mientras que `universidades:leer` figura en `ascenso-realm.json` pero no en `CatalogoRbacSistema.cs`. Se respeta el alcance estricto del presente cambio sin modificar permisos ajenos a evaluaciones y se deja explícito para un cambio futuro de sincronización integral del realm.
- **Paginación potencial en `SincronizadorRolesKeycloakHttp.ListarRolesClienteAsync`:** La consulta `GET /admin/realms/{realm}/clients/{clientUuid}/roles` no envía parámetro `max`. Con 25 roles (por debajo del límite por defecto de 100 de Keycloak), funciona sin truncamiento hoy; si el catálogo supera 100 permisos a futuro, convendrá agregar `?first=0&max=500`.
- **Contenedor Docker para pruebas PostgreSQL:** `RbacPostgreSqlTests` y `RolesControllerTests` usan `Testcontainers` con PostgreSQL 17. Durante la ejecución de `apply` debe estar disponible el demonio Docker local para validar la suite completa de integración.

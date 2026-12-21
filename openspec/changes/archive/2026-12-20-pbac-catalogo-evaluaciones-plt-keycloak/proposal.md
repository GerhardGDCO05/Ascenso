# Propuesta: Catálogo PBAC de Evaluaciones en `MS-PLT` y Keycloak

## Why

Los módulos de evaluación del Integrante 2 (comités evaluadores, asignación con excepción de evaluador único, lectura de resultados, consolidación/ranking y gestión de conflictos de interés, `RF-06` a `RF-10` y `RF-39`) requieren permisos atómicos granulares en el catálogo oficial PBAC para poder migrar sus endpoints en `ms-postulaciones` y sus guardas en `frontend/` desde autorización por rol fijo hacia PBAC. Además, `rubricas:gestionar` ya existe en `MS-PLT` y en la documentación oficial, pero aún no está declarado como client role en `ascenso-permissions` del realm compartido de Keycloak, lo cual impide emitir el claim `permissions` y hace fallar cerrado (`503`) a `SincronizadorRolesKeycloakHttp` al sincronizar roles que lo incluyan.

## What Changes

- **Catálogo RBAC en `MS-PLT` (`CatalogoRbacSistema.cs`):**
  - Incorporar 5 permisos atómicos nuevos en el módulo `"Evaluaciones"` con identificadores UUIDv7 deterministas consecutivos (`01950000-0000-7000-8000-000000000127` a `01950000-0000-7000-8000-000000000131`), llevando el catálogo oficial de **26 a 31 permisos**:
    - `comites:gestionar` (`EsSensible = true`) asignado exclusivamente a `COORDINADOR_PROGRAMA` (excluido de `DIRECCION`).
    - `asignaciones:autorizar_excepcion` (`EsSensible = true`) asignado a `COORDINADOR_PROGRAMA` y `DIRECCION` (alineado con `RN-POS-04` y `RN-POS-06`).
    - `evaluaciones:leer_resultados` (`EsSensible = false`) asignado a `COORDINADOR_PROGRAMA`, `DIRECCION` y `AUDITOR_INTERNO`.
    - `evaluaciones:consolidar` (`EsSensible = true`) asignado a `COORDINADOR_PROGRAMA` y `DIRECCION`.
    - `conflictos_interes:gestionar` (`EsSensible = true`) asignado a `COORDINADOR_PROGRAMA` y `DIRECCION`.
  - Mantener excluidos los 5 permisos nuevos de `ADMIN_FINANCIERO`, `MIEMBRO_COMITE`, `AUDITOR_EXTERNO`, `ENLACE_UNIVERSIDAD`, `POSTULANTE` y `BECARIO` (preservando `RN-PLT-02` y el principio de mínimo privilegio).
  - Conservar intactos todos los permisos existentes (`rubricas:gestionar`, `evaluaciones:calificar`, `evaluaciones:registrar_propia`, `evaluaciones:aprobar_beca`, `evaluaciones:rechazar_beca` y los restantes 21) para preservar retrocompatibilidad y pruebas vigentes.
  - Aprovechar la semilla idempotente evolutiva existente en `InicializadorSemillaRbac.cs` (sin requerir nueva migración EF Core ni alterar migraciones previas).
- **Documentación transversal PBAC (`docs/est_ndar_de_permisos_y_realm.md`):**
  - Actualizar la sección §4 agregando los 5 permisos nuevos bajo el bloque de evaluaciones y añadiendo una nota breve aclarando que el permiso operativo de calificación consumido por `ms-postulaciones` es `evaluaciones:calificar`.
  - Actualizar la mención de sincronización de client roles en §4 para reflejar la disponibilidad de `rubricas:gestionar` y los 5 permisos de evaluación en `ascenso-permissions`.
- **Realm compartido y fixture local de Keycloak:**
  - En `deploy/keycloak/ascenso-realm.json` (`roles.client["ascenso-permissions"]`), agregar los 6 client roles faltantes para evaluación: `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar` y `conflictos_interes:gestionar`.
  - En `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`:
    - Completar `clientRoles["ascenso-permissions"]` de `coordinador.local` agregando `rubricas:gestionar`, `comites:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`, `programas:leer` y `postulaciones:revisar_documentos` (conservando `convocatorias:*`).
    - Agregar los usuarios locales de prueba `miembro-comite.local` (`MIEMBRO_COMITE`, `CONFIGURE_TOTP`, permisos `evaluaciones:calificar`, `convocatorias:leer`, `programas:leer`) y `direccion.local` (`DIRECCION`, `CONFIGURE_TOTP`, permisos `rubricas:gestionar`, `asignaciones:autorizar_excepcion`, `evaluaciones:leer_resultados`, `evaluaciones:consolidar`, `conflictos_interes:gestionar`, `convocatorias:leer`, `programas:leer`), respetando exactamente la estructura y convención de credenciales de `coordinador.local`.
  - Regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` con `python scripts/generar-realm-local.py` y verificar con `--check`.
- **Pruebas de `MS-PLT`:**
  - Actualizar y ampliar las pruebas unitarias y de integración que validan el catálogo y la semilla RBAC (`RolPermisosDominioTests`, `GestionRolesApplicationTests`, `RolesControllerTests` y `RbacPostgreSqlTests`) para verificar los 31 permisos, su sensibilidad, su matriz de asignación, la exclusión en roles no autorizados y la evolución idempotente en PostgreSQL.

## Capabilities

### New Capabilities

Ninguna. Este cambio extiende una capacidad transversal ya existente de `MS-PLT`.

### Modified Capabilities

- `ms-plt/rbac`: Se amplía el requisito del catálogo oficial de permisos atómicos y matriz inicial de roles base de 26 a 31 permisos con los 5 permisos del módulo `"Evaluaciones"`, sus asignaciones por defecto, exclusiones de `RN-PLT-02`, propagación evolutiva idempotente en semilla y correspondencia de los client roles de evaluación (incluido `rubricas:gestionar`) en `ascenso-permissions` de Keycloak.

## Impact

- **Archivos de producción y configuración afectados:**
  - `Apps/services/ms-plt/Ascenso.Plataforma.Domain/Rbac/Servicios/CatalogoRbacSistema.cs`
  - `docs/est_ndar_de_permisos_y_realm.md`
  - `deploy/keycloak/ascenso-realm.json`
  - `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`
  - `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` (regenerado automáticamente por `scripts/generar-realm-local.py`)
- **Pruebas afectadas en `MS-PLT`:**
  - `Apps/services/ms-plt/tests/Ascenso.Plataforma.Domain.Tests/Rbac/RolPermisosDominioTests.cs`
  - `Apps/services/ms-plt/tests/Ascenso.Plataforma.Application.Tests/Rbac/GestionRolesApplicationTests.cs`
  - `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Controllers/RolesControllerTests.cs`
  - `Apps/services/ms-plt/tests/Ascenso.Plataforma.IntegrationTests/Persistencia/RbacPostgreSqlTests.cs`
- **Base de datos / Migraciones:** Sin cambios de esquema ni nuevas migraciones EF Core. `InicializadorSemillaRbac.SembrarAsync` ya implementa siembra evolutiva idempotente que inserta únicamente los permisos nuevos y los propaga a los roles de sistema previos sin sobrescribir personalizaciones legítimas.
- **Fuera de alcance explícito (prohibido tocar en este cambio):**
  - `Apps/services/ms-postulaciones/` (la migración de controladores y políticas PBAC se realizará en un cambio OpenSpec separado).
  - `frontend/` (la migración de guardas PBAC en UI se realizará en un cambio OpenSpec separado).
  - `packages.lock.json` y migraciones EF Core previas.
  - Permisos de otros módulos aún ausentes en `deploy/keycloak/ascenso-realm.json` fuera de los 6 especificados para evaluaciones (se registran como deuda conocida para un cambio posterior).

# Proposal

## Why

El microservicio `ms-postulaciones` y el catálogo de permisos de `ms-plt`/Keycloak ya migraron los flujos de Rúbricas de Evaluación (`RF-07`) y Comités Evaluadores y Asignaciones (`RF-06`) a autorización **PBAC estricta** basada en el arreglo `permissions` del token de acceso. Sin embargo, las pantallas `/rubricas` y `/comites` del portal web todavía evalúan roles fijos mediante `RoleGate` y `tieneRol` (`COORDINADOR_PROGRAMA`, `MIEMBRO_COMITE`, `DIRECCION`) y muestran mensajes hardcodeados con nombres de rol (como *"Exclusivo Dirección"* o avisos que excluyen a `DIRECCION` de rúbricas), lo cual bloquea a roles personalizados OCP y diverge del comportamiento real del backend.

## What Changes

- **Migración PBAC estricta en `/rubricas` (`RF-07`):**
  - Reemplazar todos los usos de `RoleGate` y `tieneRol` en `rubricas-view.tsx` por `PermissionGate`, `tienePermiso` y `tieneAlgunPermiso` sobre `session.user.permissions`.
  - Exigir `rubricas:gestionar` para todas las acciones de gestión y mutación (crear rúbrica, agregar/editar/eliminar criterios, publicar y clonar).
  - Exigir `rubricas:gestionar` OR `evaluaciones:calificar` para la consulta de rúbricas (`GET /api/v1/rubricas/{id}`), activando modo solo lectura cuando el usuario posea `evaluaciones:calificar` sin `rubricas:gestionar`.
  - Eliminar toda referencia a nombres de rol fijos en avisos y etiquetas visibles (en particular textos que asumen exclusividad de Coordinador o excluyen a Dirección), manteniendo 100 % español ubicuo y acceso directo a `/comites` cuando corresponda.
- **Migración PBAC estricta en `/comites` (`RF-06`):**
  - Reemplazar todos los usos de `RoleGate` y `tieneRol` en `comites-view.tsx` por `PermissionGate` y helpers de `@/lib/auth/permissions`.
  - Exigir `comites:gestionar` para la conformación de comités, gestión de miembros, consulta de carga abierta y asignación de evaluadores (`HU 6.1` y `HU 6.2`).
  - Exigir `asignaciones:autorizar_excepcion` para el formulario y confirmación de autorización de Excepción de Evaluador Único (`POST .../excepcion-evaluador-unico`, `HU 6.3`).
  - Habilitar la consulta del estado de Excepción de Evaluador Único (`GET .../excepcion-evaluador-unico`) cuando el usuario posea `comites:gestionar` OR `asignaciones:autorizar_excepcion` —en coherencia 1:1 con la política `ConsultaExcepcionEvaluadorUnico` de `ms-postulaciones`—, incorporando consulta independiente con manejo neutro de `404` dentro de `excepcion-evaluador-unico-panel.tsx` y preservando la consulta integrada y sincronización en `asignar-evaluadores-panel.tsx`.
  - Retirar del panel y del copy toda mención a *"Exclusivo Dirección"*, badges `"Rol: Dirección"` y textos que restrinjan la excepción a un rol único.
- **Cero referencias a permisos obsoletos y preservación de resiliencia UX:**
  - Garantizar cero referencias a `evaluaciones:registrar_propia` en todo el alcance.
  - Preservar la degradación silenciosa a entrada manual de UUID en los selectores auxiliares de Programas de Beca y Convocatorias (`catalogos-auxiliares.service.ts`) cuando un usuario con permisos de evaluación no posea `programas:leer` ni `convocatorias:leer` (`403` desde `MS-PRG`).
  - Preservar modales y formularios abiertos con `<ProblemAlert />` ante respuestas `400`, `403`, `404`, `409` y `422` del backend.
- **Cero cambios invasivos en infraestructura compartida de navegación y autorización:**
  - La inspección previa confirmó que `middleware.ts`, `topbar.tsx`, `evaluacion-subnav.tsx`, `permission-gate.tsx` (que ya soporta `anyOf` para lógica `OR`) y `permissions.ts` no bloquean roles personalizados OCP ni requieren modificaciones para habilitar esta migración.

## Capabilities

### New Capabilities
*(Ninguna; este cambio actualiza los requisitos de autorización y UX de capacidades frontend existentes.)*

### Modified Capabilities
- `frontend/gestion-rubricas`: Sustituir la autorización RBAC por rol fijo en `/rubricas` por autorización PBAC estricta (`rubricas:gestionar` para gestión/mutaciones y `rubricas:gestionar` OR `evaluaciones:calificar` para consulta), eliminar referencias a roles fijos en la interfaz y explicitar el respaldo de entrada manual de UUID ante falta de permisos de catálogos auxiliares en `MS-PRG`.
- `frontend/gestion-comites`: Sustituir la autorización RBAC por rol fijo en `/comites` por autorización PBAC estricta (`comites:gestionar` para `HU 6.1`/`HU 6.2`, `asignaciones:autorizar_excepcion` para autorizar `HU 6.3` y `comites:gestionar` OR `asignaciones:autorizar_excepcion` para consultar `GET .../excepcion-evaluador-unico`), retirar toda exclusividad visual de `DIRECCION` y explicitar el respaldo de entrada manual de UUID ante `403` en catálogos auxiliares.

## Impact

- **Archivos planificados para modificar en `frontend/src/`:**
  - `frontend/src/components/rubricas/rubricas-view.tsx`
  - `frontend/src/components/comites/comites-view.tsx`
  - `frontend/src/components/comites/asignar-evaluadores-panel.tsx`
  - `frontend/src/components/comites/excepcion-evaluador-unico-panel.tsx`
- **Archivos compartidos verificados sin modificaciones necesarias (retrocompatibilidad total):**
  - `frontend/src/middleware.ts`
  - `frontend/src/components/layout/topbar.tsx`
  - `frontend/src/components/evaluacion/evaluacion-subnav.tsx`
  - `frontend/src/components/auth/permission-gate.tsx`
  - `frontend/src/lib/auth/permissions.ts`
  - `frontend/src/components/auth/role-gate.tsx`
  - `frontend/src/lib/api/ms-pos/catalogos-auxiliares.service.ts`
- **Fuera de alcance explícito:** no se modifican `Apps/services/`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local` ni módulos de otros integrantes (`donantes/`, `universidades/`, `programas/`, `presupuesto/`, `becas/`).

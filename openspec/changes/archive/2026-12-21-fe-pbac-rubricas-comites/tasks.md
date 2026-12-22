# Tasks

## 1. Migración PBAC estricta en `/rubricas` (RF-07)

- [x] 1.1 Actualizar `frontend/src/components/rubricas/rubricas-view.tsx` para reemplazar `RoleGate`, `tieneRol` y `formatearNombreRol` por `PermissionGate` (`@/components/auth/permission-gate`) y `tienePermiso`/`tieneAlgunPermiso` (`@/lib/auth/permissions`) sobre `session.user.permissions`:
  - `puedeGestionarRubricas = tienePermiso(permissions, "rubricas:gestionar")`
  - `puedeLeerRubrica = tieneAlgunPermiso(permissions, ["rubricas:gestionar", "evaluaciones:calificar"])`
  - `esSoloLecturaPorPermiso = puedeLeerRubrica && !puedeGestionarRubricas`
- [x] 1.2 Proteger en `frontend/src/components/rubricas/rubricas-view.tsx` todas las mutaciones (crear rúbrica, crear primera rúbrica, agregar/editar/eliminar criterios, publicar y clonar) con `<PermissionGate permission="rubricas:gestionar">` y `puedeGestionarRubricas`, y la sección de consulta/visualización con `<PermissionGate anyOf={["rubricas:gestionar", "evaluaciones:calificar"]}>` (o `puedeLeerRubrica`), actualizando el `useEffect` de catálogos auxiliares (`cargarProgramasAuxiliares` / `cargarConvocatoriasAuxiliares`) para depender de `puedeGestionarRubricas` y el pie del KPI de criterios para mostrar `"Modo solo lectura"` cuando falte `rubricas:gestionar`.
- [x] 1.3 Actualizar todo el copy visible en `frontend/src/components/rubricas/rubricas-view.tsx` a español ubicuo sin roles hardcodeados ni jerga técnica (retirar *"Acceso restringido por rol"*, menciones a Coordinador/Miembro del Comité/Dirección), agregando un enlace directo a `/comites` dentro del aviso de acceso restringido cuando el usuario posea `comites:gestionar` o `asignaciones:autorizar_excepcion`, y preservando `<ProblemAlert />` y modales abiertos ante `400`/`403`/`404`/`409`/`422`.

## 2. Migración PBAC estricta en `/comites` (RF-06)

- [x] 2.1 Actualizar `frontend/src/components/comites/comites-view.tsx` para reemplazar `RoleGate`, `tieneRol` y `formatearNombreRol` por `PermissionGate`, `tienePermiso` y `tieneAlgunPermiso` sobre `session.user.permissions`:
  - `puedeGestionarComites = tienePermiso(permissions, "comites:gestionar")`
  - `puedeAutorizarExcepcion = tienePermiso(permissions, "asignaciones:autorizar_excepcion")`
  - `puedeConsultarExcepcion = tieneAlgunPermiso(permissions, ["comites:gestionar", "asignaciones:autorizar_excepcion"])`
- [x] 2.2 Proteger en `frontend/src/components/comites/comites-view.tsx` el botón **Conformar Comité**, la sección de consulta/gestión de comités, miembros, carga y `AsignarEvaluadoresPanel` (`HU 6.1`/`HU 6.2`) con `<PermissionGate permission="comites:gestionar">`, actualizar los `useEffect` de catálogos auxiliares e `initialComiteId` para depender de `puedeGestionarComites`, y montar `ExcepcionEvaluadorUnicoPanel` bajo `<PermissionGate anyOf={["comites:gestionar", "asignaciones:autorizar_excepcion"]}>`.
- [x] 2.3 Depurar los avisos y textos en `frontend/src/components/comites/comites-view.tsx` eliminando *"Acceso restringido por rol"* y toda mención a `COORDINADOR_PROGRAMA` / `DIRECCION`, incorporando un enlace directo a `/rubricas` en el aviso restringido cuando el usuario posea `rubricas:gestionar` o `evaluaciones:calificar`, y manteniendo un aviso informativo neutro cuando solo posea `asignaciones:autorizar_excepcion`.
- [x] 2.4 Actualizar `frontend/src/components/comites/excepcion-evaluador-unico-panel.tsx` para:
  - Retirar el import de `formatearNombreRol`, el texto `"Exclusivo Dirección"` y el badge `"Rol: Dirección"`, mostrando un badge contextual neutro según capacidad (`"Consulta y autorización"` vs `"Solo consulta"`).
  - Incorporar consulta independiente del estado vigente mediante `obtenerExcepcionEvaluadorUnico(postulacionId)` (`GET .../excepcion-evaluador-unico`) disponible para `comites:gestionar` OR `asignaciones:autorizar_excepcion`, mostrando detalle en `200 OK`, aviso informativo neutro ante `404` (`EXCEPCION_NO_ENCONTRADA`) y `<ProblemAlert />` ante otros errores.
  - Envolver el formulario de justificación, el botón de autorización y el `<Modal>` de confirmación (`POST .../excepcion-evaluador-unico`) dentro de `<PermissionGate permission="asignaciones:autorizar_excepcion">`, conservando el modal y la justificación abiertos ante errores `400`/`403`/`404`/`409`/`422`.
- [x] 2.5 Revisar `frontend/src/components/comites/asignar-evaluadores-panel.tsx` para retirar comentarios obsoletos referidos a `DIRECCION` y confirmar que conserva intacta la consulta conjunta (`obtenerAsignacionesPorPostulacion` + `obtenerExcepcionEvaluadorUnico`), el manejo neutro de `404` y la sincronización en vivo con `excepcionRecienAutorizada`.

## 3. Auditoría de aislamiento, catálogos auxiliares y cero regresiones PBAC

- [x] 3.1 Verificar mediante búsqueda estática en `frontend/src/components/rubricas/` y `frontend/src/components/comites/` que existen **cero** referencias a `RoleGate`, `tieneRol`, `formatearNombreRol`, `evaluaciones:registrar_propia`, `"Exclusivo Dirección"`, `"Rol:"` o nombres de rol fijos en copy visible al usuario.
- [x] 3.2 Confirmar que ningún archivo compartido (`middleware.ts`, `topbar.tsx`, `evaluacion-subnav.tsx`, `permission-gate.tsx`, `permissions.ts`, `role-gate.tsx`, `catalogos-auxiliares.service.ts`) ni ningún módulo de otros integrantes, ni `package.json`/`package-lock.json`/`Apps/services/`/`compose.yaml`/`deploy/keycloak/`/`.env.local` fue modificado, y que el fallback a UUID manual en selectores auxiliares sigue operando ante `403` de `MS-PRG`.

## 4. Compuerta obligatoria de validación frontend y OpenSpec

- [x] 4.1 Ejecutar `npm run typecheck` dentro de `frontend/` y verificar 0 errores.
- [x] 4.2 Ejecutar `npm run lint` dentro de `frontend/` y verificar 0 errores ni advertencias bloqueantes.
- [x] 4.3 Ejecutar `npm run build` dentro de `frontend/` y confirmar que las rutas `/rubricas` y `/comites` compilan sin error.
- [x] 4.4 Ejecutar `openspec validate --all` desde la raíz del repositorio y confirmar validación exitosa.
- [x] 4.5 Verificar con `git status --short` que solo se modificaron los archivos dentro del alcance autorizado (sin ejecutar `git commit`, `git push` ni `git reset`).

# Design

## Context

Ver `proposal.md` (sección *Why*) para la motivación del cambio y los delta specs (`specs/frontend/gestion-rubricas/spec.md` y `specs/frontend/gestion-comites/spec.md`) para el contrato de comportamiento esperado.

La inspección previa del repositorio confirmó el estado actual de backend y frontend:

1. **Políticas PBAC vigentes en `ms-postulaciones` (`Program.cs` y `Seguridad/PoliticasAutorizacion*.cs`):**
   - `RubricasController`: mutaciones (`POST`, `PUT`, `DELETE`, `/publicar`, `/clonar`) -> `rubricas:gestionar`; lectura (`GET /{id}`) -> `rubricas:gestionar` OR `evaluaciones:calificar`.
   - `ComitesEvaluadoresController`: todos los endpoints -> `comites:gestionar`.
   - `AsignacionesEvaluacionController`: `POST /`, `GET /postulaciones/{id}`, `GET /comites/{id}/carga` -> `comites:gestionar`; `POST /postulaciones/{id}/excepcion-evaluador-unico` -> `asignaciones:autorizar_excepcion`; `GET /postulaciones/{id}/excepcion-evaluador-unico` -> `comites:gestionar` OR `asignaciones:autorizar_excepcion` (`ConsultaExcepcionEvaluadorUnico`).
2. **Infraestructura compartida ya lista para PBAC en `frontend/src/`:**
   - `auth.ts` y `lib/auth/token.ts` extraen `permissions` desde el `access_token` de Keycloak (normalizando a `[]` si falta) y lo exponen en `session.user.permissions`.
   - `middleware.ts` protege `/rubricas` y `/comites` únicamente por sesión autenticada (`getToken`), sin filtrar por roles fijos.
   - `components/layout/topbar.tsx` expone la entrada **Evaluación y Comité** (`href: "/rubricas"`, `matchPrefixes: ["/rubricas", "/comites"]`) sin bloqueo por rol fijo.
   - `components/evaluacion/evaluacion-subnav.tsx` renderiza ambas pestañas (`Rúbricas de Evaluación` y `Comités y Asignaciones`) sin filtrar por rol fijo.
   - `components/auth/permission-gate.tsx` ya soporta tanto permiso único (`permission?: string`) como evaluación `OR` (`anyOf?: readonly string[]`) mediante `tienePermiso` y `tieneAlgunPermiso` de `lib/auth/permissions.ts`.
   - `components/auth/auth-guard.tsx` bloquea el renderizado del dashboard mientras `status === "loading"`, evitando destellos de "Acceso restringido" antes de hidratar la sesión.
   - `lib/api/ms-pos/catalogos-auxiliares.service.ts` encapsula las llamadas auxiliares a `MS-PRG` en `try/catch` / `Promise.allSettled`, devolviendo `[]` ante `403`/`503` (y combinando convocatorias abiertas desde `ms-postulaciones`).

## Goals / Non-Goals

**Goals:**
- Alinear 1:1 la autorización de UI en `/rubricas` y `/comites` con las políticas PBAC estrictas de `ms-postulaciones`.
- Habilitar la consulta independiente de Excepción de Evaluador Único (`GET .../excepcion-evaluador-unico`) para usuarios con `comites:gestionar` OR `asignaciones:autorizar_excepcion` con manejo neutro de `404`.
- Garantizar compatibilidad completa con roles personalizados OCP sin tocar archivos compartidos de otros módulos ni infraestructura.
- Depurar todo texto visible de nombres de roles fijos y jerga técnica, manteniendo 100 % español ubicuo y el kit UI existente.

**Non-Goals:**
- Modificar `Apps/services/`, `deploy/keycloak/`, `compose.yaml`, `package.json` ni `package-lock.json`.
- Eliminar o alterar `components/auth/role-gate.tsx` ni `tieneRol` en `lib/auth/permissions.ts` (se preservan por retrocompatibilidad si algún otro módulo aún los consume).
- Modificar `middleware.ts`, `topbar.tsx`, `evaluacion-subnav.tsx` o `permission-gate.tsx` salvo que se descubra un defecto bloqueante (la auditoría confirmó que ninguno bloquea roles OCP).
- Alterar flujos de otros módulos (`donantes/`, `universidades/`, `programas/`, `presupuesto/`, `becas/`).

## Decisions

### D1 — Matriz PBAC 1:1 en `/rubricas` y `/comites` (cero `evaluaciones:registrar_propia`)

| Ruta / Componente | Operación / Bloque UI | Permiso(s) Frontend | Política `ms-postulaciones` |
|---|---|---|---|
| `/rubricas` (`rubricas-view.tsx`) | Buscador, carga (`GET /api/v1/rubricas/{id}`), historial, ficha y tabla de criterios | `anyOf={["rubricas:gestionar", "evaluaciones:calificar"]}` (`tieneAlgunPermiso`) | `LecturaRubrica` |
| `/rubricas` (`rubricas-view.tsx`) | Crear, agregar/editar/eliminar criterios, publicar, clonar, carga de catálogos auxiliares | `permission="rubricas:gestionar"` (`tienePermiso`) | `CoordinadorPrograma` |
| `/comites` (`comites-view.tsx`) | Conformar comité, consultar comité, miembros, carga y `AsignarEvaluadoresPanel` (`HU 6.1` / `HU 6.2`) | `permission="comites:gestionar"` (`tienePermiso`) | `GestionComitesEvaluadores` / `GestionAsignacionesEvaluacion` |
| `/comites` (`comites-view.tsx` + `excepcion-evaluador-unico-panel.tsx`) | Contenedor y consulta de excepción (`GET .../excepcion-evaluador-unico`) | `anyOf={["comites:gestionar", "asignaciones:autorizar_excepcion"]}` (`tieneAlgunPermiso`) | `ConsultaExcepcionEvaluadorUnico` |
| `/comites` (`excepcion-evaluador-unico-panel.tsx`) | Formulario, modal de confirmación y envío (`POST .../excepcion-evaluador-unico`, `HU 6.3`) | `permission="asignaciones:autorizar_excepcion"` (`tienePermiso`) | `AutorizacionExcepcionEvaluadorUnico` |

- **Alternativa considerada:** crear un nuevo wrapper `EvaluationPermissionGate`. **Descartada** por YAGNI: `PermissionGate` ya implementa exactamente `permission` y `anyOf` sobre `session.user.permissions`.

### D2 — Mantener intactos los archivos compartidos de navegación y guardas

- `middleware.ts`, `topbar.tsx`, `evaluacion-subnav.tsx`, `permission-gate.tsx`, `permissions.ts` y `role-gate.tsx` permanecen **sin modificaciones**.
- **Justificación:** ninguno filtra por roles fijos ni bloquea roles personalizados OCP; mantenerlos intactos evita conflictos de merge con otros integrantes y respeta el principio de cambio mínimo.
- **Navegación cruzada para perfiles OCP parciales:** dado que **Evaluación y Comité** en `topbar.tsx` enlaza a `/rubricas`, un usuario que solo posea `comites:gestionar` o `asignaciones:autorizar_excepcion` aterrizará en `/rubricas`. Tanto `EvaluacionSubnav` (siempre visible con ambas pestañas) como un enlace directo `<Link href="/comites">` dentro del aviso de acceso restringido en `rubricas-view.tsx` (y su simétrico `<Link href="/rubricas">` en `comites-view.tsx`) le permiten ir a su vista autorizada en un clic sin tocar `topbar.tsx`.

### D3 — Consulta y autorización separadas en `ExcepcionEvaluadorUnicoPanel`

- Actualmente `ExcepcionEvaluadorUnicoPanel` solo implementa `POST .../excepcion-evaluador-unico`, mientras que `GET .../excepcion-evaluador-unico` solo se ejecutaba dentro de `AsignarEvaluadoresPanel` (restringido a `comites:gestionar`).
- Para alinear 1:1 con `ConsultaExcepcionEvaluadorUnico` (`comites:gestionar` OR `asignaciones:autorizar_excepcion`):
  - En `comites-view.tsx`, `ExcepcionEvaluadorUnicoPanel` se monta bajo `<PermissionGate anyOf={["comites:gestionar", "asignaciones:autorizar_excepcion"]}>`.
  - Dentro de `excepcion-evaluador-unico-panel.tsx`, se incorpora una acción explícita **Consultar Estado** (junto al campo `Identificador de Postulación (UUID)`) que llama a `obtenerExcepcionEvaluadorUnico(postulacionId)`:
    - `200 OK`: muestra la tarjeta resumen con `id`, `postulacionId`, `usuarioAutorizadorId`, `fechaAutorizacion` y `justificacion`.
    - `404` (`EXCEPCION_NO_ENCONTRADA`): muestra un estado informativo neutro (*"Sin Excepción de Evaluador Único registrada para esta postulación — rige el mínimo estándar de 2 evaluadores."*), nunca un `<ProblemAlert />` rojo.
    - Otros errores (`403`, `503`, etc.): muestra `<ProblemAlert />` sin limpiar los campos del formulario.
  - El bloque de captura de justificación, botón **Autorizar Excepción de Evaluador Único** y `<Modal>` de confirmación se envuelven en `<PermissionGate permission="asignaciones:autorizar_excepcion">` (y el encabezado retira `"Exclusivo Dirección"` y el badge `"Rol: Dirección"`).
  - En `asignar-evaluadores-panel.tsx`, se preserva la consulta conjunta `Promise.allSettled([obtenerAsignacionesPorPostulacion, obtenerExcepcionEvaluadorUnico])`, el manejo neutro de `404` y la sincronización en vivo con `excepcionRecienAutorizada` (actualizando únicamente el comentario obsoleto que mencionaba `DIRECCION`).

### D4 — Validación de catálogos auxiliares (`MS-PRG`) y degradación limpia a UUID manual

- En `rubricas-view.tsx` y `comites-view.tsx`, el `useEffect` que carga `cargarProgramasAuxiliares()` y `cargarConvocatoriasAuxiliares()` pasa de depender de `esCoordinador` a depender de `puedeGestionarRubricas` y `puedeGestionarComites` respectivamente.
- Si el usuario tiene `rubricas:gestionar` o `comites:gestionar` pero no posee `programas:leer` ni `convocatorias:leer`, `catalogos-auxiliares.service.ts` absorbe el `403` devolviendo `[]` (conservando convocatorias abiertas de `ms-postulaciones` si están disponibles). Todos los formularios (`CrearRubricaModal`, `ClonarRubricaModal`, `CrearComiteModal`, buscador de `ComitesView`) ya cambian automáticamente al `<input>` manual de UUID cuando `programas.length === 0` o `convocatoriasFiltradas.length === 0`, y ofrecen el botón manual en cualquier momento.

### D5 — Lenguaje ubicuo y limpieza de referencias a roles fijos

- Se remueve el import de `formatearNombreRol` de `rubricas-view.tsx`, `comites-view.tsx` y `excepcion-evaluador-unico-panel.tsx`.
- Se reemplazan todos los avisos visibles por copy claro en español del dominio sin roles hardcodeados ni términos técnicos (`PBAC`, `claim`, `DTO`, `Guid`, `payload`, `null`):
  - En `rubricas-view.tsx`:
    - Sin permisos de lectura: *"Acceso restringido"* + explicación neutra sobre falta de permisos para consultar o administrar Rúbricas de Evaluación (con enlace a `/comites` si posee `comites:gestionar` o `asignaciones:autorizar_excepcion`).
    - Solo lectura (`evaluaciones:calificar` sin `rubricas:gestionar`): *"Modo de solo lectura: puedes consultar los criterios, pesos porcentuales y escalas de la Rúbrica de Evaluación, sin acciones de edición ni publicación."*
    - Pie del KPI de Criterios: mostrar `"Edición habilitada"` únicamente si `puedeGestionarRubricas && esEditable`; en caso contrario `"Modo solo lectura"`.
  - En `comites-view.tsx`:
    - Sin permisos (`!puedeGestionarComites && !puedeAutorizarExcepcion`): *"Acceso restringido"* + explicación neutra (con enlace a `/rubricas` si posee `rubricas:gestionar` o `evaluaciones:calificar`).
    - Solo autorización de excepción (`puedeAutorizarExcepcion && !puedeGestionarComites`): aviso informativo neutro indicando que el panel de **Excepción de Evaluador Único** está habilitado de forma independiente por identificador de postulación.
  - En `excepcion-evaluador-unico-panel.tsx`:
    - Eyebrow: `"RF-06 · HU 6.3"` (se retira `· Exclusivo Dirección`).
    - Título: `"Excepción de Evaluador Único"`.
    - Badge contextual por capacidad (sin roles): `"Consulta y autorización"` si posee `asignaciones:autorizar_excepcion`, o `"Solo consulta"` si únicamente posee `comites:gestionar`.

## Risks / Trade-offs

- **[Sesión con token previo a un cambio de permisos en Keycloak/ms-plt]** → `PermissionGate` actúa como control preventivo de interfaz; ante cualquier revocación en servidor, `ms-postulaciones` responde `403 PERMISO_DENEGADO` y `<ProblemAlert />` lo presenta sin cerrar modales ni perder datos del formulario.
- **[Usuario con permisos parciales sin `programas:leer` / `convocatorias:leer` genera `403` silenciosos hacia `MS-PRG`]** → `catalogos-auxiliares.service.ts` captura dichos errores y activa automáticamente la entrada manual de UUID sin afectar la operatividad ni mostrar alertas falsas.
- **[Precedencia interna de `PermissionGate` si se pasan `permission` y `anyOf` a la vez]** → En `permission-gate.tsx`, `if (permission)` precede a `else if (anyOf)`. Cada uso en `/rubricas` y `/comites` pasará estrictamente una sola prop (`permission` o `anyOf`, nunca ambas).
- **[Aterrizaje en `/rubricas` desde Topbar para un usuario que solo tiene permisos de `/comites`]** → Mitigado manteniendo ambas pestañas activas en `EvaluacionSubnav` y agregando un enlace directo a `/comites` dentro del aviso de acceso restringido de `/rubricas`.

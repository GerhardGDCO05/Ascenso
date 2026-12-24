# Design

## Context

Estado observado en el código y en los contratos reales (ver `proposal.md` para la motivación):

- **Módulos afectados** (`frontend/src/components/`): `rubricas/` (5 archivos), `comites/` (5), `evaluaciones/` (6), `conflictos-interes/` (5) y `evaluacion/` (solo `evaluacion-subnav.tsx`). Hoy usan campos de texto o `<select>` con botones `"Ingresar UUID manual"`, validan con `esGuidValido` y muestran identificadores con `truncarGuid`.
- **Códigos y jerga visibles**: eyebrows con `RF-06`/`RF-07`/`HU 6.x`/`HU 7.x`, estados crudos en subtítulos y mensajes (`BORRADOR`, `PUBLICADA`, `BLOQUEADA`, `EN_EVALUACION`) y `UUID` en etiquetas, placeholders y validaciones. Ya existen mapas de etiquetas reutilizables: `badgeEstadoAsignacion` / `badgeEstadoEvaluacion` (`evaluaciones-utils.ts`), `badgeEstadoSeguimientoConflicto` (`conflictos-utils.ts`), el mapa de estados de postulación en `components/postulante/postulante-formatters.ts` y `problem-details.ts`.
- **Catálogos auxiliares** (`lib/api/ms-pos/catalogos-auxiliares.service.ts`): `cargarProgramasAuxiliares` (hasta 100 programas) y `cargarConvocatoriasAuxiliares` (`ms-prg` + respaldo `convocatorias/abiertas`) ya degradan a lista vacía ante cualquier error.
- **Listado de postulaciones del equipo** (`listarPostulacionesEquipo` → `GET /api/v1/postulaciones`): exige `postulaciones:leer_todas` o `postulaciones:revisar_documentos` (otro usuario recibe `403`). `busqueda` coincide en backend con código, nombres, apellidos y número de documento. La respuesta incluye `nombrePostulante`, `documentoIdentidad` y `correoPostulante` (PII).
- **Usuarios internos** (`listarUsuariosInternos` → `GET /api/v1/usuarios-internos` en `ms-plt`): exige `usuarios:asignar_roles`, **no tiene parámetro de texto** (solo `estado`, `codigoRol`, `programaId`, página, `tamanoPagina` ≤ 100) y el resumen no trae `keycloakSubjectId`; este solo llega con `obtenerUsuarioInternoPorId`. `ms-postulaciones` identifica a las personas por `keycloakSubjectId` (así lo usa hoy `asignar-delegacion-modal.tsx`, que ya implementa una caché de detalles).
- **Topbar** (`components/layout/topbar.tsx`): el `<nav>` de escritorio es `hidden … overflow-hidden 2xl:flex` con `min-w-0`; al exceder el ancho los ítems finales se recortan sin aviso. `Evaluación y Comité` declara `permisosVisibilidad`, pero el filtro solo lo aplica cuando `soloExterno` es verdadero.
- **Componentes UI**: `Modal` usa `overflow-hidden` + cuerpo `overflow-y-auto`; cualquier lista flotante dentro de un modal quedaría recortada si fuese `absolute`.
- **Cliente HTTP**: `apiGet` acepta `signal` (`AbortSignal`), lo que permite cancelar consultas obsoletas.

## Goals / Non-Goals

**Goals:**
- Eliminar de la interfaz visible todo código interno, estado crudo y los términos `UUID`/`GUID`/`DTO` en los cuatro módulos y `evaluacion/`.
- Reemplazar la entrada manual de identificadores por búsqueda con autocompletado en vivo reutilizando endpoints existentes, con degradación limpia cuando el catálogo no esté disponible.
- Corregir el recorte del Topbar y ajustar la visibilidad de **Evaluación y Comité** por permisos.
- Mantener evaluación ciega: ningún dato personal del postulante en selectores, historiales ni almacenamiento local.

**Non-Goals:**
- Cualquier cambio en `Apps/services/` (incluido un futuro `GET /api/v1/rubricas` o un parámetro de búsqueda en `ms-plt`), `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local` o módulos de otros integrantes.
- Nuevas dependencias npm (por ejemplo `downshift`, `cmdk`, `@floating-ui`).
- Rediseñar flujos, permisos o rutas (`middleware.ts` no cambia) ni modificar los textos de errores RFC 7807 más allá de retirar jerga.
- Búsqueda global de rúbricas en base de datos: la búsqueda por nombre se limita al historial local del navegador.

## Decisions

### D1. `ComboboxBuscable` genérico en `components/ui/`, sin dependencias
Se crea `frontend/src/components/ui/combobox-buscable.tsx` como componente controlado y genérico (`opciones`, `valor`, `onSeleccionar`, `etiqueta`/`detalle` por opción, `cargando`, `textoSinResultados`, `onBuscar` opcional para búsqueda remota, `deshabilitado`, `ariaLabel`).
- Un único `<input>` con patrón ARIA *combobox* (`role="combobox"`, `aria-expanded`, `aria-controls`, `aria-activedescendant`; lista `role="listbox"` con `role="option"`).
- Abre al enfocar y al escribir; filtra en vivo normalizando mayúsculas y tildes; `ArrowDown`/`ArrowUp` mueven la opción activa, `Enter` elige (con `preventDefault` para no enviar el formulario), `Escape` cierra conservando el texto; botón limpiar (`X` de `lucide-react`) que devuelve el foco; cierre por `mousedown` fuera.
- **La lista se renderiza con `createPortal` en `document.body` y posición `fixed`** calculada desde el rectángulo del campo (recalculada en `scroll`/`resize`) con `z-index` superior al de `Modal`. *Alternativa descartada*: lista `absolute`, que se recorta dentro de `Modal`/`Drawer` por su `overflow`. El clic fuera trata la lista portal como parte del componente.
- Ubicación en `components/ui/` (kit común) y no en `evaluacion/`, porque es agnóstico del dominio; los selectores de dominio sí viven en `components/evaluacion/`.

### D2. Selectores de dominio en `components/evaluacion/`
Capas finas sobre `ComboboxBuscable`, todas con el mismo contrato (`valorId`, `onCambiar(id | "")`, `deshabilitado`, etiqueta visible):
- `SelectorPrograma` y `SelectorConvocatoria`: reciben las listas de `cargarProgramasAuxiliares`/`cargarConvocatoriasAuxiliares` (ya cargadas por la vista) y filtran en cliente por `nombre` o `codigo`; la convocatoria se restringe al `programaBecaId` elegido. Si la lista está vacía o la carga falló, muestran un aviso breve y activan un campo discreto de **referencia** (en español natural). Mientras haya opciones no se muestra ningún botón de entrada manual (se retiran `"Ingresar UUID manual"` / `"UUID manual"` en `crear-rubrica-modal`, `clonar-rubrica-modal`, `crear-comite-modal` y `comites-view`).
- `SelectorPostulacion` (D3) y `SelectorUsuarioInterno` (D4).
- Se elimina la duplicación de la lógica `modoManual*` de cada modal moviéndola a estos selectores; la validación de formato permanece (con `esGuidValido` internamente) pero los mensajes visibles hablan de "referencia" o de "elige … de la lista".

### D3. `SelectorPostulacion` *best-effort* y confidencial
- Fuente: `listarPostulacionesEquipo({ busqueda, convocatoriaId?, estado?, tamanioPagina: 10 })`. Se agrega de forma **aditiva** un parámetro opcional `signal?: AbortSignal` (y se pasa a `apiGet`) en `revision-postulaciones.service.ts`; sin él, el selector igualmente descarta respuestas obsoletas con un contador de peticiones.
- Debounce de ~275 ms al escribir y consulta inmediata (término vacío) al enfocar; cada nueva consulta aborta la anterior (`AbortController`) y una respuesta tardía nunca reemplaza a la última.
- **Mapeo inmediato a un tipo mínimo** `OpcionPostulacion { id, codigoPostulacion, estado, fechaEnvio, convocatoriaId }`; `nombrePostulante`, `documentoIdentidad` y `correoPostulante` se descartan en el propio mapeo y nunca llegan al estado de React, al historial ni al DOM. La opción muestra código, estado legible (reutilizando el mapa de `postulante-formatters.ts`) y fecha formateada.
- Riesgo residual: el backend también coincide por nombre/documento. Mitigación en cliente: el campo rotula "Código de postulación", solo envía términos con caracteres de código (`[A-Za-z0-9-]`, mínimo 2) y nunca muestra por qué coincidió una fila.
- Degradación: ante `403`/`503`/red, el selector pasa a **modo referencia**: campo de texto "Referencia de la postulación" + chips del historial reciente (`ascenso.evaluaciones.supervision.historial.v1`, extendido de forma retrocompatible con un `codigoPostulacion` opcional) y un aviso breve no bloqueante. El estado `403` se recuerda durante la sesión del componente para no reintentar en cada pulsación.
- Se aplica en `asignar-evaluadores-panel.tsx`, `excepcion-evaluador-unico-panel.tsx`, `supervision-evaluaciones-panel.tsx` y `declarar-conflicto-modal.tsx` (modo Coordinador; el modo Evaluador conserva la postulación precargada).
- El panel de supervisión pasa de pedir un identificador a **elegir una postulación**; el botón contextual "Declarar conflicto" sigue dependiendo de que exista una postulación consultada.

### D4. `SelectorUsuarioInterno` y resolución de personas
- Dado que `ms-plt` no ofrece búsqueda por texto y limita a 100 por página, el catálogo se carga **una vez** por apertura de modal (`estado: "Activo"`, `tamanoPagina: 100`, opcionalmente `codigoRol`) y el filtrado por **nombre, apellido o correo** es en cliente. Si hay más páginas, se avisa con una nota discreta de que la lista está acotada.
- Al elegir un usuario se resuelve `keycloakSubjectId` con `obtenerUsuarioInternoPorId`, usando una **caché en memoria** (`Map` por módulo/sesión, igual que `cacheDetalleUsuarioRef` actual extraída a un hook `useDirectorioUsuarios`) y protección contra condiciones de carrera con contador de peticiones/`AbortController`. Se prohíbe persistir esta caché en `localStorage`.
- La misma caché alimenta `nombrePorSubjectId` para mostrar nombres en la ficha del comité (Jefatura), tabla de miembros, carga de evaluadores y asignaciones; si el identificador no está resuelto se muestra una referencia acotada (`truncarGuid`), nunca el texto "UUID".
- Degradación (`403` por falta de `usuarios:asignar_roles`, error o lista vacía): aviso breve no bloqueante y campo manual **"Identificador de la persona"** validado en cliente. `crear-comite-modal` conserva **"Usar mi usuario actual"**; con ello el nombre de la sesión (`session.user.name`) se registra en la caché para mostrar la Jefatura propia.
- Aplica a `crear-comite-modal.tsx` (Jefatura), `agregar-miembro-modal.tsx` (Evaluador Interno; el Externo conserva su flujo) y `asignar-delegacion-modal.tsx` (reutilizando el directorio y la exclusión del declarante).

### D5. Historiales locales sin PII
- Rúbricas: clave `ascenso.rubricas.historial.v1`; comités: `ascenso.comites.historial.v1`. Elementos `{ id, nombre, programaNombre, convocatoriaNombre, fecha }`, máximo 12, deduplicados por `id`, validados al leer (descarta entradas malformadas) y con `try/catch` ante almacenamiento bloqueado. Utilidades en `components/evaluacion/historial-local.ts`.
- El historial en memoria de `rubricas-view.tsx` (`historialReciente: RubricaDto[]`) y `comites-view.tsx` (`historialComites`) se sustituye por estos historiales; se registra al **crear, clonar o abrir** una rúbrica y al crear/consultar un comité. Los nombres de programa/convocatoria se obtienen de los catálogos auxiliares cuando existen o se conservan los últimos conocidos.
- **Rúbricas — límite documentado**: no existe `GET /api/v1/rubricas` de listado; la búsqueda "por nombre" opera solo sobre el historial local del navegador. Una rúbrica fuera del historial se abre pegando su referencia en el mismo campo. La búsqueda global en base de datos queda sujeta a un futuro endpoint de listado en `ms-postulaciones` (fuera de esta fase).
- `localStorage` solo guarda datos no sensibles (nunca tokens ni PII), compatible con la prohibición del estándar frontend.

### D6. Comités: búsqueda por Programa + Convocatoria y modo "Por referencia de comité"
- El flujo principal de `comites-view.tsx` usa `SelectorPrograma` + `SelectorConvocatoria` → `GET …/comites-evaluadores/programas/{pId}/convocatorias/{cId}` (contrato existente). Un segundo `ComboboxBuscable` sugiere comités del historial local por nombre de comité, programa o convocatoria.
- El modo alterno pasa a llamarse **"Por referencia de comité"** (consulta `GET …/comites-evaluadores/{id}`), sin las palabras `UUID`/`GUID`.

### D7. Lenguaje ubicuo y estados legibles de forma centralizada
- Nuevo `components/evaluacion/etiquetas-dominio.ts` con funciones puras `etiquetaEstadoRubrica`, `etiquetaEstadoAsignacion`, `etiquetaEstadoEvaluacion`, `etiquetaEstadoPostulacion` (reutiliza el mapa existente), `etiquetaEstadoSeguimientoConflicto`, `etiquetaTipoMiembro` y la constante `EYEBROW_EVALUACION_COMITE = "Evaluación y Comité"`. Los `badge*` existentes delegan en ellas para no duplicar textos. Cualquier estado desconocido se muestra con un fallback legible (`"En evaluación"` desde `EN_EVALUACION`, capitalizando y reemplazando `_`), nunca crudo.
- Todos los `<option>` de filtros usan estas etiquetas; los valores enviados al backend siguen siendo los códigos `UPPER_SNAKE` (contrato 1:1 sin cambios).
- Eyebrow uniforme en todos los `Modal`/`Drawer`/paneles; los títulos pierden sufijos de código (p. ej. `"Confirmación de publicación · RF-07"` → título limpio). Comentarios de código con `RF-`/`HU ` no son visibles y quedan fuera del criterio.
- **Definición operativa del criterio de auditoría "visible"**: literales de cadena, JSX de texto y atributos de presentación (`eyebrow`, `title`, `subtitle`, `description`, `label`, `placeholder`, `aria-label`, `title`, `<th>`, `<option>`, mensajes de validación y éxito). Quedan excluidos comentarios, nombres de tipos (`RubricaDto`), identificadores (`esGuidValido`, `truncarGuid`), claves de `localStorage` y literales de contrato enviados al backend.

### D8. Topbar con menú `Más ▾`
- Se elimina `overflow-hidden` del `<nav>` de escritorio (corta cualquier desplegable) y se calcula en cliente cuántos ítems caben: un `ResizeObserver` observa el contenedor flexible y una fila de medición oculta (`aria-hidden`, `invisible`, fuera de flujo) provee el ancho de cada ítem; los que no caben pasan al menú **Más**. El ítem activo siempre permanece visible (si no cabe, intercambia lugar con el último visible).
- El ancho disponible ya descuenta logo y bloque de sesión porque el `nav` es `flex-1 min-w-0`; la navegación de escritorio se habilita desde `xl` (en lugar de `2xl`) y el menú móvil existente se mantiene por debajo de `xl`. El portal del Postulante conserva su breakpoint `md` y no usa `Más`.
- El menú `Más` es un `button` con `aria-haspopup="menu"`/`aria-expanded` y un panel con `role="menu"`; cierra con clic fuera, `Escape` (devolviendo el foco al botón) y al navegar (efecto sobre `pathname` y `onClick` de cada enlace); flechas `ArrowDown`/`ArrowUp` mueven el foco entre elementos. Reutiliza los estilos del ítem activo y los iconos de `lucide-react` (`ChevronDown`).
- **Evaluación y Comité**: en el `filter` se añade `if (item.label === "Evaluación y Comité" && permissions.length > 0) return tieneAlgunPermiso(permissions, PERMISOS_EVALUACION_COMITE)`. Con `permissions.length === 0` el comportamiento actual se conserva. Cambio mínimo y aditivo: no se tocan `middleware.ts`, rutas ni ítems de otros integrantes (el orden y las etiquetas de `NAV_ITEMS` no cambian).

### D9. Alcance de archivos y aislamiento
Solo `frontend/src/`. Únicas ediciones sobre archivos compartidos y de otros dominios: `topbar.tsx` (D8) y un parámetro opcional `signal` aditivo en `revision-postulaciones.service.ts` (y, si hace falta, en `usuarios-internos.service.ts`); ambas retrocompatibles. Ningún test de backend ni configuración se toca.

## Risks / Trade-offs

- **[Fuga de PII por el listado de postulaciones]** El DTO trae nombre/documento/correo → Mapeo inmediato a un tipo mínimo, prueba de auditoría estática (`nombrePostulante`, `documentoIdentidad`, `correoPostulante` sin referencias en los 4 módulos) y revisión manual del selector.
- **[Coincidencia por nombre/documento en el backend]** Un término como un apellido podría filtrar filas aunque no se muestre → Rotular el campo como "código", limitar caracteres enviados y no resaltar el motivo de coincidencia; riesgo residual aceptado y documentado.
- **[Catálogo de usuarios sin búsqueda ni permiso]** `ms-plt` exige `usuarios:asignar_roles` y no filtra por texto → El autocompletado será efectivo solo para perfiles con ese permiso; el resto usa campo manual y mantiene "Usar mi usuario actual". Se pide a futuro un endpoint de directorio en `ms-plt` (fuera de alcance).
- **[Directorio acotado a 100 usuarios]** → Nota discreta cuando `totalElementos > 100` y respaldo manual.
- **[Lista flotante en portal sobre `Modal`/`Drawer`]** Gestión de foco, scroll y `z-index` → Posicionamiento recalculado en `scroll`/`resize`, `z-index` explícito superior al modal y verificación manual en los tres modales/drawers que anidan selectores.
- **[Medición de ítems del Topbar]** Un cálculo incorrecto reintroduciría recortes → Fila de medición oculta, recalculo en `ResizeObserver` y al cambiar la lista de ítems; el hamburguesa móvil queda como red de seguridad.
- **[Historial local obsoleto]** Una rúbrica o comité del historial puede haber sido eliminada o renombrada → Al abrir se vuelve a consultar el backend; ante `404` se elimina la entrada y se informa.
- **[Rama y trazabilidad]** El cambio no sigue la convención `[ID-Cambio]-[Integrante]-[Microservicio]` por indicación explícita del solicitante; la rama `refactor/fe-pulido-evaluacion-comite` debe crearse desde `origin/develop` antes de implementar (regla del proyecto) y los PRs apuntan a `develop`.
- **[Cobertura automatizada]** `frontend/` no tiene pruebas ni CI propios; la verificación se apoya en `typecheck`, `lint`, `build`, auditoría estática y verificación manual descrita en `tasks.md`.

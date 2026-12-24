# Proposal

## Why

Los módulos de **Evaluación y Comité** (`/rubricas`, `/comites`, `/evaluaciones`, `/conflictos-interes`) ya cubren el flujo funcional, pero la interfaz expone al usuario final jerga interna y obliga a operar con identificadores técnicos:

- **Códigos internos visibles**: eyebrows y títulos con `RF-06`, `RF-07`, `HU 6.1`, `HU 6.2`, `HU 6.3`, `HU 7.1`, `HU 7.3`, `RN-PLT-02`; estados crudos (`BORRADOR`, `PUBLICADA`, `BLOQUEADA`, `EN_EVALUACION`) en mensajes, subtítulos y placeholders; y las palabras `UUID` / `GUID` / `DTO` en etiquetas, placeholders, validaciones y botones (`"Ingresar UUID manual"`).
- **Entrada manual de identificadores**: para consultar una rúbrica, un comité, una postulación o designar Jefatura, evaluadores y delegados, la persona debe pegar un identificador. No existe búsqueda por nombre o código legible, aunque los catálogos (`ms-prg`, `ms-plt`) y el listado de postulaciones del equipo (`ms-postulaciones`) ya están expuestos.
- **Recorte silencioso de la barra superior**: en `topbar.tsx` el `<nav>` de escritorio usa `overflow-hidden`; con muchos permisos (p. ej. un Coordinador con 12 permisos) los ítems sobrantes (como **Administración**) desaparecen sin aviso. Además, **Evaluación y Comité** no aplica `permisosVisibilidad` cuando existen permisos, por lo que se muestra a usuarios internos sin ningún permiso de evaluación.

Se corrige ahora, antes de seguir ampliando el módulo, porque estos defectos afectan la demostración y la confidencialidad percibida (evaluación ciega) y no requieren cambios de backend.

## What Changes

- **Lenguaje ubicuo estricto** en `components/rubricas/`, `components/comites/`, `components/evaluaciones/`, `components/conflictos-interes/` y `components/evaluacion/`:
  - Eyebrow uniforme **"Evaluación y Comité"** y títulos limpios en vistas, modales, drawers y paneles; cero `RF-`, `HU `, `RN-`, `DEC-` visibles.
  - Estados `UPPER_SNAKE` visibles reemplazados por etiquetas en español natural (`Borrador`, `Publicada`, `Bloqueada`, `En evaluación`, etc.), incluidos los `<option>` de filtros.
  - Cero apariciones visibles de `UUID`, `GUID` y `DTO` (etiquetas, placeholders, `<th>`, botones, validaciones y mensajes de error).
- **Búsqueda con autocompletado en vivo** mediante un componente base `ComboboxBuscable` (campo único, lista flotante al enfocar/escribir, filtrado en vivo, teclado `ArrowUp`/`ArrowDown`/`Enter`/`Escape`, botón de limpiar, cierre al hacer clic fuera; sin paquetes npm nuevos), aplicado a:
  - **Programas de Beca y Convocatorias** (`/rubricas`, `/comites`, `/conflictos-interes`): por nombre o código sobre los catálogos auxiliares existentes; se retiran los botones `"Ingresar UUID manual"` / `"UUID manual"` mientras el catálogo cargue opciones y la entrada manual discreta solo aparece si `ms-prg` falla o responde vacío.
  - **Postulaciones** (asignar evaluadores, Excepción de Evaluador Único, supervisión de evaluaciones y declaración de conflicto en modo Coordinador): nuevo `SelectorPostulacion` *best-effort* sobre `GET /api/v1/postulaciones`, por **código de postulación**, sin exponer nombre ni datos personales del postulante; degradación limpia ante `403`/error.
  - **Usuarios internos** (Jefatura, Evaluadores, Delegados): autocompletado por nombre, apellido o correo sobre `ms-plt`, resolviendo `keycloakSubjectId` con caché en memoria; tablas de miembros/carga muestran el nombre cuando está resuelto.
  - **Comités Evaluadores**: búsqueda prioritaria por Programa de Beca + Convocatoria, historial local por **nombre del comité** y modo alterno *"Por referencia de comité"*.
  - **Rúbricas de Evaluación**: **"Buscar rúbrica por nombre o referencia"** respaldado por historial local *best-effort* (sin PII) que también acepta una referencia directa.
- **Topbar**: contenedor de escritorio ajustado, menú desplegable **`Más ▾`** accesible por teclado/clic para ítems sobrantes (sin recorte silencioso) y `permisosVisibilidad` aplicado a **Evaluación y Comité** cuando `permissions.length > 0`.
- **Sin cambios de contrato**: no hay nuevos endpoints, backend ni paquetes. La búsqueda global de rúbricas en base de datos queda diferida a un futuro `GET /api/v1/rubricas` en `ms-postulaciones`.

## Capabilities

### New Capabilities

Ninguna. Todo el comportamiento nuevo se integra en las capacidades frontend existentes.

### Modified Capabilities

- `frontend/gestion-rubricas`: creación y consulta por nombre o referencia con autocompletado de Programa de Beca/Convocatoria e historial local; lenguaje ubicuo y estados legibles.
- `frontend/gestion-comites`: conformación y consulta por nombre; selectores de Postulación y de Usuarios Internos (Jefatura/Evaluadores); asignación y Excepción de Evaluador Único sin identificadores manuales; lenguaje ubicuo.
- `frontend/gestion-evaluaciones`: supervisión por código de postulación con autocompletado sin PII; lenguaje ubicuo y estados legibles en filtros e indicadores.
- `frontend/gestion-conflictos-interes`: declaración de Coordinador y filtro de convocatoria con autocompletado; asignación de Autoridad Delegada con búsqueda por nombre/correo; lenguaje ubicuo.
- `frontend/bootstrap-nextjs`: componente de búsqueda con autocompletado accesible del sistema de diseño y comportamiento del Topbar (menú `Más` y visibilidad por permisos de **Evaluación y Comité**).

## Impact

- **Alcance 100 % `frontend/`.** Sin cambios en `Apps/services/`, `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/` ni `.env.local`.
- **Código afectado (planificado)**: `frontend/src/components/{rubricas,comites,evaluaciones,conflictos-interes,evaluacion}/`, nuevos selectores en `frontend/src/components/evaluacion/`, utilidades de historial local y estados legibles, y un ajuste mínimo y aditivo en `frontend/src/components/layout/topbar.tsx`. La lista exacta de archivos está en `tasks.md`.
- **Servicios reutilizados (sin modificar contratos)**: `cargarProgramasAuxiliares`, `cargarConvocatoriasAuxiliares`, `listarPostulacionesEquipo`, `listarUsuariosInternos`, `obtenerUsuarioInternoPorId`, `GET .../comites-evaluadores/programas/{programaBecaId}/convocatorias/{convocatoriaId}`.
- **Privacidad**: el listado de postulaciones del equipo devuelve nombre, documento y correo del postulante; el selector debe descartarlos al mapear y nunca renderizarlos ni persistirlos (evaluación ciega).
- **Trazabilidad**: nombre del cambio indicado explícitamente por el usuario (`fe-pulido-evaluacion-comite`); no sigue la convención `[ID-Cambio]-[Integrante]-[Microservicio]` de `openspec/config.yaml`. Rama de trabajo prevista: `refactor/fe-pulido-evaluacion-comite`, a crear desde la última `origin/develop`.

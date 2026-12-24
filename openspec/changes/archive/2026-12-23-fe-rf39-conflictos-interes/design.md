# Design

## Context

El portal web de **Plataforma ASCENSO** (`frontend/`) opera con Next.js 15 App Router, React 19, TypeScript estricto (`strict: true`, `noUncheckedIndexedAccess: true`), Tailwind CSS v4 y Auth.js v5 BFF + Keycloak, comunicándose con los microservicios exclusivamente mediante `@/lib/api/client` hacia `/api/proxy/<clave>/...`. Los módulos del bloque **Evaluación y Comité** (`/rubricas`, `/comites` y `/evaluaciones`) ya funcionan bajo autorización PBAC estricta (`PermissionGate`, `tienePermiso`, `tieneAlgunPermiso`), comparten `EvaluacionSubnav` y `Topbar`, y siguen el sistema visual *Ascenso Higher Ed Portal* con el kit `frontend/src/components/ui/`.

En `Apps/services/ms-postulaciones/`, `ConflictosInteresController` (`api/v1`) ya implementa de forma completa el ciclo de vida de Conflictos de Interés (`RF-39`: HU 39.1 y HU 39.2) bajo 4 políticas PBAC reales:
- `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`RegistroConflictoInteres`: requiere `evaluaciones:calificar` o `comites:gestionar`).
- `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConsultaConflictosInteresPostulacion`: requiere `evaluaciones:calificar` o `conflictos_interes:gestionar`; si el usuario solo tiene `evaluaciones:calificar`, el backend filtra automáticamente sus propios conflictos; si tiene `conflictos_interes:gestionar`, devuelve todos los conflictos de esa postulación).
- `GET /api/v1/conflictos-interes?convocatoriaId&estadoSeguimiento&pagina&tamano` (`ListadoAlertasConflictosInteres`: requiere `conflictos_interes:gestionar`, paginado `pagina >= 1`, `tamano` en `[1, 100]`).
- `POST /api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` (`GestionDelegacionConflictoInteres`: requiere `conflictos_interes:gestionar` y bloquea con `403 CONFLICTO_INTERES_DECISOR` al usuario declarante o a cualquier usuario que también tenga conflicto sobre esa postulación).

Este diseño define la arquitectura 100 % frontend para consumir esos 4 endpoints sin modificar ningún microservicio backend ni añadir dependencias externas.

## Goals / Non-Goals

**Goals:**
- Alinear 1:1 los contratos TypeScript y el nuevo servicio `conflictos-interes.service.ts` con `ConflictosInteresController`, `ConflictoInteresDto` y los enums reales de `ms-postulaciones` (`RolConflicto`, `EstadoSeguimientoConflictoInteres`, `TipoDelegado`).
- Integrar de manera natural en `/evaluaciones` la declaración irreversible de conflicto de interés para evaluadores (**Mis Asignaciones** y `CalificacionDrawer`, con `rolDeclarante: "EVALUADOR"`), el refresco automático de ambas bandejas tras declarar, la consulta bajo demanda **"Ver conflicto"** sin N+1 en asignaciones `REASIGNADA_POR_CONFLICTO`, y el acceso contextual **"Declarar conflicto"** (`rolDeclarante: "COORDINADOR"`) en `SupervisionEvaluacionesPanel`.
- Implementar la pantalla `/conflictos-interes` 100 % PBAC (sin Stitch, siguiendo *Ascenso Higher Ed Portal* y `components/ui/`) con bloque de declaración de coordinador (`comites:gestionar`), bandeja paginada de alertas con 4 `KpiCard` resilientes (`Promise.allSettled`), filtros *best-effort* de convocatoria y estado, drawer de detalle sin PII ni `ipOrigen`, y modal de asignación de Autoridad Delegada con catálogo *best-effort* desde `ms-plt` y respaldo manual.
- Integrar `/conflictos-interes` de forma mínima y aditiva en `middleware.ts`, `evaluacion-subnav.tsx` y `topbar.tsx` con prioridad de entrada `/rubricas` → `/comites` → `/evaluaciones` → `/conflictos-interes`.
- Mapear explícitamente todos los códigos de error RFC 7807 de registro y delegación a mensajes claros en español natural, manteniendo siempre abiertos los modales ante error con preservación de datos y aplicando lenguaje ubicuo estricto en toda la UI visible.

**Non-Goals:**
- Modificar `Apps/services/ms-postulaciones/` o cualquier otro microservicio (`ms-plt`, `ms-prg`, `ms-becas`, `ms-aud`).
- Modificar `package.json`, `package-lock.json`, `compose.yaml`, `deploy/keycloak/`, `.env.local` o pantallas de otros integrantes.
- Crear flujos de reversión o edición de conflictos (son inmutables/irreversibles por diseño de dominio) o exponer `ipOrigen` o PII del postulante.
- Implementar `RF-09` (consolidación/ranking), `RF-10` (empates/lista de espera) o `RF-31` (notificaciones de comité).

## Decisions

### 1. Contratos TypeScript 1:1 y Capa de Servicio (`frontend/src/lib/api/ms-pos/`)

- **Extensión aditiva en `frontend/src/lib/api/ms-pos/types.ts`:**
  - Enums literales en MAYÚSCULAS verificados 1:1 contra `CodigoEnum.ACodigo()` en `ms-postulaciones`:
    - `RolConflicto = "EVALUADOR" | "COORDINADOR"`
    - `EstadoSeguimientoConflictoInteres = "REEMPLAZADO" | "REEMPLAZO_PENDIENTE" | "DELEGACION_PENDIENTE" | "DELEGADO"`
    - `TipoDelegado = "COORDINADOR" | "DIRECCION"`
  - DTO 1:1 con `ConflictoInteresDto`:
    ```ts
    export interface ConflictoInteresDto {
      id: string;
      postulacionId: string;
      convocatoriaId: string;
      usuarioDeclaranteId: string;
      rolDeclarante: RolConflicto | string;
      motivoJustificado: string;
      fechaDeclaracion: string;
      estadoSeguimiento: EstadoSeguimientoConflictoInteres | string;
      asignacionReasignadaId: string | null;
      asignacionReemplazoId: string | null;
      usuarioReemplazoDelegadoId: string | null;
      tipoDelegado: TipoDelegado | string | null;
      fechaDelegacion: string | null;
      irreversible: boolean;
      version: number;
    }
    ```
  - Contratos de solicitud 1:1 con los records de `ConflictosInteresController`:
    - `RegistrarConflictoInteresRequest = { motivoJustificado: string; rolDeclarante: RolConflicto }` (nunca incluye `ipOrigen`, que el servidor extrae desde la conexión HTTP).
    - `AsignarDelegadoConflictoInteresRequest = { usuarioDelegadoId: string; tipoDelegado: TipoDelegado }`.
- **Nuevo servicio `frontend/src/lib/api/ms-pos/conflictos-interes.service.ts`:**
  - Usa exclusivamente `apiGet` y `apiPost` de `@/lib/api/client` con clave BFF `"postulaciones"` y `encodeURIComponent(...)` para parámetros de ruta:
    - `registrarConflictoInteres(postulacionId, payload)` → `POST api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConflictoInteresDto`).
    - `obtenerConflictosInteresPostulacion(postulacionId)` → `GET api/v1/postulaciones/{postulacionId}/conflictos-interes` (`ConflictoInteresDto[]`).
    - `listarConflictosInteres(params?: { convocatoriaId?: string; estadoSeguimiento?: EstadoSeguimientoConflictoInteres | string; pagina?: number; tamano?: number })` → `GET api/v1/conflictos-interes` (`PaginaPosDto<ConflictoInteresDto>`).
    - `asignarDelegadoConflictoInteres(postulacionId, conflictoId, payload)` → `POST api/v1/postulaciones/{postulacionId}/conflictos-interes/{conflictoId}/delegacion` (`ConflictoInteresDto`).

### 2. Mapeo Explícito de Errores RFC 7807 y Lenguaje Ubicuo Estricto

- **Decisión:** Combinar:
  1. Extensión aditiva de `TITULOS_LEGIBLES_POR_CODIGO` en `frontend/src/lib/api/problem-details.ts` para títulos limpios de los códigos de conflictos de interés.
  2. Función pura `humanizarErrorConflictoInteres(error: unknown): unknown` en `frontend/src/components/conflictos-interes/conflictos-utils.ts` que transforma `ApiProblemError` según su `codigo` en un `ApiProblemError` con `title` y `detail` en español natural claro, eliminando cualquier mención técnica (`UUID`, `GUID`, `HTTP`, códigos internos `RF-39`/`HU`/`RN-POS-06`, nombres de roles fijos), renderizado siempre con `<ProblemAlert ocultarMetadatosTecnicos />`.
- **Tabla completa de mapeo obligatorio (14 códigos reales verificados en `Domain/Excepciones/` y validadores):**

| Código RFC 7807 | HTTP | Operación | Significado en español natural |
| :--- | :---: | :--- | :--- |
| `ROL_DECLARANTE_NO_AUTORIZADO` | 403 | Registro | Tu cuenta no cuenta con el permiso necesario para declarar un conflicto desde esa función. |
| `ROL_DECLARANTE_REQUERIDO` | 422 | Registro | Es necesario indicar expresamente desde qué función declaras el conflicto de interés. |
| `EVALUADOR_SIN_ASIGNACION_VIGENTE` | 422 | Registro | No tienes una asignación vigente sobre esta postulación para declarar un conflicto como evaluador. |
| `POSTULACION_SIN_CONTEXTO_EVALUACION` | 404 | Registro | La postulación indicada no cuenta con un proceso de evaluación registrado en el sistema. |
| `CONFLICTO_INTERES_YA_DECLARADO` | 409 | Registro | Ya registraste previamente un conflicto de interés sobre esta postulación. |
| `CONSOLIDACION_CERRADA` | 409 | Registro | No es posible registrar el conflicto porque la consolidación del ranking de esta postulación ya fue cerrada. |
| `CONFLICTO_CONCURRENCIA` | 409 | Registro / Delegación | Otro cambio se registró al mismo tiempo sobre esta postulación. Actualiza la vista e inténtalo nuevamente. |
| `VALIDACION_FALLIDA` | 400 | Registro / Listado / Delegación | Revisa los datos ingresados: algunos campos obligatorios no cumplen el formato o la longitud permitida. |
| `CONFLICTO_INTERES_NO_ENCONTRADO` | 404 | Delegación | No se encontró el conflicto de interés solicitado para esta postulación. |
| `DELEGACION_YA_ASIGNADA` | 409 | Delegación | Este conflicto de interés ya cuenta con una Autoridad Delegada asignada. |
| `CONFLICTO_NO_REQUIERE_DELEGACION` | 422 | Delegación | Este tipo de conflicto de interés se atiende mediante reemplazo de evaluador y no admite delegación. |
| `DELEGADO_INVALIDO` | 422 | Delegación | La persona seleccionada no es elegible como Autoridad Delegada (debe ser distinta al declarante y no presentar conflicto sobre la postulación). |
| `CONFLICTO_INTERES_DECISOR` | 403 | Delegación | No puedes asignar una Autoridad Delegada sobre una postulación en la que presentas un conflicto de interés declarado. |
| `PERMISO_DENEGADO` | 403 | Todas | Tu cuenta no cuenta con permisos habilitados para completar esta acción. |

- **Regla de preservación en formularios:** Ante cualquier error devuelto por `ms-postulaciones`, `DeclararConflictoModal` y `AsignarDelegacionModal` permanecen abiertos sin limpiar los campos ingresados (`postulacionId`, `motivoJustificado`, `tipoDelegado`, `usuarioDelegadoId`) y muestran `<ProblemAlert error={humanizarErrorConflictoInteres(errorApi)} ocultarMetadatosTecnicos />`.
- **Regla estricta de textos visibles en la UI:** Prohibido incluir códigos internos (`RF-39`, `HU`, `RN-POS-06`, `DEC-xx`), jerga técnica cruda (`UUID`, `GUID`, `DTO`, `payload`, `null`, códigos HTTP) o nombres de roles fijos en encabezados, subtítulos, etiquetas, placeholders, alertas o botones visibles.

### 3. Arquitectura de Componentes Cohesivos (`frontend/src/components/conflictos-interes/`)

- **`conflictos-utils.ts`:**
  - Constantes `LONGITUD_MINIMA_MOTIVO = 10` y `LONGITUD_MAXIMA_MOTIVO = 1000` (espejo de `ConflictoInteres.cs`).
  - Helpers de badges y etiquetas en español ubicuo:
    - `badgeEstadoSeguimientoConflicto(estado)`:
      - `REEMPLAZO_PENDIENTE` → `{ variant: "warning", label: "Reemplazo pendiente" }`
      - `DELEGACION_PENDIENTE` → `{ variant: "warning", label: "Delegación pendiente" }`
      - `REEMPLAZADO` → `{ variant: "success", label: "Reemplazado" }`
      - `DELEGADO` → `{ variant: "success", label: "Delegado" }`
    - `etiquetaRolConflicto(rol)`: `"EVALUADOR"` → `"Evaluador"`, `"COORDINADOR"` → `"Coordinación"`.
    - `etiquetaTipoDelegado(tipo)`: `"COORDINADOR"` → `"Coordinación alterna"`, `"DIRECCION"` → `"Dirección institucional"`.
  - Validadores cliente sin jerga técnica:
    - `validarMotivoConflicto(texto)` valida `trim().length` en `[10, 1000]`.
    - `validarIdentificadorEntidad(texto, etiquetaCampo)` reutiliza `esGuidValido` internamente y devuelve mensajes en español natural como *"Ingresa un identificador de postulación con formato válido."* (sin usar las palabras `UUID` ni `GUID`).
  - `seleccionarConflictoPropio(conflictos, usuarioActualId)`: devuelve el elemento cuyo `usuarioDeclaranteId` coincide (case-insensitive) con `usuarioActualId`, con respaldo al primer elemento `conflictos[0] ?? null`.
  - `mapearTipoDelegadoACodigoRolPlt(tipoDelegado)`: `"COORDINADOR"` → `"COORDINADOR_PROGRAMA"`, `"DIRECCION"` → `"DIRECCION"` (usado únicamente en el query param técnico hacia `ms-plt`, nunca exhibido como texto fijo al usuario).
  - `filtrarCandidatosDelegado(usuarios, usuarioDeclaranteId)`: conserva usuarios con `estado === "ACTIVO"` y `id.toLowerCase() !== usuarioDeclaranteId.toLowerCase()`.
- **`declarar-conflicto-modal.tsx` (reutilizable en `/evaluaciones` y `/conflictos-interes`):**
  - Reutiliza `Modal` y `ProblemAlert` de `@/components/ui/`.
  - Props clave: `open`, `onClose`, `rolDeclarante: RolConflicto`, `postulacionIdInicial?: string`, `postulacionBloqueada?: boolean`, `etiquetaConvocatoria?: string`, `sugerenciasPostulacion?: readonly HistorialSupervisionItem[]`, `onDeclarado: (conflicto: ConflictoInteresDto) => void`.
  - Cuando `postulacionBloqueada` es `false` (flujo de Coordinador en `/conflictos-interes`): muestra el campo **"Identificador de postulación"** con validación cliente y chips clicables sugeridos desde `leerHistorialSupervision()` (`ascenso.evaluaciones.supervision.historial.v1`, lectura *best-effort* sin fallar si `localStorage` está vacío o no disponible).
  - Cuando `postulacionBloqueada` es `true` (flujos contextuales desde `/evaluaciones`): exhibe la referencia acotada de la postulación (`truncarGuid`) y convocatoria sin permitir alterar el destino.
  - Muestra un bloque de advertencia destacado en ámbar/rojo explicando claramente que la declaración es **irreversible**:
    - Para `rolDeclarante === "EVALUADOR"`: advierte que su asignación será reasignada por conflicto, que cualquier evaluación o borrador existente quedará invalidado de forma permanente en modo de solo lectura y que el sistema buscará automáticamente un reemplazo en el Comité Evaluador.
    - Para `rolDeclarante === "COORDINADOR"`: advierte que quedará inhabilitado para tomar decisiones sobre la postulación y que se generará una alerta pendiente para designar una Autoridad Delegada.
  - Textarea de **"Motivo justificado"** con contador en vivo `longitud / 1000` (mínimo `10` caracteres tras `trim()`), botón de confirmación explícita y bloqueo de cierre mientras se envía.
- **`detalle-conflicto-drawer.tsx` (reutilizable en `/evaluaciones` y `/conflictos-interes`):**
  - Reutiliza `Drawer`, `Badge`, `ProblemAlert`, `Skeleton` y `EmptyState`.
  - Soporta dos modos de entrada:
    1. **Objeto ya cargado (`conflicto`):** abierto desde una fila de la bandeja `/conflictos-interes` (cero llamadas adicionales).
    2. **Carga bajo demanda (`postulacionId` + `usuarioActualId`):** abierto desde **"Ver conflicto"** en filas `REASIGNADA_POR_CONFLICTO` de `/evaluaciones`; invoca `obtenerConflictosInteresPostulacion(postulacionId)` únicamente al abrir el panel (sin N+1 al listar) y aplica `seleccionarConflictoPropio(lista, usuarioActualId)`.
  - Presenta estado de seguimiento, rol declarante, fecha de declaración, motivo justificado íntegro, marca de irreversibilidad, estado de reemplazo (si hubo asignación reasignada/reemplazo) o datos de Autoridad Delegada (tipo, identificador acotado y fecha de delegación cuando exista). Omite estrictamente `ipOrigen` y cualquier PII del postulante.
  - Si `puedeAsignarDelegacion` es `true` y `conflicto.estadoSeguimiento === "DELEGACION_PENDIENTE"`, ofrece botón de acceso rápido **"Asignar delegación"** en el pie del panel.
- **`asignar-delegacion-modal.tsx`:**
  - Reutiliza `Modal`, `ProblemAlert` y `Skeleton`.
  - Se abre únicamente sobre un conflicto en estado `DELEGACION_PENDIENTE`.
  - Detecta de forma proactiva si `session.user.id` coincide (case-insensitive) con `conflicto.usuarioDeclaranteId`: en tal caso muestra un aviso prominente en español indicando que, al haber declarado este conflicto de interés, no puedes autodelegar ni designar reemplazo sobre esta postulación (manteniendo igualmente el mapeo defensivo si el backend responde `403 CONFLICTO_INTERES_DECISOR`, por ejemplo si el usuario tiene otro conflicto sobre la misma postulación).
  - Selector de `tipoDelegado` (`"COORDINADOR"` | `"DIRECCION"`). Al abrir o cambiar `tipoDelegado`, intenta cargar usuarios internos activos *best-effort* mediante `listarUsuariosInternos({ estado: "Activo", codigoRol: mapearTipoDelegadoACodigoRolPlt(tipoDelegado), pagina: 1, tamanoPagina: 100 })` de `@/lib/api/ms-plt/usuarios-internos.service`, excluyendo siempre a `conflicto.usuarioDeclaranteId`.
  - Si `ms-plt` devuelve `403`, `503`, error de red o una lista sin candidatos elegibles, muestra un aviso breve informativo no bloqueante y habilita automáticamente el campo manual **"Identificador del usuario delegado"** con validación de formato en cliente (además de ofrecer un enlace discreto para alternar entre selector y entrada manual cuando existan candidatos).
  - Valida en cliente que el identificador ingresado tenga formato válido y no coincida con `conflicto.usuarioDeclaranteId` antes de enviar `POST .../delegacion`. Ante error del servidor mantiene el modal abierto preservando la selección y el identificador ingresado.
- **`conflictos-interes-view.tsx` + `frontend/src/app/(dashboard)/conflictos-interes/page.tsx`:**
  - `page.tsx`: Server Component `<= 15` líneas que aplica `await searchParams` (aceptando opcionalmente `convocatoriaId` y `estadoSeguimiento`) y renderiza `<ConflictosInteresView />`.
  - `conflictos-interes-view.tsx`:
    - Muestra `EvaluacionSubnav` y cabecera estándar *Ascenso Higher Ed Portal*.
    - Si `status !== "loading"` y el usuario no tiene ni `conflictos_interes:gestionar` ni `comites:gestionar`, renderiza un aviso informativo neutro en español (con accesos a otras pestañas del módulo que sí posea) y **no dispara ninguna petición** a `ms-postulaciones`.
    - **Bloque Declaración de Coordinador (`PermissionGate permission="comites:gestionar"`):** tarjeta descriptiva con botón **"Declarar conflicto de interés"** que abre `DeclararConflictoModal` (`rolDeclarante="COORDINADOR"`, `postulacionBloqueada={false}`, `sugerenciasPostulacion={leerHistorialSupervision()}`). Al completar una declaración exitosa, si el usuario también posee `conflictos_interes:gestionar`, refresca automáticamente los KPIs y la bandeja de alertas.
    - **Bloque Bandeja de Alertas y Delegación (`PermissionGate permission="conflictos_interes:gestionar"`):**
      - **4 `KpiCard` globales** (`Reemplazo pendiente`, `Delegación pendiente`, `Reemplazados`, `Delegados`) obtenidos en paralelo ejecutando `Promise.allSettled` sobre 4 llamadas `listarConflictosInteres({ estadoSeguimiento, pagina: 1, tamano: 1 })` (leyendo `res.value.total`). Si alguna promesa individual rechaza, esa tarjeta muestra `"—"` sin afectar las restantes ni la tabla principal.
      - **Filtros:** selector de Convocatoria (cargado *best-effort* con `cargarConvocatoriasAuxiliares()`, degradando limpiamente a identificador acotado si falla o no hay acceso a `ms-prg`) y selector de `estadoSeguimiento` (`Todos`, `Reemplazo pendiente`, `Delegación pendiente`, `Reemplazado`, `Delegado`). Cambiar cualquier filtro reinicia `pagina` a `1`.
      - **Tabla paginada (`Pagination`, `tamano = 10`):** columnas de Referencia de postulación (identificador acotado + fecha de declaración), Convocatoria (etiqueta resuelta o acotada), Declarante (rol + referencia acotada), Estado de seguimiento (`Badge`), Resolución / Delegación (resumen de reemplazo o Autoridad Delegada) y Acciones (**"Ver detalle"** en todas las filas; **"Asignar delegación"** únicamente cuando `estadoSeguimiento === "DELEGACION_PENDIENTE"`). Cero PII del postulante y cero `ipOrigen`.

### 4. Integración en `/evaluaciones` (`evaluaciones-view.tsx`, `calificacion-drawer.tsx`, `supervision-evaluaciones-panel.tsx`)

- **En `evaluaciones-view.tsx` (bloque `PermissionGate permission="evaluaciones:calificar"`):**
  - En la tabla **Mis Asignaciones**:
    - Para filas con `estado` en `["PENDIENTE", "EN_PROGRESO", "COMPLETADA"]`: mostrar botón **"Declarar conflicto"** que abre `DeclararConflictoModal` con `postulacionId={asig.postulacionId}`, `postulacionBloqueada={true}` y `rolDeclarante="EVALUADOR"`.
    - Para filas con `estado === "REASIGNADA_POR_CONFLICTO"`: ocultar **"Declarar conflicto"** y mostrar botón **"Ver conflicto"** que abre `DetalleConflictoDrawer` en modo carga bajo demanda para `asig.postulacionId` y `usuarioActualId={session?.user?.id}` (cero llamadas N+1 al cargar la tabla).
  - Al abrir `CalificacionDrawer` desde **Mis Evaluaciones**, propagar también un `estadoAsignacion` coherente cuando `ev.estado === "INVALIDADA_POR_CONFLICTO"` (`"REASIGNADA_POR_CONFLICTO"`) o el estado encontrado en la lista de asignaciones cargadas si coincide por `asignacionEvaluacionId`.
  - Tras registrarse exitosamente un conflicto de evaluador (desde la tabla o desde el drawer): mostrar aviso global de confirmación en español, cerrar el modal, actualizar el estado del drawer si estuviera abierto (pasándolo a solo lectura / recargando) y ejecutar `refrescarBandejas()` (`cargarMisAsignaciones()` + `cargarMisEvaluaciones()`).
  - En el bloque de acceso restringido de `/evaluaciones`, incluir enlace a `/conflictos-interes` cuando el usuario tenga `conflictos_interes:gestionar`.
- **En `calificacion-drawer.tsx`:**
  - Añadir prop opcional `onDeclararConflicto?: (objetivo: ObjetivoCalificacion) => void`.
  - Determinar `puedeDeclararConflicto = Boolean(onDeclararConflicto && objetivo && objetivo.estadoAsignacion !== "REASIGNADA_POR_CONFLICTO" && evaluacion?.estado !== "INVALIDADA_POR_CONFLICTO")` (lo que cubre `PENDIENTE`, `EN_PROGRESO` y `COMPLETADA`, y lo oculta en `REASIGNADA_POR_CONFLICTO` o `INVALIDADA_POR_CONFLICTO`).
  - Mostrar botón **"Declarar conflicto"** en la barra superior de acciones del drawer (junto a **"Ver coevaluadores"**), manteniéndolo accesible incluso cuando la evaluación esté en `ENVIADA_DEFINITIVA` (`COMPLETADA`), ya que en el dominio un evaluador puede declarar conflicto sobre una asignación completada mientras la consolidación no esté cerrada.
- **En `supervision-evaluaciones-panel.tsx` (bloque `PermissionGate permission="comites:gestionar"`):**
  - Añadir prop opcional `onDeclararConflictoCoordinador?: (postulacionId: string) => void`.
  - Cuando `resultado !== null`, mostrar el botón contextual **"Declarar conflicto"** junto al encabezado de resultados de la postulación consultada, invocando `onDeclararConflictoCoordinador(resultado.postulacionId)` para abrir el mismo `DeclararConflictoModal` con `postulacionBloqueada={true}` y `rolDeclarante="COORDINADOR"`.

### 5. Integración Aditiva en Navegación y Seguridad

- **`frontend/src/middleware.ts`:**
  - Añadir `"/conflictos-interes"` a `RUTAS_PROTEGIDAS`.
  - Añadir `"/conflictos-interes/:path*"` a `config.matcher`.
- **`frontend/src/components/evaluacion/evaluacion-subnav.tsx`:**
  - Añadir 4.ª pestaña en `EVALUACION_TABS`:
    - `href: "/conflictos-interes"`
    - `label: "Conflictos de Interés"`
    - `description: "Declaración irreversible, alertas operativas y asignación de autoridad delegada"`
    - `icon: ShieldAlert` (de `lucide-react`)
    - `permisos: ["conflictos_interes:gestionar", "comites:gestionar"]`
- **`frontend/src/components/layout/topbar.tsx`:**
  - Añadir `"conflictos_interes:gestionar"` a `PERMISOS_EVALUACION_COMITE`.
  - Añadir `"/conflictos-interes"` a `matchPrefixes` del ítem **Evaluación y Comité**.
  - Actualizar `resolverHrefEvaluacionComite(permissions)` con prioridad estricta:
    1. `rubricas:gestionar` → `"/rubricas"`
    2. `comites:gestionar` o `asignaciones:autorizar_excepcion` → `"/comites"`
    3. `evaluaciones:calificar` → `"/evaluaciones"`
    4. `conflictos_interes:gestionar` → `"/conflictos-interes"`
    5. Fallback por defecto (sesión cargando) → `"/rubricas"`.

## Risks / Trade-offs

- **Desfase potencial entre `UsuarioInternoResumenDto.id` (`ms-plt`) y `sub` de Keycloak en la asignación de delegación:** `ms-plt` expone `id` en `UsuarioInternoResumenDto` y `keycloakSubjectId` solo en el detalle individual (`UsuarioInternoDto`), mientras `ms-postulaciones` compara `UsuarioDelegadoId` como `Guid` validado contra conflictos de la postulación. Por eso, en el modal de delegación, el selector de usuarios internos de `ms-plt` es estrictamente auxiliar (*best-effort*) y siempre ofrece un interruptor a entrada manual de **"Identificador del usuario delegado"** (y cambia automáticamente a manual si `ms-plt` falla, responde `403` o devuelve vacío), asegurando continuidad operativa en cualquier entorno.
- **Cuatro consultas de conteo global para las `KpiCard` (`tamano=1`):** Como `GET /api/v1/conflictos-interes` devuelve `total` filtrado por `estadoSeguimiento` sin un endpoint agregado de estadísticas, ejecutar 4 consultas paralelas `tamano=1` con `Promise.allSettled` evita modificar el backend y mantiene una carga mínima (`LIMIT 1` + `COUNT(*)`). Si una consulta individual falla temporalmente, su tarjeta degrada a `"—"` sin romper el resto de la bandeja.
- **Visibilidad de `GET /api/v1/postulaciones/{postulacionId}/conflictos-interes` cuando el usuario tiene ambos permisos (`evaluaciones:calificar` y `conflictos_interes:gestionar`):** Si un usuario posee ambos permisos, el endpoint retorna todos los conflictos de esa postulación (no solo el propio). Por ello **"Ver conflicto"** en `/evaluaciones` filtra explícitamente por `usuarioDeclaranteId === session.user.id` antes de recurrir al primer elemento como fallback.
- **Almacenamiento local (`localStorage`) compartido con Supervisión:** La lectura de chips sugeridos desde `ascenso.evaluaciones.supervision.historial.v1` se reutiliza de `leerHistorialSupervision()` de `evaluaciones-utils.ts` dentro de `try/catch` tolerante a SSR y modo privado, conteniendo únicamente identificadores de postulación y timestamps de consulta (cero PII y cero tokens).

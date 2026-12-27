---
name: implementar-frontend-ascenso
description: >-
  Flujo completo por compuertas para planificar con OpenSpec, diseñar con Stitch,
  implementar pantalla por pantalla, auditar lenguaje ubicuo/contratos y cerrar
  fases del frontend (Next.js 15 + React 19 + Tailwind v4) en el repositorio Ascenso.
  Usar cuando el usuario pida planificar, diseñar, implementar, corregir, auditar
  o cerrar pantallas del frontend del proyecto.
---

# Flujo de Implementación Frontend — Proyecto Ascenso

## Reglas transversales obligatorias
- **Idioma:** español en UI, documentación, artefactos OpenSpec y mensajes de commit.
- **1 Fase = 1 Cambio OpenSpec = 1 Rama = 1 PR hacia `develop`:**
  - Seguir el roadmap en `openspec/roadmaps/frontend_integrante_1.md`.
  - Crear siempre ramas desde la última versión de `origin/develop` con prefijo explícito de frontend: `feature/frontend-<modulo>-int1`.
- **Arquitectura Frontend (estricta):**
  - Stack: Next.js 15 App Router, React 19, TypeScript estricto (**cero `any`**), Tailwind CSS v4, Auth.js y `lucide-react`.
  - **BFF Proxy obligatorio:** toda llamada a microservicios pasa por `/api/proxy/{service}/...` usando `apiGet`/`apiPost`/`apiPut`/`apiDelete`. Nunca hacer `fetch` directo a `http://localhost:500x` desde el cliente.
  - **Reutilización:** usar siempre los componentes y utilidades compartidas existentes (`frontend/src/components/ui/*`: `Badge`, `DateTimePicker`, `Drawer`, `EmptyState`, `KpiCard`, `Modal`, `Pagination`, `ProblemAlert`, `Skeleton`; `PermissionGate`; `humanizarErrorServidor` en `lib/api/problem-details.ts`; y los sanitizadores/validadores de `frontend/src/lib/validation/*` como `donantes-form.ts` y `postulante-form.ts`). Revisar qué componentes y helpers ya existen antes de crear controles nativos, regexes o validadores duplicados. Nunca pegar HTML crudo de Stitch.
  - **Dependencias:** no instalar paquetes `npm` nuevos salvo necesidad técnica aprobada (ej. `@microsoft/signalr`). Si no se agregaron dependencias y `npm` tocó `frontend/package-lock.json`, restaurarlo antes de commitear.
- **Regla crítica de Next.js en local:** **NUNCA ejecutar `npm run build` mientras `next dev` esté corriendo** (corrompe `.next/routes-manifest.json` y provoca `Internal Server Error`). Mientras `next dev` esté activo, validar únicamente con `npm run typecheck` y `npm run lint`.
- **Git / PRs:**
  - Dejar siempre fuera del commit cambios estrictamente locales (ej. `.gitignore` con `docs/hus/`).
  - **Proponer SIEMPRE el título Y la descripción detallada del commit** al usuario antes de ejecutar `git commit`.
  - Generar siempre enlaces de PR apuntando a `develop` (`/compare/develop...<rama>?expand=1`, nunca `/pull/new/...`).
- **PowerShell 5.1 (Windows):** no usar `&&` ni `||`; encadenar con `;` verificando `$LASTEXITCODE`. Para commits multilínea usar archivo temporal con `git commit -F`.

---

## Fase 1 — Análisis de Contratos, Rama y OpenSpec (interactiva)

1. Ejecutar `git fetch origin develop`.
2. Revisar la documentación y contratos reales del backend **antes de escribir una sola línea de UI**:
   - `openspec/roadmaps/frontend_integrante_1.md`
   - `docs/design_system.md`
   - `docs/Enunciado/PRD Desarrollo.md` y `docs/Explicacion_del_DDD_V7.md`
   - **Controllers y DTOs reales** en `Apps/services/<microservicio>/` para verificar 1:1:
     - Rutas exactas, verbos HTTP y query params.
     - Serialización real de enums (enteros vs strings, camelCase vs MAYÚSCULAS).
     - Formato de paginación (`elementos` en `MS-PLT` vs `items` en `MS-PRG`).
     - Concurrencia optimista (`version` / `versionEsperada`) y manejo de `409 Conflict`.
     - Permisos atómicos exactos (`recurso:accion`) y requisito de 2FA.
3. **Navegación por función de negocio (no por microservicio):**
   - Ubicar cada pantalla dentro de los módulos acordados (`Administración`, `Admisión`, `Consultas`, o portal externo de `Postulante`/`Becario`), protegiendo rutas en `frontend/src/middleware.ts` y ocultando menús internos a sesiones exclusivamente externas.
4. Proponer nombre de rama (`feature/frontend-<modulo>-int1`), cambio OpenSpec (`pantallas-<modulo>-int1-frontend`) y plan de pantallas. **Esperar aprobación.**
5. Crear la rama desde `origin/develop`, generar `proposal.md`, `design.md`, `specs/frontend/.../spec.md` y `tasks.md` atómico, y validar con `openspec validate <cambio> --strict`.

---

## Fase 2 — Diseño con Stitch e Implementación Pantalla por Pantalla

1. **Contexto para Stitch:** preparar o actualizar el brief de contexto con los tokens de `docs/design_system.md`, el shell real y los campos exactos del contrato backend. Pedir y trabajar **únicamente con capturas/imágenes de Stitch** (PNG completo exportado o 2 capturas para pantallas largas) — **nunca pedir ni pegar HTML crudo** para ahorrar contexto y tokens.
2. **Revisión crítica antes de codificar cada pantalla:** al recibir las capturas de Stitch, cuestionar proactivamente elementos que ensucien la UX (tarjetas KPI redundantes, tablas sobrecargadas, menús sobredimensionados, campos técnicos innecesarios) y acordar ajustes con el usuario.
3. **Implementación incremental (pantalla por pantalla):**
   - Crear/actualizar primero la capa tipada en `frontend/src/lib/api/<ms>/` (`types.ts` y `*.service.ts`) fiel 1:1 al backend.
   - Traducir cada pantalla y modal a componentes React limpios reutilizando `components/ui/*`.
   - Cuidar feedback visual: estados de carga (`Skeleton`), estados vacíos (`EmptyState`), errores RFC 7807 (`ProblemAlert`), filas/pestañas activas claramente resaltadas y transiciones CSS ligeras sin dependencias extra.
4. **Reglas obligatorias de UX y Lenguaje Ubicuo:**
   - **Cero tecnicismos visibles en la interfaz:**
     - No mostrar códigos internos de roles ni permisos (`COORDINADOR_PROGRAMA`, `roles:gestionar`, `usuarios:asignar_roles`) en texto visible ni en mensajes de acceso restringido (solo en `title` tooltip si aporta soporte).
     - No exponer columnas ni inputs internos (`VERSIÓN`, `ordenSecuencia` manual cuando puede calcularse automáticamente).
     - No mencionar herramientas de infraestructura (`Keycloak`, `TOTP`, `RabbitMQ`, `PostgreSQL`, `MS-PLT`, `MS-PRG`) en textos para usuarios finales; usar lenguaje de negocio (*"verificación en dos pasos (2FA)"*, *"directorio institucional"*, *"sesiones activas"*).
   - **Cero inputs manuales de UUID:** jamás pedir al usuario que escriba un UUID. Seleccionar siempre entidades relacionadas por nombre desde su catálogo; si el servicio auxiliar no está disponible, mostrar un aviso claro con botón **Reintentar** y etiquetas legibles en los elementos ya asignados.
   - **Errores del servidor humanizados:** jamás mostrar UUIDs, códigos internos (`HTTP 422`, `CUPOS_INSUFICIENTES`) ni enums `SNAKE_CASE` crudos (`NO_ELEGIBLE`, `DOCUMENTACION_NO_SUBSANADA`) dentro de alertas de error; usar `humanizarErrorServidor(error, mapaNombres)` y `<ProblemAlert ocultarMetadatosTecnicos />` para traducir títulos, UUIDs y estados técnicos en `detail`/`errors` a lenguaje claro de usuario.
   - **Confirmación explícita en acciones de impacto o transición de estado:** toda acción que dispare una transición importante o irreversible (aprobar, rechazar, publicar, cerrar, descartar, anular) debe pedir confirmación previa y advertir explícitamente cualquier efecto colateral automático (ej. avanzar de etapa dejando elementos opcionales sin revisar).
   - **Modo solo lectura visible en la parte superior:** cuando un recurso no admita edición ni decisiones en su estado actual (publicado, cerrado, fuera de etapa editable), anunciarlo con un banner claro en la parte superior del detalle, nunca oculto al final de la vista.
   - **Ayudas proactivas y microcopy UX contextual:**
     - Cuando el catálogo ya trae límites (como cupos disponibles del programa), mostrarlos inline explicando el **porqué** del límite (ej. *"Máximo 20 cupos según la disponibilidad de este programa"*, no solo *"Máx. 20"*).
     - Usar validación controlada (`noValidate` + mensajes contextuales en español) en lugar de atributos/tooltips nativos genéricos del navegador (`max`/`min` HTML) que ocultan la razón de negocio.
     - En selectores de fecha (`date`/`datetime-local`), inhabilitar siempre las fechas que no aplican mediante `min`/`max` (ej. bloquear fechas pasadas y el día actual cuando exista un plazo mínimo de 1 día) junto con `noValidate` y validación controlada en español para evitar callejones sin salida.
     - Nunca precargar valores por defecto que violen los límites del recurso seleccionado (ej. no prellenar `30` cupos si el programa tiene `20`).
   - **Sanitización y validación en vivo de inputs en formularios (obligatoria):**
     - **Reutilizar primero:** revisar `frontend/src/lib/validation/*` (`donantes-form.ts`, `postulante-form.ts`, etc.) y reutilizar sus helpers (`formatearTelefono`, `sanitizarMontoDecimal`, `validarEmail`, `sanitizarNombrePersona`, `sanitizarCedulaIdentidad`, `sanitizarEdadEntera`) antes de escribir nuevas regexes o sanitizadores.
     - **Sanitización en `onChange` según el tipo de dato:**
       - *Nombres y apellidos de persona:* solo letras (con acentos y `ñ`), espacios, apóstrofes y guiones (sin dígitos ni símbolos).
       - *Documentos de identidad:* restringir según el tipo (`CEDULA`/`EXTRANJERIA`: prefijo opcional `V`/`E` + dígitos; `PASAPORTE`: 1–3 letras + dígitos o solo dígitos), bloqueando cadenas de puras letras (ej. `"AAAAAAA"`).
       - *Teléfonos:* solo dígitos formateados con `+` opcional al inicio (7–15 dígitos; bloquear letras al escribir).
       - *Enteros (cupos, edades, cantidades):* usar `type="text" inputMode="numeric"` eliminando caracteres no numéricos (`\D`) en lugar de `type="number"` crudo (que permite `e`, `+`, `-` y `.`).
       - *Decimales, montos y promedios:* usar `type="text" inputMode="decimal"` con `sanitizarMontoDecimal` (hasta 2 decimales).
       - *Códigos alfanuméricos (convocatorias, periodos):* mayúsculas con solo `A-Z`, `0-9` y `-` (sin espacios ni símbolos).
     - **Validación en vivo e inline:** validar en `onBlur` y revalidar en `onChange` una vez tocado o con error, mostrando borde rojo y mensaje claro en español debajo del campo (nunca esperar solo al *submit*).
     - **Correos estrictos:** validar con `validarEmail` exigiendo TLD de al menos 2 caracteres (`/^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/`).
     - **Simetría cliente ↔ servidor:** confirmar que el validador de comando/dominio en el backend rechace los mismos formatos malformados (`400`/`422`).
   - **Auto-guardado local en formularios largos de creación:** en formularios extensos (ej. nueva convocatoria, perfil del postulante), persistir un borrador automático en `localStorage` para evitar pérdida de datos al cerrar o navegar, mostrando un aviso discreto *"Borrador restaurado"* con botón **Descartar borrador** y limpiándolo al guardar con éxito.
   - **Consistencia con PRD y DDD:** usar exactamente el vocabulario del proyecto (`Periodo Académico`, `Programado` / `Vigente` / `Finalizado`, `Personal Interno`, `Enlace Universitario`, `Cédula de Identidad` / `Pasaporte` / `Documento de Extranjería`, `Programa de Beca`, `Convocatoria`, `Postulación`) y escribir los estados en formato título dentro de mensajes en prosa (no `PROGRAMADO`/`INACTIVO` en mayúsculas crudas).
5. **Pruebas en vivo con el usuario (obligatorias):**
   - Al concluir la implementación de las pantallas y validar `npm run typecheck` y `npm run lint`, **levantar siempre directamente el entorno local** (`next dev` + los microservicios requeridos) para que el usuario pueda probar las vistas con datos reales — no quedarse preguntando si desea levantarlos.
   - **Verificar el caso de uso completo antes de avisar al usuario:** no basta con comprobar que el puerto responde (`Test-NetConnection`) ni con que compilen los tipos. Comprobar en ejecución real que cada flujo/endpoint funciona de principio a fin contra los datos locales o sembrados (respuestas HTTP/JSON reales, contratos, adaptadores de almacenamiento y autenticación) y revisar los **logs de los microservicios** confirmando que no existan excepciones ni errores `500`/`400`/`403` inesperados. Si se ejecutan cambios SQL o semillas (`psql -c`), validar `$LASTEXITCODE` y confirmar el estado final con una consulta `SELECT` independiente (evitando que un error en la misma sentencia revierta cambios en silencio).
   - Si en desarrollo local se desactiva temporalmente `Seguridad__Validar2Fa=false` para pruebas rápidas sin TOTP, hacerlo **exclusivamente como variable de entorno en memoria del proceso** — nunca modificar `appsettings.json` ni archivos del repo.
   - Tras cada ajuste durante la revisión, ejecutar `npm run typecheck` y `npm run lint`.

---

## Fase 3 — Auditoría Frontend, Build Limpio y Cierre

Antes de proponer el commit, ejecutar esta auditoría obligatoria:

### 1. Auditoría de Lenguaje Ubicuo (PRD + DDD)
- Escanear todos los componentes creados/modificados en busca de fugas técnicas o vocabulario ajeno al PRD:
  - Infraestructura: `Keycloak`, `TOTP`, `RabbitMQ`, `PostgreSQL`, `UUID`, `GUID`.
  - Alertas de error sin humanizar (verificar uso de `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />` para ocultar `HTTP XXX`, códigos `SNAKE_CASE` y reemplazar UUIDs en `detail`).
  - Códigos técnicos visibles: `recurso:accion`, `SNAKE_CASE` en textos/fallbacks.
  - Vocabulario de otros países/plantillas (ej. `DNI`, `Carné de Extranjería`, dominios `.pe`).
  - Estados en MAYÚSCULAS crudas dentro de prosa (`PROGRAMADO`, `FINALIZADO`, `INACTIVO`).
- Corregir cualquier hallazgo encontrado antes de compilar.

### 2. Auditoría Funcional UI ↔ Backend (Prevención de Desfases)
Antes de cerrar la fase, auditar cada caso de uso tocado contrastando la UI contra los handlers reales del backend:
- **Visibilidad exacta de botones y acciones:** ningún botón/acción debe permanecer visible cuando el estado actual del recurso ya no la admite en el backend (verificar explícitamente qué queda visible **después** de ejecutar cada acción y recargar, evitando botones que solo responden `409`).
- **Coherencia de todos los bloques ante estados intermedios/reabiertos:** cuando una operación cambia el estado o habilita una prórroga/excepción, confirmar que cabecera, lista, banner contextual, barra inferior de estado y fila en la bandeja/tabla reflejen el nuevo estado sin textos contradictorios ni residuos del estado previo.
- **Cotas de fechas y límites sincronizados con el backend:** verificar que cada selector de fecha (`DateTimePicker` / `date`) deshabilite fechas fuera del rango válido del recurso padre (`[min, max]` real) y que el microcopy explique ese rango; si el backend no valida aún esa cota, reportarlo y validarlo también en backend (`422`).
- **PBAC real en navegación, subnavegación y rutas:** confirmar que ningún rol vea pestañas o enlaces de menú que conduzcan a *Acceso restringido* (filtrar `Topbar` y `*Subnav` por permisos atómicos y ocultar la subnavegación cuando el usuario solo tenga acceso a una pestaña).
- **Refresco integral post-mutación:** confirmar que tras cada `POST`/`PUT`/`DELETE` se recarguen todas las fuentes dependientes (recurso principal + verificaciones/catálogos auxiliares).
- **Sanitización y validación de formularios:** confirmar que cada formulario nuevo o modificado reutilice `frontend/src/lib/validation/*`, bloquee caracteres inválidos al escribir (evitando `type="number"` crudo cuando no deban entrar `e`/`+`/`-`), valide en vivo (`onBlur`/`onChange`) con mensajes claros inline y esté alineado con los validadores del backend.
- **Verificación en vivo de extremo a extremo:** confirmar en ejecución real (con los servicios levantados y datos locales) que cada lectura y mutación del caso de uso se completa correctamente de principio a fin, sin errores en consola del navegador ni excepciones en los logs del backend.

### 3. Auditoría Técnica y de Seguridad
- Verificar que no existan llamadas directas a microservicios (`git grep -n "http://localhost:" -- frontend/src/` — solo se permite el fallback de `AUTH_KEYCLOAK_ISSUER` en `auth.ts`).
- Verificar que `Validar2Fa` en el repositorio permanezca en `true` y que ningún archivo de backend o `.gitignore` local quede contaminado.
- Verificar que todas las tareas del cambio estén marcadas `[x]` en `openspec/changes/<cambio>/tasks.md`.

### 4. Compuerta de Build Limpio
1. Detener `next dev` y cualquier proceso local temporal de backend.
2. Restaurar `frontend/package-lock.json` si no se agregaron dependencias nuevas.
3. Ejecutar en orden y confirmar **exit 0** en todos:
   - `npm run typecheck`
   - `npm run lint`
   - `npm run build` (confirmar generación completa de rutas sin errores)
   - `openspec validate <cambio> --strict`

### 5. Commit, Push y Cierre
1. Mostrar resumen de verificación, archivos incluidos/excluidos y **proponer título + descripción detallada del commit**.
2. **Esperar confirmación explícita del usuario.**
3. Hacer `git add` selectivo (sin `.gitignore` local), `git commit -F <archivo_utf8>` y `git push -u origin <rama>`.
4. Entregar el enlace del PR hacia `develop`:
   `https://github.com/GerhardGDCO05/Ascenso/compare/develop...<rama>?expand=1`
5. Tras confirmar el merge en `develop`, marcar la fase `[x]` en `openspec/roadmaps/frontend_integrante_1.md` y archivar el cambio OpenSpec (`openspec archive <cambio>`).

# Propuesta: Fase 4 — Bandeja y Visor de Revisión Documental y Anulación de Elegibilidad (`RF-03.4`, `RF-04`)

## Contexto y Propósito

Los comandos de escritura de revisión documental (`RF-03.4`: aprobar documento, rechazar documento con motivo y fecha límite, reabrir plazo de subsanación) y anulación excepcional de elegibilidad (`RF-04`) ya existen en `MS-POS`, pero hoy el equipo interno no cuenta con:
1. Un listado paginado/filtrable de postulaciones (`GET /api/v1/postulaciones`).
2. Acceso administrativo al detalle de una postulación (`GET /api/v1/postulaciones/{id}`).
3. Un endpoint binario para previsualizar documentos congelados y sus versiones históricas (`GET /api/v1/postulaciones/{id}/documentos/{docReqId}/archivo?version=N`) que funcione tanto con almacenamiento local como con Firebase.
4. Las pantallas operativas en el frontend bajo el módulo **Admisión** (`/postulaciones` y `/postulaciones/[id]`).

Esta fase entrega ambas capas (extensión acotada de solo lectura y visor binario en `MS-POS` + UI en Next.js 15) para que Coordinadores de Programa y Dirección gestionen expedientes sin ingresar UUIDs manuales ni salir del portal.

## Alcance

### 1. Extensión de solo lectura y visor binario en `MS-POS` (Arquitectura Hexagonal + DDD)
- **`GET /api/v1/postulaciones`:** consulta paginada y filtrable por `convocatoriaId`, `estado`, `busqueda` (código de postulación, nombres/apellidos o cédula del postulante), `pagina` y `tamanioPagina`. Protegida por política PBAC `LecturaPostulacionesEquipo` (`postulaciones:leer_todas` o `postulaciones:revisar_documentos`) con filtrado por `programa_ids` para Coordinadores de Programa y acceso global para `DIRECCION`, `AUDITOR_INTERNO` y `AUDITOR_EXTERNO`. Devuelve `ListaPaginadaPostulacionesDto` con datos legibles del postulante y contadores documentales (aprobados, pendientes, rechazados, plazo vencido).
- **Extensión compatible de `GET /api/v1/postulaciones/{postulacionId}`:** mantiene aislamiento estricto para el postulante dueño y agrega autorización para equipo interno con permisos `postulaciones:leer_todas` o `postulaciones:revisar_documentos` (respetando `programa_ids`). Agrega `DatosClavePostulanteResumenDto? Postulante = null` a `PostulacionDto` sin romper al Portal del Postulante.
- **`GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo?version={numeroVersion?}`:** respaldado por `AbrirLecturaAsync` en `IAlmacenamientoArchivosBorrador` (implementado en `AlmacenamientoLocalArchivosBorrador` y `AlmacenamientoFirebaseArchivosBorrador`). Retorna el stream con `Content-Type` real y `Content-Disposition: inline`, accesible tanto para el postulante dueño como para equipo interno autorizado (respetando `programa_ids`), permitiendo consultar cualquier versión registrada en `HistorialDocumentoPostulacion`.

### 2. Frontend Next.js 15 — Módulo `Admisión` (`/postulaciones` y `/postulaciones/[id]`)
- **Navegación transversal:** nuevo `AdmisionSubnav` (con la misma animación deslizante de `AdministracionSubnav`) compartiendo navegación entre **Convocatorias** (`/convocatorias`) y **Revisión de Postulaciones** (`/postulaciones`).
- **Seguridad de rutas:** protección de `/postulaciones` y `/postulaciones/:path*` en `frontend/src/middleware.ts` como ruta exclusiva del equipo interno (bloqueada para sesiones exclusivamente `POSTULANTE`).
- **Capa API tipada:** nuevos archivos `frontend/src/lib/api/ms-pos/revision-postulaciones.types.ts` y `frontend/src/lib/api/ms-pos/revision-postulaciones.service.ts` sobre el proxy BFF `/api/proxy/postulaciones/...`.
- **Pantalla 1 — Bandeja de Revisión (`/postulaciones`):** filtros por convocatoria (por nombre desde `MS-PRG`), estado y búsqueda por código/nombre/cédula; tabla paginada con progreso documental, alertas de subsanación/plazo vencido y acceso directo al expediente. Sin tarjetas KPI redundantes ni UUIDs.
- **Pantalla 2 — Visor de Expediente y Revisión (`/postulaciones/[id]`):**
  - Cabecera con datos del postulante, convocatoria, estado y botón contextual **Reabrir plazo de subsanación** cuando existan documentos `NO_SUBSANADO` o con plazo vencido.
  - Bloque **Verificación de elegibilidad** humanizado (sin `(DEC-XX)` ni `SNAKE_CASE`) con acción **Anular dictamen por excepción** (`RF-04`) cuando `puedeAnularElegibilidad === true`, justificación obligatoria (≥ 10 caracteres), `versionEsperada`, manejo `409 Conflict` y aviso claro de 2FA cuando aplique.
  - Espacio de revisión en 2 columnas: lista de documentos del expediente a la izquierda (nombres reales desde `MS-PRG`) y visor embebido (PDF/imagen), acciones **Aprobar** / **Rechazar** (motivo obligatorio y fecha límite futura) e historial de versiones previsualizable a la derecha.
  - **Historial de estados** completo al pie.

## Fuera de Alcance
- Evaluación por comité, rúbricas y consolidación de puntajes (`MS-POS` Integrante 3).
- Mensajería contextual en tiempo real con SignalR (Fase 5 — `MS-PLT`).
- Modificación de las reglas de negocio de escritura ya implementadas en `AprobarDocumento`, `RechazarDocumento`, `ReabrirSubsanacion` y `AnularElegibilidad`.

## Criterios de Éxito
- Un coordinador/revisor puede filtrar postulaciones, abrir un expediente, previsualizar documentos embebidos (actual e históricos), aprobar, rechazar con plazo, reabrir un plazo vencido y anular un dictamen de no elegibilidad (`RF-04`) sin ingresar ningún UUID manual.
- Toda la suite de `MS-POS` compila con `--warnaserror`, pasa formato y pasa pruebas en `Release` (incluyendo revisión explícita de todas las fábricas de integración).
- `typecheck`, `lint`, `next build` y `openspec validate pantallas-revision-doc-int1-frontend --strict` retornan exit 0.

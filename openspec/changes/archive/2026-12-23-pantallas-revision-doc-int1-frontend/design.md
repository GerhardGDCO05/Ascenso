# Diseño Técnico: Fase 4 — Revisión Documental y Anulación de Elegibilidad

## 1. Decisiones de Arquitectura — `MS-POS`

### 1.1 Política de autorización PBAC y alcance por programa
- Nueva política `PoliticasAutorizacionDocumentosPostulacion.LecturaEquipo = "LecturaPostulacionesEquipo"` en `PoliticasAutorizacionDocumentosPostulacion.cs` y registrada en `Program.cs`:
  - Requiere usuario autenticado con alguno de los permisos `postulaciones:leer_todas` o `postulaciones:revisar_documentos` (evaluado con `EvaluadorPermisosPbac.TieneAlgunPermiso` o `RequerirAlgunoDePermisos`).
- Alcance por programa en handlers de lectura de equipo:
  - Si el usuario tiene rol global (`DIRECCION`, `AUDITOR_INTERNO`, `AUDITOR_EXTERNO`), accede a todos los programas.
  - Si no tiene rol global y posee claims `programa_ids` no vacíos, se filtra estrictamente por esos `ProgramaBecaId` (retornando `404 POSTULACION_NO_ENCONTRADA` en lectura por ID fuera de alcance o filtrando el `IQueryable` en el listado).
  - Si no tiene rol global ni claims `programa_ids`, se respeta el alcance asignado sin filtrar a datos de otros programas si el servicio de permisos lo exige.

### 1.2 Contratos REST y DTOs nuevos/extendidos

#### A. Listado paginado para equipo: `GET /api/v1/postulaciones`
- Query params:
  - `convocatoriaId` (`Guid?`)
  - `estado` (`string?`: `RECIBIDA`, `EN_VERIFICACION`, `EN_EVALUACION`, `NO_ELEGIBLE`, `OTORGADA`, `RECHAZADA`, `RETIRADA`)
  - `busqueda` (`string?`: coincidencia case-insensitive sobre `CodigoPostulacion`, `Nombres`, `Apellidos` o `DocumentoIdentidad`)
  - `pagina` (`int`, default `1`, mínimo `1`)
  - `tamanioPagina` (`int`, default `20`, rango `1..100`)
- Respuesta `200 OK`:
  ```json
  {
    "elementos": [
      {
        "id": "uuid",
        "codigoPostulacion": "POST-2026-95F0B949",
        "postulanteId": "uuid",
        "nombrePostulante": "Pepe Jose Herrera Gabrieles",
        "documentoIdentidad": "28245782",
        "correoPostulante": "pepelopez@gmail.com",
        "convocatoriaId": "uuid",
        "programaBecaId": "uuid",
        "periodoAcademicoId": "uuid",
        "estado": "EN_VERIFICACION",
        "fechaEnvio": "2026-12-23T21:08:00Z",
        "totalDocumentos": 3,
        "documentosAprobados": 1,
        "documentosPendientes": 2,
        "documentosRechazados": 0,
        "documentosPlazoVencido": 0,
        "requiereSubsanacion": false,
        "version": 3
      }
    ],
    "totalElementos": 3,
    "pagina": 1,
    "tamanioPagina": 20,
    "totalPaginas": 1
  }
  ```
- Errores: `400 Bad Request` (filtros/paginación inválidos), `401 Unauthorized`, `403 Forbidden`.

#### B. Detalle compatible: `GET /api/v1/postulaciones/{postulacionId}`
- Permite acceso tanto al postulante titular como a usuarios con `postulaciones:leer_todas` / `postulaciones:revisar_documentos` (validando `programa_ids` para Coordinadores).
- Extiende `PostulacionDto` con parámetro opcional al final para retrocompatibilidad binaria y JSON:
  ```csharp
  DatosClavePostulanteResumenDto? Postulante = null
  ```
- Errores: `400`, `401`, `404` (`POSTULACION_NO_ENCONTRADA`).

#### C. Descarga/Previsualización binaria: `GET /api/v1/postulaciones/{postulacionId}/documentos/{documentoRequeridoId}/archivo`
- Query param opcional: `version` (`int?`, si se omite devuelve la versión actual del `DocumentoPostulacion`; si se envía, busca esa versión en `HistorialDocumentoPostulacion`).
- Autorización: postulante titular o equipo autorizado (`postulaciones:leer_todas` o `postulaciones:revisar_documentos`, respetando `programa_ids`).
- Respuesta `200 OK`: stream binario con `Content-Type` real almacenado (`application/pdf`, `image/jpeg`, `image/png`) y header `Content-Disposition: inline; filename="..."`.
- Puerto `IAlmacenamientoArchivosBorrador`:
  - Se agrega `Task<ResultadoLecturaArchivo> AbrirLecturaAsync(string rutaAlmacenamiento, CancellationToken cancellationToken = default)`.
  - `AlmacenamientoLocalArchivosBorrador`: lee el archivo validando contención dentro de `_rutaBaseAbsoluta` y abre `FileStream` en modo lectura asíncrona.
  - `AlmacenamientoFirebaseArchivosBorrador`: descarga el objeto a `MemoryStream` vía `IAlmacenObjetosFirebaseBorrador.DescargarAsync` (con `StorageClient.DownloadObjectAsync`).
- Errores: `400`, `401`, `404` (postulación, documento, versión o archivo inexistente), `503` (servicio de almacenamiento no disponible).

### 1.3 Inyección de dependencias y pruebas en `MS-POS`
- **Cero nuevas interfaces de infraestructura inesperadas**: se reutilizan `IPostulacionRepository`, `IPostulanteRepository`, `IAlmacenamientoArchivosBorrador`, `IUsuarioActual` y `TimeProvider`.
- **Revisión obligatoria de fábricas de integración**: antes de finalizar `MS-POS`, inspeccionar todas las fábricas en `Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/` (`WebApplicationFactory<Program>`, `ConfigureTestServices`, `WithWebHostBuilder`) para asegurar que los nuevos handlers (`ListarPostulacionesEquipoQueryHandler`, `ObtenerArchivoDocumentoPostulacionQueryHandler`) y los métodos agregados a `IPostulacionRepository` e `IAlmacenamientoArchivosBorrador` estén cubiertos y soportados por todos los dobles.
- Ejecutar suite completa de integración en `Release` (`dotnet test ... -c Release`) y validar compilación `--warnaserror` + `dotnet format --verify-no-changes` sobre archivos modificados.
- Nota: verificar si `MS-POS` serializa el archivo binario en el proxy BFF Next.js sin corrupción (`upstream.body` y `content-type` + `content-disposition` ya se propagan en `frontend/src/app/api/proxy/[service]/[...path]/route.ts`).

### 1.4 Relojes deterministas
- Todas las pruebas unitarias e integración nuevas deben usar `FakeTimeProvider` / reloj fijo con literales esperados.

## 2. Decisiones de Diseño — Frontend Next.js 15

### 2.1 Navegación y Seguridad
- Crear `frontend/src/components/admision/admision-subnav.tsx` siguiendo el patrón exacto de `AdministracionSubnav` (píldora naranja deslizante con `useLayoutEffect` + `translate3d` y soporte `motion-reduce:transition-none`):
  - **Convocatorias** → `/convocatorias`
  - **Revisión de Postulaciones** → `/postulaciones`
- Incluir `<AdmisionSubnav />` en `/convocatorias` y en `/postulaciones` (no en `/postulaciones/[id]` donde va breadcrumb **← Volver a Revisión de Postulaciones** para maximizar área útil del visor).
- Agregar `/postulaciones` y `/postulaciones/:path*` a `RUTAS_SOLO_EQUIPO_INTERNO` y `config.matcher` en `frontend/src/middleware.ts`.
- En `frontend/src/components/layout/topbar.tsx`, `Admisión` ya declara `matchPrefixes: ["/convocatorias", "/postulaciones"]`.

### 2.2 Capa API tipada (`frontend/src/lib/api/ms-pos/`)
- `revision-postulaciones.types.ts`: DTOs 1:1 con `MS-POS` (`PostulacionEquipoResumenDto`, `ListaPaginadaPostulacionesDto`, `FiltrosListadoPostulaciones`, `PostulacionDetalleEquipoDto`, `RechazarDocumentoPayload`, `ReabrirSubsanacionPayload`, `AnularElegibilidadPayload`).
- `revision-postulaciones.service.ts`: llamadas vía `apiGet`/`apiPost` hacia `/api/proxy/postulaciones/...`, más helper `construirUrlArchivoDocumentoPostulacion(postulacionId, documentoRequeridoId, version?)` apuntando al proxy BFF `/api/proxy/postulaciones/api/v1/postulaciones/.../archivo`.

### 2.3 UX, Microcopy y Lenguaje Ubicuo
- **Tokens visuales** de `docs/design_system.md`: `#F97316` / `#EA580C` (marca), `#F8FAFC` / `#FFFFFF` (superficies), `#E2E8F0` (bordes), `#0F172A` / `#475569` (texto), `Plus Jakarta Sans` + `Inter`.
- **Colores de estado reutilizados de `postulante-formatters.ts`:**
  - `Recibida` → neutral
  - `En verificación` / `En revisión` → azul (`info`)
  - `En evaluación` / `Corregido` → naranja (`primary`)
  - `Otorgada` / `Aprobado` → verde (`success`)
  - `No elegible` / `Rechazada` / `Rechazado` / `No subsanado` → rojo (`danger`)
  - `Retirada` / `Cargado` → neutral
- **Cero UUIDs y cero jerga técnica:**
  - Nunca mostrar UUIDs en tablas, filtros, badges ni mensajes de error.
  - Enriquecer nombres de convocatorias y nombres de documentos requeridos consultando `MS-PRG` (con degradación elegante a etiquetas genéricas legibles si `MS-PRG` no responde).
  - Reutilizar `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`.
  - En el modal de anulación de elegibilidad (`RF-04`), usar copy de negocio (*"Se requiere verificación en dos pasos (2FA) activa en tu sesión para autorizar esta excepción"*), nunca mencionar `Keycloak`, `TOTP`, `AMR`, `ACR` ni `HTTP 403`.
  - Formularios controlados con `noValidate` y mensajes contextuales en español explicando siempre el motivo de la regla (mínimo 10 caracteres de justificación, fecha límite posterior al momento actual, etc.).
- **No KPIs redundantes:** `/postulaciones` va directo a filtros + tabla paginada limpia.
- **Visor embebido:** renderizar `<iframe>` para `application/pdf` e `<img>` con ajuste `object-contain` para `image/jpeg` / `image/png`, más botón **Abrir en pestaña nueva** / **Descargar** como respaldo.

### 2.4 Manejo de Concurrencia (`409 Conflict`)
- Al anular elegibilidad se envía siempre `versionEsperada: postulacion.version`.
- Ante `409 Conflict`, mostrar `<ProblemAlert ocultarMetadatosTecnicos />` explicando que el expediente cambió mientras se revisaba y ofrecer botón **Recargar expediente**.
- Al aprobar, rechazar o reabrir plazo, refrescar siempre el detalle real del backend para reflejar el nuevo estado, `version` e `HistorialEstados` (incluyendo la transición automática `En verificación → En evaluación` al aprobar el último documento obligatorio).

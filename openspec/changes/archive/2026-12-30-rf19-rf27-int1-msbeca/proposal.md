# Proposal

## Why

Tras completar el Bloque A (`rf15-rf17-int1-msbeca`), las secciones restantes del módulo de Becas (`/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes` y los trámites propios en `/mis-becas`) siguen exigiendo pegar UUIDs manuales porque `MS-BEC` carece de endpoints `GET` transversales paginados para desembolsos, datos de pago seguros, renovaciones, pausas y reportes académicos. Asimismo, al activarse una beca en `MS-BEC`, el usuario titular con rol `POSTULANTE` no recibe automáticamente el rol `BECARIO` en Keycloak para cargar su compromiso y operar sus gestiones propias sin intervención manual.

## What Changes

### 1. Backend `MS-BEC` (solo responsabilidades de `MS-BEC`, CQRS-Lite)
- Nuevo endpoint paginado **`GET /api/v1/becas/desembolsos`** (`pagina >= 1`, `tamanoPagina` en `1..50`):
  - Filtros opcionales: `busqueda` (código de beca, documento o programa), `estado`, `programaBecaId`, `periodoAcademicoId` y `becaId`.
  - Autorización fail-closed: `DIRECCION` (global, solo lectura), `ADMIN_FINANCIERO` (global o según alcance) y `COORDINADOR_PROGRAMA` (`programa_ids`).
  - Devuelve `PaginadoDto<DesembolsoListadoDto>` incluyendo `codigoBeca`, `programaBecaId`, `periodoAcademicoId`, `calendarioId`, `numeroCuota`, `destinatario`, `montoProgramado`, `montoEjecutado`, `fechaProgramada`, `estado`, `esVigente` e `incidenciaAbiertaId` (para resolver incidencias sin pedir `incidenciaId` UUID).
- Nuevo endpoint **`GET /api/v1/becas/{becaId}/datos-pago`**:
  - Devuelve metadatos seguros de las cuentas de pago de la beca (`datosPagoBecarioId`, `nombreBanco`, `codigoBanco`, `tipoCuenta`, `ultimosCuatroDigitos` enmascarado/opcional si aplica sin exponer nunca el número completo ni el ciphertext AES-GCM, `documentoTitular`, `estado`, `fechaRegistro`).
  - Autorización fail-closed por alcance del programa de la beca (`ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` y `DIRECCION` en solo lectura).
- Nuevo endpoint paginado **`GET /api/v1/becas/renovaciones`**:
  - Filtros opcionales: `busqueda`, `estado`, `programaBecaId`, `periodoAcademicoId` y `becaId`.
  - Autorización fail-closed: `DIRECCION` global, `COORDINADOR_PROGRAMA` por `programa_ids`, `BECARIO` por `postulante_id`.
  - Devuelve `PaginadoDto<RenovacionResumenDto>` con `codigoBeca` y `programaBecaId`.
- Nuevo endpoint paginado **`GET /api/v1/pausas`**:
  - Filtros opcionales: `busqueda`, `estado`, `tipoPausa`, `programaBecaId` y `becaId`.
  - Autorización fail-closed: `DIRECCION` global, `COORDINADOR_PROGRAMA` por `programa_ids`, `BECARIO` por `postulante_id`.
  - Devuelve `PaginadoDto<PausaResumenDto>` con `codigoBeca`, `programaBecaId`, `urlSoportePdf` resuelta, `suspensionDesembolsoId` y `fechaRevisionObligatoria`.
- Nuevo endpoint paginado **`GET /api/v1/becas/reportes-academicos`**:
  - Filtros opcionales: `busqueda`, `programaBecaId`, `periodoAcademicoId`, `estado` y `becaId`.
  - Autorización fail-closed: `DIRECCION` global, `COORDINADOR_PROGRAMA` por `programa_ids`, `BECARIO` por `postulante_id`, `ENLACE_UNIVERSIDAD` restringido a convenios/universidad autorizada.
  - Devuelve `PaginadoDto<ReporteAcademicoResumenDto>` con `codigoBeca`, `programaBecaId`, `urlComprobanteNotasFirebase` resuelta y su `evaluacion`.
- Extensión retrocompatible del evento **`BecaActivadaEvento`** y su payload de integración **`BecaActivada`**:
  - Agregar `Guid? PostulanteEstudianteId = null` al final (poblado desde `Beca.AceptarOferta(...)`), sin incluir PII y sin romper consumidores ni pruebas existentes.

### 2. Backend `MS-PLT` (Identidad — asignación automática de rol `BECARIO`)
- Ampliación del puerto `ISincronizadorUsuariosKeycloak` con `AsignarRolRealmPorPostulanteIdAsync(Guid postulanteId, string codigoRol, CancellationToken ct = default)` y resultado tipado (`Asignado`, `YaTeniaRol`, `UsuarioNoEncontrado`).
- Implementación en `SincronizadorUsuariosKeycloakHttp` (y no-op en `SincronizadorUsuariosKeycloakSinOperacion`): búsqueda exacta por atributo `postulante_id` y asignación **estrictamente aditiva** del rol `BECARIO` preservando `POSTULANTE` y roles técnicos (`default-roles-*`, `offline_access`, `uma_authorization`), sin revocar sesiones ni borrar otros roles.
- Nuevo caso de uso `ProcesarBecaActivadaCommand` / `ProcesarBecaActivadaCommandHandler` con deduplicación idempotente por `EventId` vía `IEventoIntegracionProcesadoRepository`, tolerancia ante `PostulanteEstudianteId` ausente o usuario inexistente (log estructurado + advertencia sin bucle infinito) y propagación de `DependenciaNoDisponibleException` ante fallos transitorios HTTP/timeout para habilitar reintento exponencial en MassTransit sin registrar el evento como procesado.
- Contrato local `BecaActivadaMensaje` con el URN exacto de `MS-BEC` y consumidor `BecaActivadaConsumidor` en cola dedicada `ms-plt.asignacion-rol-becario` (`ConfigureConsumeTopology = false`, `endpoint.Bind("Ascenso.Becas:BecaActivada")`).
- La separación de roles en `MS-BEC` (`CompromisosController` exige `BECARIO`) permanece intacta.

### 3. Frontend Bloque B (Next.js 15 + React 19 + Tailwind v4, cero UUIDs)
- Rediseño e integración pantalla por pantalla (usando capturas PNG de Stitch, nunca HTML crudo, reutilizando `components/ui/*`, `frontend/src/lib/validation/*`, `roles-portal.ts`, `beca-session.ts`, `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`):
  1. **`/becas/desembolsos`**: bandeja paginada real contra `GET /api/v1/becas/desembolsos`, programación eligiendo beca/periodo por nombre, actualización de datos de pago con OTP (`MS-PLT` `POST /api/v1/otp/solicitar`), ejecución con selector de cuenta vigente (`GET /{becaId}/datos-pago`), registro/resolución de incidencias sin `incidenciaId` UUID, reintento y confirmación OTP.
  2. **`/becas/renovaciones`**: bandeja paginada real contra `GET /api/v1/becas/renovaciones`, filtros legibles por programa/periodo/estado, drawer de detalle y evaluación con confirmación + validación en vivo.
  3. **`/becas/pausas`**: bandeja paginada real contra `GET /api/v1/pausas`, descarga de soporte PDF, dictamen (aprobación con `fechaRevisionObligatoria` acotada / rechazo) y reactivación seleccionando el reporte académico desde `GET /api/v1/becas/reportes-academicos?becaId=...`.
  4. **`/becas/historial` y `/becas/historial/[id]`**: directorio general paginado consumiendo `MS-AUD` `GET /api/v1/historial/becarios` (enriquecido con catálogos `MS-BEC`/`MS-PRG`/`MS-PLT` sin UUIDs) y ficha integral en `/becas/historial/[id]` consumiendo `MS-AUD` `GET /api/v1/historial/becarios/{postulanteId}` con línea de tiempo paginada y alertas de doble beneficio.
  5. **`/becas/reportes`**: dos pestañas alineadas al DDD — **Seguimiento Académico** (`MS-BEC` `GET /api/v1/becas/reportes-academicos`, evaluar/confirmar/aplicar consecuencia con OTP en revocación) y **Reportes Institucionales** (`MS-AUD` `GET /api/v1/reportes/institucional` con filtros reales por Programa, Periodo, Universidad y Carrera), retirando los stubs inexistentes `GET/POST /api/v1/becas/reportes`.
  6. **`/mis-becas`** (`frontend/src/components/becas/mis-becas-view.tsx`): integrar los 3 flujos del becario sin UUIDs (`solicitarRenovacion`, `solicitarPausa`, `registrarReporteAcademico`, tomando como referencia los contratos de `components/postulante/mis-becas-view.tsx`) con selectores de Periodo (`MS-PLT`) y Universidad Aliada (`MS-PRG`), más consulta de solicitudes y reportes propios por `becaId`, preservando las guardas RBAC de `roles-portal.ts` y `beca-session.ts`.

### Fuera de alcance
- No se modifica `MS-AUD` (se consumen sus contratos `GET /api/v1/historial/*` y `GET /api/v1/reportes/institucional` ya existentes).
- No se modifica `deploy/keycloak/ascenso-realm.json`, `MS-PRG` ni `MS-POS`.
- No se agregan endpoints ficticios `GET/POST /api/v1/becas/reportes` fuera del DDD.

## Capabilities

### New Capabilities
- `ms-beca/seguimiento-y-ciclo-vida`: consultas paginadas fail-closed para renovaciones (`GET /api/v1/becas/renovaciones`), pausas (`GET /api/v1/pausas`) y reportes académicos (`GET /api/v1/becas/reportes-academicos`).
- `ms-plt/asignacion-rol-becario`: consumo idempotente de `BecaActivada` desde RabbitMQ en `MS-PLT` y asignación aditiva del rol `BECARIO` en Keycloak por atributo `postulante_id`.

### Modified Capabilities
- `ms-beca/desembolsos-pagos`: agrega el listado transversal paginado `GET /api/v1/becas/desembolsos`, la consulta segura de metadatos de datos de pago `GET /api/v1/becas/{becaId}/datos-pago` y el campo retrocompatible `postulanteEstudianteId` en `BecaActivada`.
- `frontend/becas`: cubre las pantallas operativas de Bloque B (`/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial` + `/becas/historial/[id]`, `/becas/reportes`) y la integración de los 3 trámites del becario sin UUIDs en `/mis-becas`.

## Impact

- **Backend `Apps/services/ms-becas/`:** DTOs y filtros de lectura en `Application`, queries/handlers/validadores CQRS-Lite, implementaciones `AsNoTracking()`/`ILike` en `Infrastructure`, endpoints `[HttpGet]` y autorización fail-closed en `DesembolsosController`, `RenovacionesController`, `PausasController` y `ReportesAcademicosController`, extensión retrocompatible de `BecaActivadaEvento`/`BecaActivada` y pruebas unitarias/integración.
- **Backend `Apps/services/ms-plt/`:** extensión de `ISincronizadorUsuariosKeycloak`, `SincronizadorUsuariosKeycloakHttp` y `SincronizadorUsuariosKeycloakSinOperacion`, caso de uso `ProcesarBecaActivada`, contrato local `BecaActivadaMensaje`, `BecaActivadaConsumidor`, registro de cola dedicada en `DependencyInjection.cs` y pruebas unitarias/integración (`WireMock.Net` + `MassTransit.Testing` + PostgreSQL 17).
- **Frontend `frontend/`:** actualización de servicios en `src/lib/api/ms-becas/` y `src/lib/api/ms-aud/`, nueva ruta `src/app/(dashboard)/becas/historial/[id]/page.tsx`, rediseño de `desembolsos-view.tsx`, `renovaciones-view.tsx`, `pausas-view.tsx`, `historial-view.tsx`, `reportes-view.tsx` e integración en `components/becas/mis-becas-view.tsx`.
- **Dependencias:** consume `MS-AUD` (`HistorialController`, `ReportesController`), `MS-PRG` (programas y universidades) y `MS-PLT` (periodos académicos y OTP transaccional) a través del proxy BFF.
- **Roadmap:** completa el Bloque B de Gestión de Becas (RF-19 a RF-27 y conexión de RF-28/RF-34A en UI) y la sincronización automática de rol `BECARIO` post-activación.

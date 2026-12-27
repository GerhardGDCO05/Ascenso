# Design

## Context

El Bloque A (`rf15-rf17-int1-msbeca`, archivado en `2026-12-26-rf15-rf17-int1-msbeca`) dejó operativos en `MS-BEC` los listados paginados fail-closed `GET /api/v1/becas/ofertas` y `GET /api/v1/becas`, junto con las 5 pantallas base (`/mis-ofertas`, `/mis-becas`, `/becas/otorgamiento`, `/becas/ofertas`, `/becas/otorgadas`).

En el estado actual del repositorio:
- **`MS-BEC`:** `DesembolsosController`, `RenovacionesController`, `PausasController` y `ReportesAcademicosController` ya implementan los comandos y consultas puntuales por identificador, pero faltan sus listados `GET` transversales paginados y la consulta segura de cuentas de pago. Además, `DatosPagoBecario` almacena únicamente `NumeroCuentaCifradoAesGcm` e `ICifradorCuentaBancaria` solo declara `Cifrar(string)`.
- **`MS-BEC` → `MS-PLT`:** `Beca.AceptarOferta(...)` emite `BecaActivadaEvento`, publicado por Outbox en el intercambio `Ascenso.Becas:BecaActivada`. `MS-PLT` ya consume eventos académicos de `MS-BEC` con cola dedicada, `ConfigureConsumeTopology = false`, deduplicación vía `IEventoIntegracionProcesadoRepository` y sincronización HTTP contra Keycloak Admin REST API (`SincronizadorUsuariosKeycloakHttp`).
- **`MS-AUD`:** ya expone `GET /api/v1/historial/becarios`, `GET /api/v1/historial/becarios/{postulanteId}`, `GET /api/v1/historial/mi-historial` y `GET /api/v1/reportes/institucional`.
- **Frontend:** `frontend/src/components/postulante/mis-becas-view.tsx` (introducido en PR #150 como referencia) contiene los contratos de `solicitarRenovacion`, `solicitarPausa` y `registrarReporteAcademico`, pero la ruta activa `/mis-becas` renderiza `frontend/src/components/becas/mis-becas-view.tsx`.

## Goals / Non-Goals

**Goals:**
- Eliminar por completo los inputs manuales de UUID en las 5 vistas restantes de `/becas/*` y en los 3 trámites propios del becario en `/mis-becas`.
- Mantener autorización simétrica fail-closed en todos los nuevos endpoints `GET` de `MS-BEC` sin relajar las restricciones de escritura existentes.
- Automatizar la asignación aditiva e idempotente del rol `BECARIO` en Keycloak al recibir `BecaActivada` en `MS-PLT`, conservando intacta la separación de roles en `MS-BEC`.
- Reutilizar los contratos reales de `MS-AUD` (`HistorialController` y `ReportesController`) y retirar el consumo de stubs inexistentes (`GET/POST /api/v1/becas/reportes`).

**Non-Goals:**
- No crear migraciones EF Core (todas las tablas requeridas ya existen en `BecasDbContext` y `PlataformaDbContext`).
- No modificar `MS-AUD`, `MS-PRG`, `MS-POS` ni `deploy/keycloak/ascenso-realm.json`.
- No exponer nunca el número de cuenta completo ni el ciphertext AES-GCM en `GET /api/v1/becas/{becaId}/datos-pago`.
- No alterar el requisito `BECARIO` de `CompromisosController` ni las restricciones de escritura de `DesembolsosController`.

## Decisions

### 1. Matriz de autorización fail-closed en `MS-BEC`

Reutilizar y extender `ResolvedorAlcanceListado` (sin duplicar lógica en cada controlador) con una resolución específica por módulo:

| Endpoint | Roles permitidos | Alcance fail-closed |
| --- | --- | --- |
| `GET /api/v1/becas/desembolsos` | `DIRECCION`, `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` | `DIRECCION` y `ADMIN_FINANCIERO`: global (solo lectura para `DIRECCION`); `COORDINADOR_PROGRAMA`: `programa_ids`. |
| `GET /api/v1/becas/{becaId}/datos-pago` | `DIRECCION`, `ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` | Igual que arriba + verificación contra `ProgramaBecaId` de la beca. |
| `GET /api/v1/becas/renovaciones` | `DIRECCION`, `COORDINADOR_PROGRAMA`, `BECARIO` | `DIRECCION`: global; `COORDINADOR_PROGRAMA`: `programa_ids`; `BECARIO`: `postulante_id`. |
| `GET /api/v1/pausas` | `DIRECCION`, `COORDINADOR_PROGRAMA`, `BECARIO` | `DIRECCION`: global; `COORDINADOR_PROGRAMA`: `programa_ids`; `BECARIO`: `postulante_id`. |
| `GET /api/v1/becas/reportes-academicos` | `DIRECCION`, `COORDINADOR_PROGRAMA`, `BECARIO`, `ENLACE_UNIVERSIDAD` | `DIRECCION`: global; `COORDINADOR_PROGRAMA`: `programa_ids`; `BECARIO`: `postulante_id`; `ENLACE_UNIVERSIDAD`: filtrado por alcance de universidad verificable (`403` si no aplica). |

- En `DesembolsosController`, el atributo `[Authorize(Roles = ADMIN_FINANCIERO,COORDINADOR_PROGRAMA)]` de clase bloquea actualmente a `DIRECCION`; se moverá el atributo de roles a nivel de acción (o se usará una política/atributo de lectura específico en los `GET`) para permitir lectura global a `DIRECCION` **sin** abrir ningún `POST` de escritura financiera a `DIRECCION`.
- Se mantienen intactos los tests existentes de `DesembolsosControllerTests` y `CompromisosControllerTests`.

### 2. Consultas EF Core en `MS-BEC` (CQRS-Lite, sin N+1)

- Todas las consultas nuevas se implementan con `AsNoTracking()`, proyección directa a DTOs inmutables, filtros con `EF.Functions.ILike` para búsqueda insensible a mayúsculas y paginación estricta `Skip`/`Take` en PostgreSQL (`pagina >= 1`, `tamanoPagina` en `1..50`).
- En `GET /api/v1/becas/desembolsos`: *join* `Desembolsos` → `CalendariosDesembolso` → `Becas` y proyección de `incidenciaAbiertaId` mediante subconsulta/left join a `IncidenciasDesembolso` con estado `ABIERTA`.
- En `GET /api/v1/pausas` y `GET /api/v1/becas/reportes-academicos`: resolución de URLs firmadas/locales (`urlSoportePdf` y `urlComprobanteNotasFirebase`) vía `IAlmacenamientoArchivos.ResolverUrlLecturaAsync` **únicamente** después de autorizar y paginar.
- En `GET /api/v1/becas/{becaId}/datos-pago`: debido a que `DatosPagoBecario` solo persiste `NumeroCuentaCifradoAesGcm` y `ICifradorCuentaBancaria` no expone `Descifrar`, durante el Grupo 1 se definirá la estrategia más segura y mínima sin migrar BD (devolver metadatos seguros con `ultimosCuatroDigitos: null` / etiqueta enmascarada `"••••"` o validar si se descifra en infraestructura mediante una interfaz interna de solo lectura para extraer únicamente los últimos 4 dígitos **sin** exponer nunca el valor completo ni el ciphertext). Nunca se filtrará `NumeroCuentaCifradoAesGcm` en la respuesta HTTP.

### 3. Extensión retrocompatible de `BecaActivada` (`MS-BEC`)

- Se agrega `Guid? PostulanteEstudianteId = null` como último parámetro opcional en `BecaActivadaEvento` y en el record de integración `BecaActivada`.
- `Beca.AceptarOferta(...)` envía `PostulanteEstudianteId` al construir `BecaActivadaEvento`.
- Por ser un parámetro opcional al final, los consumidores existentes y pruebas previas mantienen compatibilidad binaria/JSON y no se agrega ningún dato personal sensible (PII).

### 4. Consumo idempotente de `BecaActivada` en `MS-PLT`

- **Puerto:** ampliar `ISincronizadorUsuariosKeycloak` con:
  - `enum ResultadoAsignacionRolExterno { Asignado, YaTeniaRol, UsuarioNoEncontrado }`
  - `Task<ResultadoAsignacionRolExterno> AsignarRolRealmPorPostulanteIdAsync(Guid postulanteId, string codigoRol, CancellationToken ct = default)`
- **Adaptador HTTP (`SincronizadorUsuariosKeycloakHttp`):**
  1. Obtener token admin (`KeycloakAdminHttpHelper.ObtenerTokenAdminAsync`).
  2. Consultar `GET admin/realms/{realm}/users?q=postulante_id:{postulanteId:D}&exact=true`.
  3. Verificar coincidencia exacta del atributo `attributes["postulante_id"]` en memoria (evita falsos positivos de búsqueda parcial). Si no hay coincidencia, retornar `UsuarioNoEncontrado`.
  4. Consultar `role-mappings/realm` del usuario. Si ya contiene `codigoRol` (`BECARIO`), retornar `YaTeniaRol`.
  5. Obtener la representación del rol de realm `BECARIO` y ejecutar `POST .../role-mappings/realm` enviando únicamente `[rolBecario]` (operación **estrictamente aditiva**: no toca `POSTULANTE`, ni `default-roles-*`, ni `offline_access`, ni `uma_authorization`, ni llama a `/logout`).
- **Idempotencia y resiliencia (`ProcesarBecaActivadaCommandHandler`):**
  1. Si `ExistePorEventIdAsync(eventId)` es verdadero, omitir sin mutar.
  2. Si `PostulanteEstudianteId` es nulo o vacío, registrar advertencia estructurada y persistir `EventoIntegracionProcesado` (evita bucle infinito).
  3. Invocar `AsignarRolRealmPorPostulanteIdAsync(postulanteId, "BECARIO", ct)`:
     - Ante `Asignado` / `YaTeniaRol`: persistir `EventoIntegracionProcesado` y confirmar con `SaveChangesAsync`.
     - Ante `UsuarioNoEncontrado`: registrar advertencia estructurada y persistir `EventoIntegracionProcesado` (evita bucle infinito en datos de prueba huérfanos).
     - Ante `DependenciaNoDisponibleException` (HTTP 5xx/429/timeout): propagar sin guardar `EventoIntegracionProcesado` para que MassTransit ejecute reintento exponencial.
- **Topología RabbitMQ (`DependencyInjection.cs`):**
  - Contrato local `BecaActivadaMensaje : SobreEventoBecas<BecaActivadaPayload>` con `[MessageUrn("Ascenso.Becas.Application.IntegracionEventos:EventoIntegracion[[Ascenso.Becas.Application.IntegracionEventos:BecaActivada]]")]`.
  - Cola dedicada `ms-plt.asignacion-rol-becario` con `ConfigureConsumeTopology = false`, `endpoint.Bind("Ascenso.Becas:BecaActivada")` y `UseMessageRetry` exponencial (5 intentos).

### 5. Frontend Bloque B (cero UUIDs, capturas PNG de Stitch)

- **Servicios API:** ampliar `desembolsos.service.ts`, `renovaciones.service.ts`, `pausas.service.ts`, `reportes-academicos.service.ts`, `types.ts` y crear `frontend/src/lib/api/ms-aud/reportes.service.ts` para `GET /api/v1/reportes/institucional`. Retirar uso de stubs inexistentes en `reportes-view.tsx`.
- **OTP en acciones críticas:** reutilizar `frontend/src/lib/api/ms-plt/otp.service.ts` (`POST /api/v1/otp/solicitar`) para actualización de datos de pago, confirmación de desembolsos y consecuencia de revocación académica.
- **Rutas nuevas/actualizadas:**
  - `/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/reportes` (2 pestañas: **Seguimiento Académico** y **Reportes Institucionales**).
  - `/becas/historial` (directorio general paginado) + nueva ruta dinámica `/becas/historial/[id]` (ficha integral + alertas de doble beneficio).
  - `/mis-becas` (`components/becas/mis-becas-view.tsx`): integrar `solicitarRenovacion`, `solicitarPausa` y `registrarReporteAcademico` con selectores de Periodo (`MS-PLT`) y Universidad Aliada (`MS-PRG`), más consulta de sus propios registros filtrados por `becaId`.
- **Calidad transversal:** `components/ui/*`, `frontend/src/lib/validation/*` (sanitización y validación `onBlur`/`onChange`), `humanizarErrorServidor` + `<ProblemAlert ocultarMetadatosTecnicos />`, guardas RBAC de `roles-portal.ts` y `beca-session.ts`.

## Risks / Trade-offs

- **Riesgo de abrir escrituras a `DIRECCION` en `DesembolsosController`:** se mitiga moviendo el atributo de roles de clase a acciones individuales y agregando pruebas de integración verificando `403` para `DIRECCION` en `POST` financieros y `200` en `GET /api/v1/becas/desembolsos`.
- **Riesgo de búsqueda parcial de `postulante_id` en Keycloak:** se mitiga verificando coincidencia exacta en el diccionario `attributes["postulante_id"]` antes de asignar el rol.
- **Riesgo de enmascarar fallos transitorios de Keycloak como advertencias:** se mitiga capturando únicamente `UsuarioNoEncontrado` como advertencia terminal y dejando propagar `DependenciaNoDisponibleException` para reintento exponencial en MassTransit.
- **Riesgo de desalineación de pruebas por nueva dependencia DI (`IConsultasBeca` / `ISincronizadorUsuariosKeycloak`):** se mitiga auditando todas las fábricas `WebApplicationFactory<Program>` tanto en `MS-BEC` como en `MS-PLT`.
- **Riesgo de UUIDs residuales en `/becas/historial` (donde `MS-AUD` devuelve IDs):** se mitiga cruzando los resultados con los catálogos reales de `MS-BEC` (`codigoBeca`), `MS-PRG` (nombre de programa) y `MS-PLT` (código/nombre de periodo), con fallback legible en español (nunca mostrar GUID crudo en UI).

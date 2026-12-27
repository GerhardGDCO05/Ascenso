# Design

## Context

`MS-BEC` actualmente solo expone consultas `GET` por identificador único (`GET /api/v1/becas/ofertas/{ofertaId}` y `GET /api/v1/becas/{becaId}`) y usa la interfaz de lectura `IConsultasBeca` implementada en `ConsultasBeca.cs` con EF Core y `AsNoTracking()`. En el frontend, las vistas `/becas/ofertas`, `/becas/otorgamiento` y `/becas/otorgadas` reutilizan el mismo path tanto para el estudiante como para el equipo interno, dependen de inputs manuales de UUID y mezclan subtítulos de portal en `topbar.tsx`. Además, `middleware.ts` ya fue endurecido para bloquear `/becas/*` a cuentas externas y habilitar `/mis-ofertas` y `/mis-becas`.

## Goals / Non-Goals

**Goals:**
- Incorporar consultas paginadas CQRS-Lite reales en `MS-BEC` (`GET /api/v1/becas/ofertas` y `GET /api/v1/becas`) reutilizando `IConsultasBeca`, `LectorClaims`, `PoliticasSeguridad` y `IAlmacenamientoArchivos`.
- Garantizar autorización simétrica fail-closed (`postulante_id` para `POSTULANTE`/`BECARIO`, `programa_ids` para `COORDINADOR_PROGRAMA`, acceso global para `DIRECCION`).
- Separar completamente el portal estudiantil (`/mis-ofertas`, `/mis-becas`) del módulo interno (`/becas/otorgamiento`, `/becas/ofertas`, `/becas/otorgadas`) en navegación y componentes React.
- Eliminar cualquier input manual de UUID en las 5 pantallas del Bloque A, reutilizando `components/ui/*`, `lib/validation/*`, `humanizarErrorServidor` y `<ProblemAlert ocultarMetadatosTecnicos />`.

**Non-Goals:**
- Modificar entidades o máquinas de estado de `Ascenso.Becas.Domain` ni crear migraciones de base de datos (los listados solo consultan columnas e índices ya existentes en `becas.beca`, `becas.oferta_beca` y `becas.compromiso_becario`).
- Tocar `MS-POS`, `MS-PRG`, `MS-PLT` o `deploy/keycloak/ascenso-realm.json` dentro de este cambio.
- Implementar las vistas del Bloque B (`/becas/desembolsos`, `/becas/renovaciones`, `/becas/pausas`, `/becas/historial`, `/becas/reportes`).

## Decisions

### 1. Reutilización de `IConsultasBeca` y `ConsultasBeca` (CQRS-Lite puro)
- **Decisión:** agregar `ListarOfertasAsync` y `ListarBecasAsync` a `IConsultasBeca` e implementarlas en `ConsultasBeca.cs` con `AsNoTracking()`, `join` explícito entre `OfertasBeca`, `Becas` y `CompromisosBecarios` (left join sin N+1), `EF.Functions.ILike` para `busqueda` y paginación `Skip`/`Take` en PostgreSQL.
- **DTOs de lectura:** crear `PaginadoDto<T>(IReadOnlyList<T> Items, int Pagina, int TamanoPagina, int TotalRegistros)`, `OfertaResumenDto`, `BecaResumenDto` y los registros de filtro `FiltroListadoOfertas` / `FiltroListadoBecas` en `Application/Otorgamiento/Dtos/` (manteniendo compatibilidad con el shape `{ items, pagina, tamanoPagina, totalRegistros }` ya esperado por `frontend/src/lib/api/ms-becas/types.ts`).
- **Casos de uso:** `ListarOfertasQuery` + `ListarOfertasHandler` + `ListarOfertasValidator` y `ListarBecasQuery` + `ListarBecasHandler` + `ListarBecasValidator` usando `IQueryDispatcher` y pasando `CancellationToken` de extremo a extremo.
- **Alternativa descartada:** agregar un nuevo repositorio genérico o traer todos los registros a memoria para filtrar (rompe el atributo de escalabilidad de `openspec/config.yaml`).

### 2. Seguridad simétrica y fail-closed en los nuevos `GET`
- **Decisión:** en `OfertasBecaController.Listar` y `BecasController.Listar`, resolver el alcance en un helper privado compartido o consistente:
  - Si `User.IsInRole(RolDireccion)`: sin restricción de `postulante_id` ni `programa_ids`.
  - Else if `User.IsInRole(RolCoordinadorPrograma)`: leer `programa_ids` con `LectorClaims`; si la colección está vacía o el query param `programaBecaId` no está incluido en ella, lanzar `OperacionNoPermitidaException` (`403`).
  - Else if `User.IsInRole(RolPostulante) || User.IsInRole(RolBecario)`: leer `postulante_id` con `LectorClaims`; si falta o no parsea como `Guid` no vacío, lanzar `OperacionNoPermitidaException` (`403`).
  - Else: lanzar `OperacionNoPermitidaException` (`403`).
- Los códigos de error mantienen el formato ProblemDetails existente de `ManejadorExcepcionesApi`.
- **Alternativa descartada:** devolver lista vacía `200 []` cuando un coordinador o postulante no tiene claim válido (oculta un problema de autorización en lugar de fallar cerrado).

### 3. Separación de rutas y UX sin UUIDs en el frontend
- **Decisión:**
  - Crear `/mis-ofertas` (`MisOfertasView`) y `/mis-becas` (`MisBecasView`) en `src/app/(dashboard)/` y `src/components/becas/`.
  - Actualizar `topbar.tsx` (`NAV_ITEMS_POSTULANTE` y `RUTAS_PORTAL_POSTULANTE`) para apuntar a `/mis-ofertas` y `/mis-becas`, retirando `/becas/ofertas` y `/becas/otorgadas` de `RUTAS_PORTAL_POSTULANTE`.
  - En `/becas/otorgamiento`, consumir `GET /api/v1/postulaciones` (`MS-POS`, filtrando postulaciones seleccionadas/otorgadas) y cruzarlas en memoria por `postulacionId` con `GET /api/v1/becas/ofertas` (`MS-BEC`), permitiendo abrir un modal contextual **Emitir oferta** sin pedir UUIDs.
  - En `/becas/ofertas` y `/becas/otorgadas`, reemplazar las cajas de consulta directa por UUID con tablas paginadas + `Drawer` de detalle lateral + selectores `<select>` de **Programa** (`MS-PRG`) y **Periodo Académico** (`MS-PLT`) cargados vía proxy BFF.
  - En cada formulario/modal, reutilizar `frontend/src/lib/validation/*` (`sanitizarMontoDecimal`, `validarEmail`, etc.), usar `noValidate`, validación en vivo (`onBlur`/`onChange`), `DateTimePicker` con cotas `min`/`max`, confirmación explícita en acciones de impacto (aceptar, rechazar, anular, suspender, reanudar, revocar) y `humanizarErrorServidor` + `<ProblemAlert ocultarMetadatosTecnicos />`.
  - Para la confirmación de revocación que exige OTP/2FA, mantener validación estricta de código sin exponer jerga de infraestructura.

### 4. Fábricas de pruebas de integración en `MS-BEC`
- Como `IConsultasBeca` se amplía con dos métodos nuevos (`ListarOfertasAsync` y `ListarBecasAsync`) y se registran dos nuevos `IQueryHandler`, se deben auditar todas las implementaciones/dobles de `IConsultasBeca` en `tests/` (`UnitTests`, `Application.Tests` e `IntegrationTests`) y todas las fábricas `WebApplicationFactory<Program>` de `MS-BEC` antes de cerrar el Grupo 4.

## Risks / Trade-offs

- **Contrato `MS-POS -> MS-BEC` al emitir oferta (`POST /api/v1/becas/ofertas`):** aunque `GET /api/v1/becas/ofertas` y `GET /api/v1/becas` funcionarán al 100% con datos reales, la emisión real de oferta desde `/becas/otorgamiento` depende de que `MS-POS` exponga todos los campos exigidos por `MS-BEC` en `/internal/v1/postulaciones/{id}/adjudicable`. Se mantiene el fallo cerrado de `MS-BEC` y el frontend humaniza cualquier error `422`/`503` sin perder el contexto.
- **Nombres de postulante en tablas internas de `MS-BEC`:** `becas.beca` almacena `numero_documento_estudiante`, `codigo_beca` y `nombre_programa_snapshot`, pero no nombres/apellidos completos del estudiante. En `/becas/ofertas` y `/becas/otorgadas` se mostrarán de forma legible el **código de beca**, la **cédula** (`numeroDocumentoEstudiante`) y el **programa** (y si `MS-POS` devuelve el nombre al cruzar en `/becas/otorgamiento`, también el nombre completo), sin agregar migraciones ni replicación innecesaria en este cambio.
- **Validación de `urlCartaPdf` en local:** cuando `Storage:Provider=Local`, `ResolverUrlLecturaAsync` resuelve la referencia según la configuración local; si un registro sembrado apunta a una ruta local inexistente, la UI degrada limpiamente el botón de descarga con mensaje claro.
- **Trabajo por capturas de Stitch:** el diseño visual de cada una de las 5 pantallas se refinará incrementalmente usando únicamente capturas PNG entregadas por el usuario (sin HTML crudo), verificando `typecheck`/`lint` y auditoría tras cada pantalla.

# Proposal

## Why

`HU 40.1` (`RF-40`, *Panel de indicadores para dirección en tiempo real*, asignado al Integrante 2 en `MS-AUD`) requiere que la Dirección de la Fundación cuente con una vista ejecutiva en tiempo real de postulantes activos por ciclo, tasa de aprobación, presupuesto gestionado/ejecutado/comprometido/disponible por moneda y becarios en riesgo de incumplimiento, actualizándose conforme ocurren los eventos de negocio sin recargar la página ni consultar ni bloquear las bases OLTP de los demás microservicios.

Hoy `MS-AUD` cuenta con el panel consolidado institucional de `RF-34` (`GET /api/v1/reportes/institucional`) servido desde cortes periódicos en memoria (`CorteReporteInstitucional`), que no calcula tasa de aprobación deduplicada, no rastrea becarios en riesgo de incumplimiento desde seguimiento académico ni difunde actualizaciones push en tiempo real mediante SignalR. Este cambio implementa el **Backend completo de `RF-40`** de forma 100 % aislada en `Apps/services/ms-aud/`, preparando los contratos exactos (REST y SignalR) que consumirá `frontend/` en el Cambio 2.

## What Changes

- **Modelo de dominio y persistencia CQRS en esquema `audit` (1 migración EF Core nueva, 5 tablas):**
  - `audit.evento_procesado_indicador`: *Idempotent Inbox* (`C8`) por `evento_origen_id` ejecutado en la misma transacción que las proyecciones.
  - `audit.indicador_direccion`: proyección agregada por `(programa_beca_id, periodo_academico_id)` (`EntidadAuditable` con `version` optimista) con `postulantes_recibidos`, `postulantes_activos_ciclo`, `becas_activadas`, `tasa_aprobacion_porcentaje` acotada a `[0, 100]`, `becarios_en_riesgo_incumplimiento` y `ultima_actualizacion_tiempo_real`.
  - `audit.indicador_direccion_presupuesto`: desglose financiero por `(programa_beca_id, periodo_academico_id, moneda)` (`EntidadAuditable` con FK a `indicador_direccion`) para `presupuesto_gestionado`, `presupuesto_ejecutado`, `presupuesto_comprometido` y `presupuesto_disponible`, evitando mezclar o duplicar conteos entre monedas.
  - `audit.estado_beca_indicador`: estado proyectado por `beca_id` para evitar doble conteo de activaciones entre `HechoReportable(BECA_ACTIVADA)` y `HechoHistorialBecario(ACTIVA)`, cumplir `DEC-03` (excluir cierres de oferta sin activación), preservar riesgo en `SUSPENDIDA` y descontar riesgo solo ante regularización académica más reciente o estado terminal.
  - `audit.estado_postulacion_indicador`: estado proyectado por `clave_postulacion` para deduplicar `postulantes_recibidos` y `postulantes_activos_ciclo`.
- **Ingesta desacoplada vía cola dedicada MassTransit:**
  - Nueva cola `ms-aud.indicadores-direccion` con `IndicadoresDireccionConsumidor` (`ConfigureConsumeTopology = false`, `ConcurrentMessageLimit = 1`, reintentos exponenciales incluyendo `ContextoBecaNoDisponibleException`) enlazada a los 5 exchanges existentes en `ms-aud` (`Ascenso.Auditoria:HechoReportable`, `Ascenso.Becas:HechoHistorialBecario`, `Ascenso.Becas:ReporteAcademicoEntregado`, `Ascenso.Becas:EvaluacionPermanenciaRegistrada` y `Ascenso.Becas:ConsecuenciaPermanenciaAplicada`), sin alterar los 5 consumidores preexistentes.
  - Protección de concurrencia en upsert dentro de la transacción de `UnitOfWork` y resolución de contexto de beca consultando primero `audit.estado_beca_indicador` y como respaldo `IContextoBecaHistorial`.
- **Difusión en tiempo real desacoplada (Arquitectura Hexagonal + SignalR):**
  - Puerto `INotificadorIndicadoresDireccion` en `Application`, implementación de respaldo `NotificadorIndicadoresDireccionNoOp` registrada con `TryAddSingleton` en `Infrastructure/DependencyInjection.cs` (protegiendo `ReporteriaAisladaTests`), e implementación SignalR registrada en `Api`.
  - Difusión estrictamente post-commit únicamente cuando hubo cambios reales, con manejo *best-effort* (`try/catch` + log de advertencia) para que ningún error de difusión falle el consumo.
- **API REST, Hub SignalR, Seguridad PBAC + 2FA (`RN-PLT-01`) y CORS:**
  - Nueva política dedicada `PoliticaIndicadoresDireccion` exigiendo permiso `reportes:leer_institucional` + `Requiere2FARequirement` (`401 SEGUNDO_FACTOR_REQUERIDO` sin 2FA, `403` sin permiso).
  - Nuevo controlador `IndicadoresDireccionController` (`GET /api/v1/indicadores/direccion`) con filtros opcionales `periodoAcademicoId`, `programaBecaId` y `moneda` (ISO 4217 de 3 letras, `400` RFC 7807 si es inválida), ejecutado exclusivamente vía `FabricaContextoReportes` (solo lectura, `AsNoTracking`, sin pasar por `CorteReporteInstitucional` ni su `SemaphoreSlim`).
  - Nuevo hub SignalR `IndicadoresDireccionHub` en `/hubs/indicadores-direccion` con `[Authorize(Policy = PoliticaIndicadoresDireccion)]`, lectura de `access_token` desde query string limitada a `/hubs/` en `ConfiguracionSeguridad.cs`, evento push ligero `IndicadoresDireccionActualizados` y política CORS `"Frontend"` en `Program.cs` (`Cors:AllowedOrigins`, fallback `http://localhost:3000` solo en `IsDevelopment()`).
- **Cumplimiento estricto de `RN-AUD-02`:** cero almacenamiento o exposición de PII socioeconómica o ingreso familiar individual en tablas, contratos REST ni eventos SignalR.

## Capabilities

### New Capabilities

- `ms-aud/indicadores-direccion`: Panel de indicadores clave en tiempo real para la Dirección (`RF-40`, `HU 40.1`), incluyendo proyecciones CQRS deduplicadas por programa/periodo y moneda, seguimiento de becarios en riesgo de incumplimiento, consulta REST filtrable de solo lectura protegida con PBAC + 2FA y notificaciones push ligeras en tiempo real.

### Modified Capabilities

- Ninguna. Las capacidades existentes de `ms-aud` (`reporte-institucional`, `historial-becario`, `impacto-donante`, `trazabilidad-auditoria`, `auditoria-externa`, `fundacion-servicio`) permanecen intactas y sin cambios de requisitos.

## Impact

- **Código afectado (aislamiento estricto):** únicamente `Apps/services/ms-aud/` (`Domain`, `Application`, `Infrastructure`, `Api` y sus proyectos de pruebas) y `openspec/changes/rf40-int2-msaud/`.
- **Cero impacto en módulos vecinos y plataforma:** no se modifican `ReportesController`, `CorteReporteInstitucional`, `ActualizadorCorteInstitucional`, políticas existentes de `RF-34`, `Directory.Packages.props`, `packages.lock.json`, otros microservicios (`ms-pos`, `ms-prg`, `ms-becas`, `ms-plt`), `compose.yaml`, `deploy/keycloak/` ni `frontend/`.
- **Dependencias:** cero paquetes NuGet nuevos (SignalR servidor y CORS forman parte del SDK `Microsoft.NET.Sdk.Web` en `.NET 10`; las pruebas reutilizan `Testcontainers.PostgreSql`, `NSubstitute`, `FluentAssertions`, `MassTransit.TestFramework` y `Microsoft.AspNetCore.Mvc.Testing` ya presentes).
- **Integración con Cambio 2 (`frontend/`):** este cambio fija los contratos estables de `GET /api/v1/indicadores/direccion` y del evento SignalR `IndicadoresDireccionActualizados` sobre `/hubs/indicadores-direccion` para su posterior consumo en el portal web.

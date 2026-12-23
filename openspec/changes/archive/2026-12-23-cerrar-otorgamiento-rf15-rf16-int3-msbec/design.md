# Design

## Context

`MS-BEC` implementa el ciclo local de otorgamiento (`RF-15`: emisión, anulación, expiración) y respuesta de oferta (`RF-16`: aceptación y rechazo) con persistencia PostgreSQL, Hangfire, Outbox de MassTransit e intenciones duraderas (`becas.intencion_emision_oferta` y `becas.intencion_aceptacion_oferta`).

En `develop`, los servicios propietarios ya exponen los contratos internos requeridos:
- `MS-PRG`: `GET /internal/v1/programas/{id}/condiciones`, `POST /internal/v1/programas/{id}/reservas`, `/confirmar`, `/activar` y `/liberar` (`ProgramasInternosController.cs`), protegidos por PBAC (`programas:leer` y `programas:asignar_cupos` en el claim `permissions`).
- `MS-POS`: `GET /internal/v1/postulaciones/{id}/adjudicable` y `POST /internal/v1/postulaciones/{id}/otorgar` (PR `#115`), autorizados con `postulaciones.internal.read` y `postulaciones.internal.write`.
- `MS-PLT`: `GET /internal/v1/periodos-academicos/actual` (`PeriodosAcademicosInternosController.cs`).
- `MS-AUD`: consumidores `DecisionAuditableConsumidor` (`Ascenso.Auditoria:DecisionAuditable`), `HechoReportableConsumidor` (`Ascenso.Auditoria:HechoReportable`) y `HechoHistorialBecarioConsumidor` (`Ascenso.Becas:HechoHistorialBecario`).

## Goals / Non-Goals

**Goals:**
- Habilitar la autenticación/autorización M2M real `MS-BEC → MS-PRG` agregando los permisos PBAC a `service-account-ms-bec-internal` en `deploy/keycloak/ascenso-realm.json` y sincronizando el fixture local de `ms-becas`.
- Desacoplar `AceptarOfertaBecaHandler` y `FinalizadorAceptacionOferta` de la disponibilidad obligatoria de `IPlanDesembolsoPrograma` (`RF-19`), manteniendo compatibilidad 100% con la creación atómica del calendario cuando el plan sí está disponible.
- Publicar `DecisionAuditable` y `HechoReportable` (`BECA_ACTIVADA`) desde `MS-BEC` hacia `MS-AUD` vía Outbox transaccional usando el namespace `Ascenso.Contratos.Auditoria`, sin romper `HechoHistorialBecario` ni los 29 eventos actuales.
- Traducir `409 TRANSICION_ESTADO_RESERVA_INVALIDA` en `ProgramasClient.CambiarEstadoReservaAsync` como rechazo de negocio `409` en lugar de `503`.
- Mantener cero migraciones EF Core y cero cambios en otros microservicios.

**Non-Goals:**
- No se implementa el endpoint `GET /internal/v1/programas/{id}/periodos/{periodoId}/plan-desembolsos` en `MS-PRG` (pertenece a `RF-19`, Integrante 4).
- No se modifica código C# en `MS-PRG`, `MS-POS`, `MS-PLT`, `MS-AUD` ni código en `frontend/`.
- No se ejecuta aún la validación E2E de `RF-18` (Fase 2).

## Decisions

### 1. Cuenta de servicio `service-account-ms-bec-internal` en Keycloak
- **Decisión:** Agregar en `deploy/keycloak/ascenso-realm.json` el objeto de usuario `service-account-ms-bec-internal` (`serviceAccountClientId: "ms-bec-internal"`, `enabled: true`) con `clientRoles: { "ascenso-permissions": ["programas:leer", "programas:asignar_cupos"] }`, y regenerar `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` con `python scripts/generar-realm-local.py`.
- **Por qué:** El clientScope `ascenso-permissions` usa `oidc-usermodel-client-role-mapper` leyendo los client roles del usuario sobre el cliente `ascenso-permissions` y emitiéndolos en el claim `permissions` (arreglo de strings), exactamente lo que valida `ProveedorPoliticasPermiso` en `MS-PRG`.

### 2. Desacoplamiento de `PlanDesembolsoPrograma?` en `RF-16`
- **Decisión:**
  - Cambiar `IntencionAceptacionOferta.Plan` de `PlanDesembolsoPrograma` a `PlanDesembolsoPrograma?` (en `IIntencionAceptacionOfertaStore.cs`). Dado que `IntencionAceptacionOfertaStore` serializa el record como JSONB en `becas.intencion_aceptacion_oferta.payload`, el cambio es retrocompatible y **no requiere migración EF Core**.
  - En `AceptarOfertaBecaHandler.HandleAsync`: si `plan is not null`, ejecutar `PlanificadorCalendarioInicial.CrearDesdePlan(beca, plan, contexto)` para validar antes de persistir la intención; si `plan is null`, omitir la creación del calendario y persistir `IntencionAceptacionOferta(..., plan: null, contexto)`.
  - En `FinalizadorAceptacionOferta.ConfirmarAsync`:
    - Si la beca ya está `ACTIVA` y la oferta `ACEPTADA` (reintento idempotente), solo exigir existencia de calendario si `intencion.Plan is not null`.
    - Al ejecutar la aceptación, si `intencion.Plan is not null`, crear y persistir `CalendarioDesembolso` + eventos `DesembolsoProgramadoEvento`; si `intencion.Plan is null`, activar la reserva en `MS-PRG`, ejecutar `beca.AceptarOferta(...)`, encolar los eventos de `Beca` y eliminar la intención en la misma transacción.
- **Alternativa descartada:** Implementar `/plan-desembolsos` en `MS-PRG` dentro de este cambio. Se descarta porque mezcla responsabilidades de `RF-19` (Integrante 4) dentro del cierre de `RF-16` (Integrante 3) y viola el aislamiento de microservicios del cambio.

### 3. Publicación de `DecisionAuditable` y `HechoReportable` hacia `MS-AUD`
- **Decisión:**
  - Crear los contratos locales en `Apps/services/ms-becas/Ascenso.Becas.Application/IntegracionEventos/Auditoria/`:
    - `EventoIntegracion<TPayload>` en el namespace `Ascenso.Contratos.Auditoria` (`eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion`, `payload`).
    - `DecisionAuditable` en `Ascenso.Contratos.Auditoria` con los 14 campos definidos en `docs/contratos/ms-aud/eventos.md`.
    - `HechoReportable` en `Ascenso.Contratos.Auditoria` con los campos definidos en `docs/contratos/ms-aud/eventos.md`.
  - Extender `IContextoOperacionActual` con propiedades opcionales con implementación por defecto (`string? RolAutor => null`, `string? NombreAutor => null`) para no romper dobles de prueba existentes; en `ContextoOperacionHttp`, leer el rol principal (`roles`) y el nombre (`name` / `preferred_username`, con fallback a `RolAutor` o `"Usuario"`). En jobs de fondo (como `ExpirarOfertaBecaJob`), resolver `rolAutor = "SISTEMA"` y `nombreAutor = "Sistema MS-BEC"`.
  - En `RegistroMensajeria.cs`, registrar los exchanges explícitos:
    - `EventoIntegracion<DecisionAuditable>` → `"Ascenso.Auditoria:DecisionAuditable"`
    - `EventoIntegracion<HechoReportable>` → `"Ascenso.Auditoria:HechoReportable"`
  - En `IOutboxBeca` / `OutboxBeca` (o mediante un método aditivo `EncolarAuditoriaAsync` / `EncolarMensajeAsync` o publicación junto con el mapeador), encolar en la misma transacción Outbox:
    - En `FinalizadorEmisionOferta`: `DecisionAuditable` (`tipoAccion = "OTORGAMIENTO"`, `entidadAfectada = "OfertaBeca"`, `idEntidadAfectada = ofertaId`, `estadoAnterior = null`, `estadoNuevo = "OTORGADA"`, `motivoJustificado = "Emisión de oferta de beca"`, `becaId`, `programaBecaId`, `postulanteEstudianteId`).
    - En `FinalizadorAceptacionOferta`: `DecisionAuditable` (`tipoAccion = "ACTIVACION"`, `entidadAfectada = "Beca"`, `idEntidadAfectada = beca.Id`, `estadoAnterior = "OTORGADA"`, `estadoNuevo = "ACTIVA"`, `motivoJustificado = "Aceptación formal de oferta por el postulante"`) + `HechoReportable` (`tipoHecho = "BECA_ACTIVADA"`, `programaBecaId`, `periodoAcademicoId`, `becaId`, `postulanteEstudianteId`).
    - En `RechazarOfertaBecaHandler`: `DecisionAuditable` (`tipoAccion = "CIERRE_OFERTA"`, `entidadAfectada = "OfertaBeca"`, `idEntidadAfectada = ofertaId`, `estadoAnterior = "OTORGADA"`, `estadoNuevo = "REVOCADA"`, `motivoJustificado = motivo o "Oferta rechazada por el postulante"`).
    - En `AnularOfertaBecaHandler`: `DecisionAuditable` (`tipoAccion = "CIERRE_OFERTA"`, `entidadAfectada = "OfertaBeca"`, `idEntidadAfectada = ofertaId`, `estadoAnterior = "OTORGADA"`, `estadoNuevo = "REVOCADA"`, `motivoJustificado = command.Justificacion`).
    - En `ExpirarOfertaBecaHandler`: `DecisionAuditable` (`tipoAccion = "CIERRE_OFERTA"`, `entidadAfectada = "OfertaBeca"`, `idEntidadAfectada = ofertaId`, `estadoAnterior = "OTORGADA"`, `estadoNuevo = "REVOCADA"`, `rolAutor = "SISTEMA"`, `nombreAutor = "Sistema MS-BEC"`, `motivoJustificado = "Oferta expirada automáticamente tras vencer el plazo de 15 días"`).
  - **Invariante clave:** `HechoHistorialBecario` (namespace `Ascenso.Becas.Application.IntegracionEventos`, exchange `Ascenso.Becas:HechoHistorialBecario`) y todos los demás 28 eventos de `MS-BEC` permanecen inalterados.

### 4. Manejo de `409 TRANSICION_ESTADO_RESERVA_INVALIDA` en `ProgramasClient`
- **Decisión:** En `ProgramasClient.CambiarEstadoReservaAsync`, cuando `respuesta.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity`, leer el cuerpo de error con `LeerError` y lanzar `await CrearRechazoAsync(respuesta, cancellationToken)` (`ReservaPresupuestoRechazadaException` con `Codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` y `CodigoHttp = 409`), igual que ya hace `ReservarAsync`.
- En `FinalizadorEmisionOferta.ConfirmarAsync`, `ReservaPresupuestoRechazadaException` no es `HttpRequestException`, por lo que se propaga directamente al middleware `ManejadorExcepcionesApi` devolviendo `409 Conflict` con `ProblemDetails` y `codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` (en vez de `503`).

## Risks / Trade-offs

- **Riesgo de pruebas existentes que asumen fallo cuando falta el plan en aceptación:** Al hacer `PlanDesembolsoPrograma?` opcional en `AceptarOfertaBecaHandler`, cualquier prueba unitaria/integración que esperaba `422 CONFIGURACION_PROGRAMA_NO_DISPONIBLE` al aceptar sin plan deberá actualizarse para validar el nuevo comportamiento esperado (activación exitosa sin calendario, manteniendo la prueba de error cuando el plan *sí* existe pero es inválido).
- **Riesgo de `DecisionAuditable` incompleto en `MS-AUD`:** `MS-AUD` envía a `ms-aud.registro-auditoria_error` cualquier `DecisionAuditable` con campos obligatorios vacíos (`rolAutor`, `nombreAutor`, `motivoJustificado`). Mitigación: garantizar valores por defecto no vacíos en el constructor/fábrica de `DecisionAuditable` y cubrirlo con pruebas unitarias y de serialización JSON.
- **Riesgo de desfase en `IntencionEmisionOferta` tras `409` en `/confirmar`:** Si una reserva expira antes de `/confirmar`, el job de reconciliación no debe reintentar infinitamente una reserva ya expirada. Mitigación: al recibir `ReservaPresupuestoRechazadaException` (`TRANSICION_ESTADO_RESERVA_INVALIDA`), documentar/verificar si `FinalizadorEmisionOferta` elimina la intención en una operación de limpieza o la deja para inspección sin bloquear otras emisiones.

## Migration Plan

- **Migraciones EF Core:** Ninguna (cero cambios de esquema en PostgreSQL).
- **Keycloak:** Regenerar el fixture local con `python scripts/generar-realm-local.py` y verificar con `--check`.
- **Rollback:** Revertir la rama antes de merge a `develop` no deja cambios irreversibles en base de datos ni en otros microservicios.

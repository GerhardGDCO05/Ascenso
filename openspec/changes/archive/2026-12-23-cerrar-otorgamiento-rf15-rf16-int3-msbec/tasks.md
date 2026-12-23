# Tasks — cerrar-otorgamiento-rf15-rf16-int3-msbec

## 1. Identidad M2M en Keycloak (`RF-15`, `RF-16`)

- [x] 1.1 Verificar aprovisionamiento de `service-account-ms-bec-internal` con `programas:leer` y `programas:asignar_cupos` en `ascenso-permissions` (confirmado ya presente en `Apps/services/ms-becas/deploy/local/keycloak-overlay.json`, respetando la restricción de `scripts/generar-realm-local.py` de no incluir `users` en `deploy/keycloak/ascenso-realm.json`) y conservación de `defaultClientScopes` de `ms-bec-internal`.
- [x] 1.2 Verificar sincronización estricta de `Apps/services/ms-becas/deploy/keycloak/ascenso-realm.json` con `python scripts/generar-realm-local.py --check` (`EXIT=0`).

## 2. Desacoplamiento de `RF-16` respecto a `RF-19` en `MS-BEC`

- [x] 2.1 Actualizar `IntencionAceptacionOferta` en `Ascenso.Becas.Application/Otorgamiento/Puertos/IIntencionAceptacionOfertaStore.cs` para permitir `PlanDesembolsoPrograma? Plan` (sin migración EF Core, conservando serialización JSONB).
- [x] 2.2 Actualizar `AceptarOfertaBecaHandler.cs` para validar el plan solo cuando `IPlanDesembolsoPrograma.ObtenerAsync(...)` devuelve un valor no nulo y persistir la intención con `Plan = null` cuando el contrato de `RF-19` no está disponible.
- [x] 2.3 Actualizar `FinalizadorAceptacionOferta.cs` para activar la reserva en `MS-PRG`, transicionar `OfertaBeca → ACEPTADA` y `Beca → ACTIVA`, encolar los eventos de `Beca` y cancelar el job de Hangfire aun cuando `intencion.Plan` sea `null`, creando y persistiendo `CalendarioDesembolso` + `DesembolsoProgramadoEvento` únicamente cuando `intencion.Plan` esté presente (incluyendo el camino de reintento idempotente).
- [x] 2.4 Agregar y ajustar pruebas unitarias (`Ascenso.Becas.Application.Tests`) e integración (`Ascenso.Becas.IntegrationTests`) cubriendo: aceptación exitosa con `Plan = null` (sin calendario creado), aceptación exitosa con `Plan` válido (con calendario atómico) y rechazo si el `Plan` devuelto es inválido.

## 3. Publicación de `DecisionAuditable` y `HechoReportable` hacia `MS-AUD`

- [x] 3.1 Declarar en `Ascenso.Becas.Application/IntegracionEventos/Auditoria/` los contratos locales en el namespace `Ascenso.Contratos.Auditoria`: `EventoIntegracion<TPayload>`, `DecisionAuditable` (14 campos según `docs/contratos/ms-aud/eventos.md`) y `HechoReportable`.
- [x] 3.2 Extender `IContextoOperacionActual` con propiedades opcionales con valor por defecto (`RolAutor`, `NombreAutor`) e implementarlas en `ContextoOperacionHttp` leyendo claims JWT (`roles`, `name`/`preferred_username`) con fallback seguro para trabajos en segundo plano (`SISTEMA` / `"Sistema MS-BEC"`).
- [x] 3.3 Registrar en `RegistroMensajeria.cs` los exchanges explícitos `Ascenso.Auditoria:DecisionAuditable` y `Ascenso.Auditoria:HechoReportable` con Outbox transaccional, y ampliar `IOutboxBeca` / `OutboxBeca` con soporte para encolar mensajes de auditoría sin alterar `HechoHistorialBecario` ni los 29 eventos existentes de `MS-BEC`.
- [x] 3.4 Encolar `DecisionAuditable` vía Outbox en las transiciones de otorgamiento: `OTORGAMIENTO` en `FinalizadorEmisionOferta`, `ACTIVACION` en `FinalizadorAceptacionOferta`, y `CIERRE_OFERTA` (nunca `REVOCACION`, `DEC-03`) en `RechazarOfertaBecaHandler`, `AnularOfertaBecaHandler` y `ExpirarOfertaBecaHandler`.
- [x] 3.5 Encolar `HechoReportable` (`tipoHecho = "BECA_ACTIVADA"`, sin PII) vía Outbox en `FinalizadorAceptacionOferta` al confirmar la activación de la beca.
- [x] 3.6 Agregar pruebas de aplicación y contrato/mensajería verificando serialización JSON, namespace `Ascenso.Contratos.Auditoria`, exchanges configurados, obligatoriedad de `rolAutor`/`nombreAutor`/`motivoJustificado`, `tipoAccion = CIERRE_OFERTA` en rechazo/anulación/expiración y no regresión en `HechoHistorialBecario`.

## 4. Tolerancia ante reserva expirada en `MS-PRG`

- [x] 4.1 Actualizar `ProgramasClient.CambiarEstadoReservaAsync` para traducir respuestas `409 Conflict` / `422 Unprocessable Entity` mediante `CrearRechazoAsync` (propagando `ReservaPresupuestoRechazadaException` con `Codigo = "TRANSICION_ESTADO_RESERVA_INVALIDA"` y `CodigoHttp = 409` en lugar de `HttpRequestException` → `503`).
- [x] 4.2 Verificar en `FinalizadorEmisionOferta` y en `ManejadorExcepcionesApi` que `409 TRANSICION_ESTADO_RESERVA_INVALIDA` al confirmar una reserva vencida responde `409 Conflict` con `ProblemDetails` y no deja estado parcial; agregar pruebas unitarias y WireMock en `ClientesInternosTests`.

## 5. Verificación integral, contratos y cierre de tracking

- [x] 5.1 Ejecutar la suite completa de `ms-becas` (`Domain`, `Application`, `Architecture`, `Integration` con Docker Desktop activo) en `Release`: `dotnet restore --locked-mode`, `dotnet build --no-restore -c Release -warnaserror`, verificación de formato y `dotnet test --no-build -c Release` (995/995 pruebas en verde).
- [x] 5.2 Actualizar la documentación de contratos en `docs/contratos/ms-bec/` (`identidad-integraciones.md`, `eventos.md`, `evidencia-rf.md`) reflejando los contratos reales validados con `MS-PRG`, `MS-POS`, `MS-PLT` y los nuevos eventos hacia `MS-AUD`.
- [x] 5.3 Actualizar el tracking de cierre: marcar `[x]` las tareas `15.1`, `15.3`, `15.4` y `15.6` en `openspec/changes/tech-bootstrap-int4-msbeca/tasks.md` y marcar `[x]` **RF-15** y **RF-16** en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.

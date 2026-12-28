# Proposal

## Why

Para cerrar **RF-23 (Reporte de estado financiero por programa)** cumpliendo **DDD V7 §2.2**, **`RN-PRG-03`** y **`DEC-03`**, `MS-PRG` presenta hoy dos brechas respecto al contrato acordado con `MS-AUD`: (1) las reservas de renovación en curso se acumulan mezcladas dentro de `presupuesto_reservado` sin separarse en su bolsa propia (`reservasRenovacionEnCurso` vs. `comprometidoOfertasPendientes`), y (2) las mutaciones presupuestarias y de cupos (`reajuste`, `desembolso confirmado`, `suspensión`, `reanudación`, `revocación`, `conclusión`, reservas, activaciones, liberaciones, expiraciones y cierre) no publican un evento financiero unificado con snapshot completo y `aggregateVersion` monótono hacia `MS-AUD`. Resolver ambas brechas en `MS-PRG` entrega la fuente de verdad contable completa para que `MS-AUD` construya su proyección de RF-23 sin acoplamiento síncrono ni doble contabilización.

## What Changes

- **Separación de bolsa de renovaciones en `ProgramaBeca` (1 migración EF Core aditiva):**
  - Incorporar la propiedad de dominio `ReservasRenovacionEnCurso` (columna `reservas_renovacion_en_curso` `decimal(18,2)` con valor por defecto `0.00`) en `ProgramaBeca` y actualizar el `CHECK` constraint `ck_programa_beca_presupuesto_dentro_de_limite` para conservar intacto `RN-PRG-03`.
  - Enrutar `TipoReservaPresupuestaria.Renovacion` hacia `ReservasRenovacionEnCurso` y `TipoReservaPresupuestaria.OfertaBeca` hacia `PresupuestoReservado` en `ReservarPresupuestoInternoAtomicoAsync`, `ActivarReservaInterna`, `LiberarReservaInterna` y `ExpirarReservaPendiente` (tanto dominio como `ExpirarReservaPendienteAtomicaAsync`).
- **Ampliación retrocompatible de `GET /api/v1/programas/{programaId}/balance`:**
  - Exponer de forma aditiva `comprometidoOfertasPendientes` y `reservasRenovacionEnCurso` en `BalancePresupuestarioProgramaResponse`, manteniendo `presupuestoReservado` (`comprometidoOfertasPendientes + reservasRenovacionEnCurso`) y todos los campos y nombres previos intactos para preservar 100% de compatibilidad con `frontend/`.
- **Publicación atómica vía Outbox del evento unificado `MovimientoFinancieroPrograma` (`MS-PRG` → `MS-AUD`):**
  - Declarar el contrato `MovimientoFinancieroPrograma` envuelto en `EventoIntegracion<MovimientoFinancieroPrograma>` (sobre con `eventId`, `occurredAt`, `correlationId`, `producer = "ms-prg"`, `aggregateId = programaBecaId`, `aggregateVersion` monótono y `version = 1`) en el exchange explícito `Ascenso.Programas:MovimientoFinancieroPrograma` (`fanout`, routing key `""`) en `RabbitMq` e `InMemory`.
  - Publicarlo atómicamente vía MassTransit EF Core Outbox en todas las operaciones financieras y de cupos (`ASIGNACION_PRESUPUESTO`, `REAJUSTE_DONANTE`, `RESERVA_OFERTA`, `RESERVA_RENOVACION`, `ACTIVACION_RESERVA`, `LIBERACION_RESERVA`, `EXPIRACION_RESERVA`, `DESEMBOLSO_CONFIRMADO`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `CONCLUSION_BECA`, `CIERRE_PERIODO`), incluyendo `tipoCierre` según `DEC-03`, `monto`, `moneda` y el snapshot completo del balance y conteos/cupos.
  - Conservar intacto `EventoIntegracion<HechoReportable>` para RF-33, RF-34 y RF-40.
- **Pruebas de integración reales en PostgreSQL 16 + Outbox (`Testcontainers`):**
  - Verificar en una suite dedicada del ciclo financiero completo que `GET /balance` cuadra al centavo con el snapshot en `programas.outbox_message`, que `aggregateVersion` crece estrictamente, que `tipoCierre` distingue cierres de oferta vs. revocación definitiva (`DEC-03`) y que los replays idempotentes y rechazos `409` no duplican mensajes en Outbox.
- **Contratos oficiales de `MS-PRG`:**
  - Actualizar `docs/contratos/ms-prg/eventos.md` (con el `record` C# exacto listo para copiar en `MS-AUD`, matriz de `tipoOperacion`, `tipoCierre` y reglas de deduplicación), `docs/contratos/ms-prg/asyncapi.json` (AsyncAPI 3.0.0 válido) y `docs/contratos/ms-prg/evidencia-integracion.md` (sección RF-23).

## Capabilities

### New Capabilities

_(Ninguna capacidad nueva; el cambio amplía capacidades ya existentes en `ms-prg`.)_

### Modified Capabilities

- `ms-prg/presupuesto`: Separar la bolsa `reservasRenovacionEnCurso` de `comprometidoOfertasPendientes` en el agregado `ProgramaBeca` y su persistencia bajo `RN-PRG-03`, exponer ambos campos de forma aditiva y retrocompatible en `GET /api/v1/programas/{programaId}/balance`, y validar mediante pruebas PostgreSQL + Outbox el cuadre del balance en todo el ciclo financiero de RF-23.
- `ms-prg/mensajeria`: Configurar el exchange explícito `Ascenso.Programas:MovimientoFinancieroPrograma` y publicar atómicamente vía Outbox el evento unificado `EventoIntegracion<MovimientoFinancieroPrograma>` v1 con snapshot completo de bolsas/cupos, `aggregateVersion` monótono y `tipoCierre` (`DEC-03`) en toda mutación financiera o de cupos de `MS-PRG`, manteniendo intacto `HechoReportable`.

## Impact

- **Código afectado (exclusivamente en `Apps/services/ms-prg/`):**
  - `Ascenso.Programas.Domain`: `ProgramaBeca`, eventos de dominio si aplica.
  - `Ascenso.Programas.Application`: `BalancePresupuestarioProgramaResponse`, `ProgramaBecaMapeador`, contrato `MovimientoFinancieroPrograma` y ampliación del sobre `EventoIntegracion<T>` con `version` si corresponde, helper/servicio de construcción de snapshot, y handlers que mutan presupuesto o cupos (`AsignarPresupuestoDonantes`, `ReajustarPresupuestoDonante`, `ReservarPresupuestoInterno`, `ReservarPresupuestoPrograma`, `ConfirmarReservaPresupuesto`, `ActivarReservaInterna`, `LiberarReservaInterna`, `LiberarReservaPresupuesto`, `ExpirarReservasPendientes`, `RegistrarMovimientoPresupuestoInterno`, `LiberarCupoOcupadoInterno`, `CerrarPeriodoPrograma`).
  - `Ascenso.Programas.Infrastructure`: `ProgramaBecaConfiguracion`, `ProgramaBecaRepository`, `DependencyInjection` (topología MassTransit) y 1 nueva migración EF Core aditiva (`AgregarReservasRenovacionEnCurso`).
  - `tests/`: pruebas unitarias de dominio/aplicación y nueva suite de integración PostgreSQL 16 + Outbox para RF-23.
- **Documentación afectada:** `docs/contratos/ms-prg/eventos.md`, `docs/contratos/ms-prg/asyncapi.json`, `docs/contratos/ms-prg/evidencia-integracion.md`.
- **Fuera de alcance (NO modificar):** `Apps/services/ms-aud/`, `Apps/services/ms-becas/`, `Apps/services/ms-postulaciones/`, `Apps/services/ms-plt/`, `frontend/` y `compose.yaml`.

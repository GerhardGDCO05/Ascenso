# Design

## Context

Los eventos existentes de `MS-BEC` no traen montos, universidad ni carrera, y `MS-PRG` expone el presupuesto por consulta interna. Para no acoplar `MS-AUD` a las bases de otros servicios, se define un contrato propio de reportería, como se hizo con `DecisionAuditable`.

## Goals / Non-Goals

**Goals:** proyección idempotente e inmutable, indicadores globales filtrables y balance presupuestario por moneda.

**Non-Goals:** procesamiento en segundo plano y aislamiento de la carga (`HU-34B`); pantallas del frontend.

## Decisions

1. **Contrato `HechoReportable`.** Un solo payload con `tipoHecho` y campos opcionales según el tipo. Los productores publican hechos ya ocurridos y no se envía ningún dato personal.
2. **Becarios activos.** Becas con `BECA_ACTIVADA` que no tienen un `BECA_FINALIZADA` posterior, sin importar el orden de llegada.
3. **Balance por moneda.** Desembolsado = confirmados − revertidos. No se convierten monedas: cada moneda tiene su propio balance.
4. **Montos.** `numeric(18,2)`, con una restricción que impide montos negativos.
5. **PBAC.** El permiso `reportes:leer_institucional` se asigna por defecto solo a `DIRECCION`.

## Risks / Trade-offs

- **[Riesgo] Los productores aún no publican `HechoReportable`** → el contrato queda documentado y el panel funciona con lo que llegue; se coordina con `MS-POS`, `MS-BEC` y `MS-PRG`.
- **[Trade-off] Cálculo al vuelo** → con volúmenes altos se mueve a segundo plano en `HU-34B`.

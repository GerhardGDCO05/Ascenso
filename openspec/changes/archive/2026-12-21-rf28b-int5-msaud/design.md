# Design

## Context

`HU-28A` dejó el read model `audit.evento_historial_becario`. Los hechos con `tipoEntidad = BECA` reflejan los cambios de estado de cada beca, y `MS-BEC` puede entregarlos fuera de orden.

## Goals / Non-Goals

**Goals:** ficha integral, regla de no doble beneficio, búsqueda por programa o periodo y trazabilidad de la consulta.

**Non-Goals:** búsqueda por documento o nombre (datos de `MS-POS`) y pantallas del frontend.

## Decisions

1. **Último estado por beca.** Para una persona se agrupa en memoria (pocas becas). En la búsqueda por programa, una subconsulta correlacionada elige el hecho más reciente de cada beca (`fecha_hecho` y `id` como desempate), así el orden de llegada no importa.
2. **Regla de dominio.** `DetectorDobleBeneficio` es un servicio de dominio puro: agrupa las becas `ACTIVA` por periodo y alerta cuando hay más de una.
3. **Constancia antes de responder.** `RegistroAccesoConsulta` se guarda en su propia transacción antes de leer, y reutiliza la función `audit.bloquear_modificacion_historial()` en sus triggers.
4. **PBAC.** El permiso `historial:leer` decide el acceso. El identificador del consultor sale del claim `sub` y los roles del claim `roles` solo se registran.

## Risks / Trade-offs

- **[Riesgo] El permiso aún no existe en el realm** → declarado en el estándar; se coordina con identidad (`MS-PLT`).
- **[Trade-off] La constancia se guarda aunque la lectura falle después** → se prefiere registrar de más que dejar una consulta sin rastro.

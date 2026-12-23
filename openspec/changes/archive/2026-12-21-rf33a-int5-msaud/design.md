# Design

## Context

`MS-AUD` ya proyecta `HechoReportable` para el panel de Dirección (`HU-34A`). El impacto a donantes necesita además saber qué donante financia cada programa, el rango de ingreso de cada becario y sus resultados académicos. El ingreso exacto nunca debe salir de `MS-POS`.

## Goals / Non-Goals

**Goals:** reporte agregado y anonimizado por donante, consentimiento gestionado por el propio becario y protección en el motor de base de datos.

**Non-Goals:** exportación a PDF o Excel con sello institucional (`HU-33B`); portal de autoservicio para donantes (fuera de alcance, `DEC-06`).

## Decisions

1. **Ampliar `HechoReportable`** con campos opcionales en lugar de crear otro contrato: se reutilizan la cola, el consumidor, la idempotencia y la tabla de `HU-34A`.
2. **Rango como código.** `rangoIngresoFamiliar` debe empezar por letra y solo contener letras, dígitos y `_`. Así se rechaza un monto enviado por error.
3. **Umbral de anonimato de 3.** Las categorías con menos de 3 becarios se agrupan en `OTROS` y el promedio se oculta si hay menos de 3 notas, para que nadie sea identificable por descarte.
4. **Consentimiento en `MS-AUD`.** `ConsentimientoDatosBecario` es la primera entidad mutable del servicio: usa `version` como token de concurrencia y un índice único parcial (`revocado = false`) por beca y donante. Un trigger solo permite pasar de vigente a revocado.
5. **Propiedad de la beca.** Se verifica con el historial proyectado de `MS-BEC` (`HU-28A`): la beca debe estar entre las becas del postulante del token.
6. **Ejecución por programa.** Lo desembolsado es el total de los programas que financia el donante; si un programa tiene varios donantes, el reporte lo indica en la lista de programas.

## Risks / Trade-offs

- **[Riesgo] Los productores aún no publican los tipos nuevos** → contrato documentado; el reporte funciona con lo que llegue.
- **[Trade-off] Desembolsos a nivel de programa** → no se reparte por donante hasta que `MS-PRG` publique la proporción de cada aporte.

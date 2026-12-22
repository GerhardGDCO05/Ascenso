# Design

## Context

`HU-36A` guarda las plantillas. La proyección `audit.hecho_reporte_institucional` ya recibe presupuestos, aportes de donantes, desembolsos y activaciones de becas desde los otros microservicios (`HU-34A`).

## Goals / Non-Goals

**Goals:** ZIP con formatos estándar (CSV, PDF o Excel, JSON), sumas comprobadas antes de entregar y constancia verificable.

**Non-Goals:** adjuntar comprobantes escaneados de los desembolsos. Viven en MS-PRG; `respaldos_contables.csv` lleva el `evento_origen_id` de cada movimiento para rastrearlos.

## Decisions

1. **La verificación relee los archivos, no los datos.** El generador escribe los CSV y vuelve a leerlos; el dominio compara esas sumas con el resumen. Así se detectan errores de serialización o redondeo, no solo de cálculo. El detalle de desembolsos se suma aunque la plantilla no lo incluya en el ZIP.
2. **Montos con signo en `desembolsos.csv`.** La columna `monto_neto` resta los revertidos, para que el auditor obtenga el neto con una suma simple.
3. **Filtro de universidades.** Se aplica a los hechos de beca. Los hechos de nivel programa (presupuesto y aportes, sin universidad) se conservan, para no perder el contexto del financiamiento.
4. **Manifiesto con huellas por archivo y huella del ZIP en la constancia.** El ZIP no puede contener su propia huella; viaja en `X-Hash-Sha256` y queda registrada. Las entradas del ZIP tienen fecha fija para que el contenido no varíe con el reloj.
5. **CSV defensivo.** Se neutralizan comas, comillas, saltos de línea e inicios de fórmula (`=`, `+`, `@`), y se incluye BOM UTF-8 para Excel.
6. **Segundo factor dos veces.** La política lo exige en la petición, y el comando lo recibe como dato para que la constancia lo registre y el dominio lo exija (`verificado2FAEnSolicitud`).

## Risks / Trade-offs

- **[Riesgo] Paquetes grandes en memoria** → el alcance está acotado por periodos y la proyección solo guarda hechos agregables. Si crece, el generador puede pasar a escribir por streaming.

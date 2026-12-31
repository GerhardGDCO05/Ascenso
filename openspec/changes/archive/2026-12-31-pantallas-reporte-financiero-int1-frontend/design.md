## Context
El balance operativo procede de MS-PRG. El reporte de MS-AUD se proyecta por eventos y puede tener un corte anterior.

## Goals / Non-Goals
Mostrar el corte y exportar sin alterar el balance, los permisos ni los contratos.

## Decisions
Compartir selector y conservar la bitácora dentro de Balance. Montar el reporte por programa y cancelar solicitudes al salir. Usar los totales oficiales, catálogo de periodos y nombre público para la descarga. El servidor aplica el alcance y la verificación en dos pasos.

## Risks / Trade-offs
Un programa sin corte devuelve 404. Se distingue de permisos insuficientes y fallos de red. La exportación usa el último corte al momento de la solicitud.

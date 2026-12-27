# Design

## Decisions

1. **Mismo sistema de diseño.** Encabezado con insignia, `KpiCard`, caja de filtros, tabla, `Pagination`, `EmptyState`, `ProblemAlert` y `Drawer`, igual que `/donantes` e `/indicadores`.
2. **Sin identificadores a mano.** El programa se elige de un catálogo de `MS-PRG`; persona, beca y responsable se filtran desde el detalle de un registro y se muestran como chips removibles.
3. **Fechas en hora de Caracas.** «Desde» y «Hasta» se envían como inicio y fin del día en UTC-4; un rango invertido no consulta y muestra un aviso.
4. **Solo lectura.** No hay acciones de edición ni borrado, coherente con `RN-AUD-01`.
5. **Fallo cerrado.** El middleware redirige si el token no trae `auditoria:leer`; el menú oculta la entrada.

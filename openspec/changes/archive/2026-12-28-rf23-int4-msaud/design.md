## Context

MS-PRG es dueño del balance. Su contrato v1 envía el identificador de periodo como texto. El estado financiero llega completo y el importe liberado por revocación llega por movimiento.

## Decisions

- Persistir en PostgreSQL cada corte inmutable por eventId y programa/version. La misma inserción sirve de Inbox. Consultar la versión mayor y sumar solo revocaciones definitivas del periodo, incluso si llegan tarde. Así un mensaje antiguo no sustituye el saldo ni se cuentan dos veces desembolsos.
- Mantener los valores decimales y la fórmula de RN-PRG-03. El total liberado ya está reflejado en disponible.
- Usar programas:leer, los perfiles de HU 23.1, 2FA y programa_ids para coordinadores. Ofrecer XLSX agregado con registro de autor, fecha y huella. Descargar directamente sin publicar enlaces externos.
- Usar la fábrica de lectura aislada. No consultar MS-PRG en producción para elaborar el reporte.

## Risks / Trade-offs

El histórico liberado requiere la entrega de todas las revocaciones. La cola debe existir antes de los movimientos o recibir una reentrega. Un programa sin proyección devuelve 404.

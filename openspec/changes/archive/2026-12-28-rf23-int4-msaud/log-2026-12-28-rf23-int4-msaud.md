# Bitácora de RF-23 · Reporte de estado financiero por programa

28 de diciembre de 2026. Rama `feature/rf23-reporte-financiero-programa`, base `52d5760d` de MS-PRG.

- MS-AUD consume MovimientoFinancieroPrograma v1 y conserva cortes por evento y versión, con lectura aislada y control de reentregas.
- Se incorporaron la consulta por programa y la exportación XLSX con segundo factor, alcance y registro de la huella SHA-256.
- Pasaron 428 pruebas de MS-AUD en Release. La prueba conjunta con PostgreSQL y RabbitMQ verificó 18 eventos y 14 cortes de las 13 operaciones contra el balance de MS-PRG. La autenticación se simuló en el servidor de pruebas.
- Se actualizaron ambos roadmaps y se sincronizaron dos requisitos y tres escenarios en la especificación principal de MS-AUD.

[Resultados y límites de la prueba](../../../../docs/contratos/ms-aud/evidencia-rf23.md)

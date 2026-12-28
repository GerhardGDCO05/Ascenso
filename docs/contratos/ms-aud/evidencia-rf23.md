# RF-23 · Verificación de MS-PRG y MS-AUD

28 de diciembre de 2026. Rama `feature/rf23-reporte-financiero-programa`,
base `52d5760d` y cambios locales de MS-AUD. [Contrato de lectura y exportación](eventos.md#rf-23--estado-financiero-por-programa).

## Método y alcance

Se instrumentaron copias temporales de los proyectos de pruebas. La prueba
`OutboxMovimientoFinancieroRf23IntegrationTests` de MS-PRG creó un programa
sintético y ejecutó los comandos del ciclo de financiación con PostgreSQL 16.
Se configuró RabbitMQ 4 en lugar del bus en memoria. Un trigger exclusivo
de la base de prueba copió las filas de Outbox antes de su despacho para
conservar las comprobaciones originales. El bus entregó los eventos reales
a la cola de MS-AUD, con PostgreSQL 17 y la migración de RF-23.

En cada paso se consultó por HTTP `GET /api/v1/programas/{programaId}/balance`
en MS-PRG. Se esperó a que MS-AUD procesara la cantidad esperada de eventos
y se consultó `GET /api/v1/reportes/programas/{programaId}/financiero`.
Los dos servidores usaron WebApplicationFactory. MS-AUD usó autenticación
de pruebas con rol ADMIN_FINANCIERO, permiso programas:leer y amr totp.
No se validó la emisión de tokens por Keycloak ni se usó el entorno desplegado.
El arnés conjunto fue temporal. Las pruebas del consumidor, de concurrencia,
de la API y del XLSX permanecen en la solución de MS-AUD.

## Comparación

Programa `01a13f01-1d00-71b0-8685-7c9fd7164eff`. Importes en USD.
Coincidieron la versión del evento, el identificador del programa, la moneda y
todos los campos numéricos de la respuesta de balance en 14 de 14 cortes.
Se compararon ejecutado con montoDesembolsadoEjecutado, cuposOcupados con
cuposOcupadosActivos y cuposReservados con cuposRetenidosEnOfertas.
Se observaron 18 mensajes financieros, cero pendientes y ninguna cola de error.

| Versión | Última operación | Asignado | Comprometido | Desembolsado | Disponible | Liberado por revocación | Cupos libres |
| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 3 | ASIGNACION_PRESUPUESTO | 15000.00 | 0.00 | 0.00 | 15000.00 | 0.00 | 5 |
| 4 | REAJUSTE_DONANTE | 14000.00 | 0.00 | 0.00 | 14000.00 | 0.00 | 5 |
| 7 | RESERVA_OFERTA | 14000.00 | 2000.00 | 0.00 | 12000.00 | 0.00 | 4 |
| 8 | RESERVA_RENOVACION | 14000.00 | 3500.00 | 0.00 | 10500.00 | 0.00 | 4 |
| 10 | ACTIVACION_RESERVA | 14000.00 | 3500.00 | 0.00 | 10500.00 | 0.00 | 4 |
| 11 | DESEMBOLSO_CONFIRMADO | 14000.00 | 3000.00 | 500.00 | 10500.00 | 0.00 | 4 |
| 12 | SUSPENSION | 14000.00 | 3000.00 | 500.00 | 10500.00 | 0.00 | 4 |
| 13 | REANUDACION | 14000.00 | 3000.00 | 500.00 | 10500.00 | 0.00 | 4 |
| 14 | REVOCACION | 14000.00 | 1500.00 | 500.00 | 12000.00 | 1500.00 | 5 |
| 15 | LIBERACION_RESERVA | 14000.00 | 0.00 | 500.00 | 13500.00 | 1500.00 | 5 |
| 16 | RESERVA_OFERTA | 14000.00 | 1000.00 | 500.00 | 12500.00 | 1500.00 | 4 |
| 17 | EXPIRACION_RESERVA | 14000.00 | 0.00 | 500.00 | 13500.00 | 1500.00 | 5 |
| 22 | CONCLUSION_BECA | 14000.00 | 0.00 | 1500.00 | 12500.00 | 1500.00 | 5 |
| 23 | CIERRE_PERIODO | 14000.00 | 0.00 | 1500.00 | 12500.00 | 1500.00 | 5 |

La reserva de oferta ocurrió dos veces. El rechazo y la expiración de ofertas
no aumentaron lo liberado por revocación. En el XLSX final se comprobaron
las celdas B7, B8, B9, B14, B15 y B21 contra el corte 23.

## Regresión

MS-AUD en Release pasó 187 pruebas de dominio, 87 de aplicación, 9 de
arquitectura y 145 de integración. La prueba con PostgreSQL incluye una
revocación anterior recibida en paralelo dos veces, un periodo distinto,
colisión de identidad, acceso denegado, falta de segundo factor y comprobación
del SHA-256 del XLSX. La fábrica compartida conserva las dependencias reales
de reportería y el esquema de prueba admite programa_ids. El modelo de EF
coincide con la migración. No se modificó el código de MS-PRG ni MS-BEC.

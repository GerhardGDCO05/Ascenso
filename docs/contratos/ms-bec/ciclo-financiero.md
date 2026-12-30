# Ciclo financiero de la beca

Corrección del 30 de diciembre de 2026, RF-19, RF-22, RF-23 y RF-26. MS-PRG lleva los fondos y cupos. MS-BEC conserva las decisiones, los acuses y las relaciones entre becas. MS-AUD proyecta el corte de `MovimientoFinancieroPrograma` por versión.

## Oferta y revocación

La estimación del ranking se utiliza para el corte. La oferta nueva reserva el monto del periodo y un cupo, con `referenciaId` de la oferta y `becaId` de la beca. La carta conserva el total estimado de duración. En ofertas anteriores, `monto_reservado_inicial` nulo conserva la interpretación histórica del total estimado.

La revocación de una beca OTORGADA con oferta pendiente exige OTP y la reserva confirmada de esa oferta. [El movimiento](../ms-prg/movimientos-presupuesto.md) devuelve su identificador tanto en el POST como en la consulta por clave. Si el resultado es incierto se conserva la intención y se impiden aceptación, rechazo, anulación y expiración concurrentes. La conciliación verifica los datos y la huella antes del cierre local. No se vuelve a enviar automáticamente el código. La revocación de becas activas o suspendidas se carga a su bolsa vigente.

## Renovación y conclusión

Se registra la identidad de la sucesora en la intención durable. Para nuevas aprobaciones se utiliza la [reserva vinculada](../ms-prg/reservas-internas.md). La comprobación preliminar con `saldoAnterior` solo orienta la decisión. El proveedor valida de nuevo el saldo en el momento de reservar y activar. El rechazo definitivo por falta de recursos o convenio vencido permite descartar una intención sin reserva. Un resultado ambiguo mantiene bloqueada la decisión hasta reconciliarlo.

| Paso de ejemplo en USD | Reservado | Compromiso activo | Ejecutado | Cupos ocupados |
| --- | ---: | ---: | ---: | ---: |
| Oferta de 1.500 por periodo, estimación total de 3.000 | 1.500 | 0 | 0 | 0 |
| Aceptación | 0 | 1.500 | 0 | 1 |
| Desembolso de 1.000 | 0 | 500 | 1.000 | 1 |
| Renovación por 1.500 en trámite | 1.000 | 500 | 1.000 | 1 |
| Activación de sucesora | 0 | 1.500 | 1.000 | 1 |
| Conclusión sin otro pago | 0 | 0 | 1.000 | 0 |

Si se abona toda la sucesora, el saldo por liberar es cero y quedan 2.500 ejecutados. Al agotar la duración se comprueba el fin del periodo vigente sin exigir un periodo siguiente. La conclusión exige acuse coincidente antes del cierre local.

## Despliegue y datos existentes

1. Respaldar y verificar restauración. Revisar intenciones sin acuse y detener escrituras financieras durante el cambio coordinado. Un proveedor antiguo puede ignorar los nuevos campos de la revocación.
2. Aplicar la migración aditiva de MS-PRG y desplegar primero ese servicio. Verificar el eco de los identificadores, el saldo y la consulta por clave. Aplicar después la migración aditiva de MS-BEC y desplegar MS-BEC y el portal. No se cambian banderas ni se aprueban contratos por este documento.
3. Para cada cadena histórica, cotejar la oferta y solicitudes aprobadas con las reservas, su periodo, los pagos confirmados, los movimientos por clave y el último corte de RF-23. Si hay dos cupos activos, falta trazabilidad o un acuse antiguo no coincide, aislar el caso para conciliación con Programas y Auditoría. Registrar la decisión y verificar el nuevo corte antes de reanudar el caso. Las migraciones mantienen los cupos, pagos y decisiones anteriores.
4. Ante una incidencia detener escrituras y conservar las intenciones. Evitar bajar el esquema o reintentar con claves nuevas. Los importes y los identificadores de continuidad deben preservarse para recuperar la operación.

## Verificación técnica del 30 de diciembre de 2026

Base `1bb5bef` con los cambios locales de `codex/correccion-ciclo-financiero-becas`. Compilación Release con advertencias como errores, verificación de formato y validación estricta del cambio OpenSpec.

| Componente | Dominio | Aplicación | Arquitectura | Integración | Total |
| --- | ---: | ---: | ---: | ---: | ---: |
| MS-BEC | 216 | 228 | 8 | 793 | 1.245 |
| MS-PRG | 134 | 104 | 10 | 140 | 388 |

No hubo omisiones en la corrida final. MS-BEC incluyó subida, lectura y eliminación de un archivo en Firebase Storage Emulator. El frontend pasó 19 pruebas de Node, tipos, ESLint y compilación de producción.

- **Revocación**. En `CasosUsoCicloVidaBecaTests` se perdió el acuse tras consumir un OTP de prueba. Un acuse de otra reserva fue rechazado y el correcto permitió recuperar el cierre sin repetir el consumo. En la prueba cruzada la revocación de una oferta pendiente por 1.500 USD dejó libres los 1.500 y el único cupo. Al repetir en otro programa con una beca activa de 3.000 USD, su compromiso y cupo se conservaron.
- **Continuidad**. Programa de 2.500 USD y un cupo. Tras ejecutar 1.000 de los 1.500 iniciales, la renovación por 1.500 requirió 1.000 adicionales. La solicitud por 1.500,01 fue rechazada. Hubo un único cupo durante la continuidad. Tras pagar otros 1.000 y concluir la sucesora, quedaron 2.000 ejecutados, 500 disponibles, cero comprometidos y un cupo libre. Se rechazó el reintento con saldo modificado. El Outbox financiero se comparó con el balance en una prueba de integración de MS-PRG.
- **Cruce entre servicios**. Se ejecutaron 31 solicitudes desde los clientes HTTP de MS-BEC hacia la API de MS-PRG alojada en WebApplicationFactory con PostgreSQL 16 temporal. Hubo 24 respuestas 200, 5 respuestas 201 y los dos 409 previstos. Se usó autenticación de prueba y transporte en memoria. El consumo y la conciliación OTP se verificaron por separado. Esta evidencia no cubre un recorrido conjunto de Keycloak, MS-PLT, RabbitMQ y la proyección final de MS-AUD.
- **Conservación**. Se restauraron en PostgreSQL 17 aislado los respaldos del 29 de diciembre. Se aplicaron los scripts de EF Core desde las versiones originales y se compararon recuentos y huellas de todas las columnas originales, excluyendo el historial de migraciones. Coincidieron 97 filas de 23 tablas de Becas y 80 filas de 19 tablas de Programas. Los datos reales de trabajo permanecieron intactos. Esta comparación acredita conservación, no una reparación contable de expedientes anteriores.

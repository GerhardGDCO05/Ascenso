# RF-25 · Evaluación de permanencia

## Recorrido integrado del 28 de diciembre de 2026

Rama `feature/rf25-evaluacion-permanencia-ms-beca`, base `399ce10` y cambios locales.
Se usaron copias de PostgreSQL, cinco becas activas sintéticas de un periodo
con cuota programada y usuarios de prueba en una instancia aislada de
Keycloak 26. El origen de las becas y las condiciones eran datos de prueba.
MS-PRG creó, confirmó y activó dos reservas de 1.000 USD por HTTP.
Se ejecutaron MS-BEC, MS-PRG, MS-PLT y MS-AUD con RabbitMQ y Mailpit.
No hubo pagos bancarios ni envíos a direcciones externas.

### Reproducción

1. Configurar en pruebas la misma autoridad de Keycloak para clientes y APIs,
   autenticación S2S, calendario académico y movimientos de MS-PRG, conciliación
   OTP, directorio de MS-PLT, SMTP de prueba y consumidores de RabbitMQ.
   Asignar al coordinador el programa en Keycloak y MS-PLT. Usar identificadores
   de usuario distintos de los identificadores de postulante.
2. Crear una beca por escenario con promedio mínimo 13, cuatro materias
   aprobadas como mínimo, una reprobada como máximo y 40 horas de servicio.
   Configurar una fecha límite anterior a la entrega.
3. Autenticar por PKCE al titular y al coordinador con TOTP. Registrar como
   titular el reporte con PDF de notas y PDF de servicio, sus SHA-256, cinco
   aprobadas, cero reprobadas y 40 horas. Evaluar como coordinador, decidir
   con motivo y siguiente paso y aplicar solo la consecuencia confirmada.
   Para revocar solicitar `REVOCAR_BECA` en MS-PLT, vinculada al ID de beca y
   la huella del motivo. Usar el código de Mailpit y la autorización en la API.
4. Consultar la evaluación con el titular y otro becario. Contrastar las
   tablas de reportes, evaluación, beca, desembolso, movimiento, autorización,
   notificaciones, historial y auditoría de los cuatro servicios.

### Resultados observados

| Beca | Promedio y decisión | Estado final | Cuota | Movimiento |
| --- | --- | --- | --- | --- |
| BECA-RF25-1 | 17, cumple | ACTIVA | PROGRAMADO | Ninguno |
| BECA-RF25-2 | 12, evaluación rechazada | ACTIVA | PROGRAMADO | Ninguno |
| BECA-RF25-3 | 12, llamado de atención | ACTIVA | PROGRAMADO | Ninguno |
| BECA-RF25-4 | 12, suspensión | SUSPENDIDA | SUSPENDIDO | SUSPENSION_BECA, 1.000 USD |
| BECA-RF25-5 | 12, revocación con OTP | REVOCADA | CANCELADO | REVOCACION_BECA, 1.000 USD |

Las cinco entregas respondieron 201. Evaluación, decisión y las tres
aplicaciones respondieron 200. El titular obtuvo las cuatro condiciones
y el siguiente paso, y otro becario recibió 403 en los cinco casos.
MS-PLT generó un recibo de consumo OTP. No quedaron intenciones pendientes.
Se registraron cinco acuses, cinco alertas tardías, cuatro avisos de
incumplimiento y tres avisos de consecuencia para tres titulares distintos.
Mailpit recibió 18 mensajes contando el código de autorización.

MS-AUD registró cinco hechos académicos. El historial y la decisión
compartieron `01a2bd26-b3c9-7099-94f8-d4391f434f8e` en la suspensión y
`01a2bd26-c72a-7935-b4e2-a5b9c25d4ac6` en la revocación. Solo la segunda
decisión marcó operación crítica con OTP. El Outbox quedó vacío.

## Portal del titular

Se probaron las cinco identidades en Brave mediante Playwright con Next.js,
el BFF, Keycloak y las API del recorrido. En `/mis-becas`, detalle, Reportes,
se compararon las cuatro condiciones y sus valores, la decisión, el siguiente
paso y la consecuencia aplicada con las respuestas HTTP 200. Se distinguieron
cumplimiento, rechazo sin consecuencia, llamado, suspensión y revocación.
A 390 px de ancho no hubo desbordamiento horizontal. Se verificaron también
TypeScript, ESLint y las cinco pruebas de `frontend/tests/rf25/permanencia.test.mjs`
con respuestas simuladas, independientes del recorrido en navegador.

## Verificación de consumidores y reentrega

La primera serie verificó movimientos, hechos institucionales y decisiones.
En una repetición se reenviaron 30 mensajes sin alterar los conteos. Para
verificar además cada hito académico, se recompiló MS-AUD desde el código
de la rama y se prepararon cinco activaciones iniciales en una base limpia.
Estas cinco filas de contexto no son resultados del caso de uso.

Se repitieron los cinco recorridos con los cuatro servicios y el realm aislado.
La cola de observación capturó 28 mensajes de los intercambios enlazados.
Se republicaron con identificadores de transporte nuevos sin cambiar los
`eventId`. Se cotejaron los identificadores de los 13 mensajes académicos
con las filas de MS-AUD. Los 13 tenían proyección. Antes y después se contaron:

- 20 filas de historial en MS-AUD, incluidas las cinco iniciales, cinco
  entregas, cinco evaluaciones, tres consecuencias y dos transiciones de beca.
- Dos decisiones, una por transición, y cinco hechos de reporte institucional.
- 21 eventos procesados en MS-PLT, 17 notificaciones enviadas, un recibo de
  consumo OTP y 18 mensajes en Mailpit. Cero mensajes en colas de error.
- Un movimiento de suspensión y uno de revocación de 1.000 USD cada uno.
  Al finalizar no había intenciones de revocación ni movimientos pendientes.

Se contrastaron los campos aditivos con los lectores. MS-PLT utiliza
`programaBecaId` para coordinación y `postulanteEstudianteId` para resolver
la identidad en Keycloak. MS-AUD tolera ambos y obtiene la identidad del
historial previo. La prueba demuestra interoperabilidad técnica en local.

## Pruebas automatizadas

MS-BEC pasó 215 pruebas de dominio, 222 de aplicación, 8 de arquitectura
y 750 de integración. Solo se omitió la prueba opcional del emulador de
Firebase. La primera ejecución focalizada agotó el tiempo durante la
saturación de memoria. Las cinco variantes pasaron al repetir en serie.
MS-PLT pasó 773 pruebas únicas, incluida una prueba de reentrega con
RabbitMQ, PostgreSQL y Mailpit que usa un doble de identidad.

`SeguimientoAcademicoPersistenciaTests` cubre el rechazo de OTP, la
incertidumbre tras el consumo y el fallo financiero con dobles de los
proveedores y PostgreSQL real. El recorrido entre los cuatro servicios
verificó la autorización y los movimientos reales en el entorno de pruebas.
No se inyectaron caídas de red en esos servicios durante esta serie.

La compilación Release de MS-BEC con advertencias tratadas como errores,
la comprobación de formato, las pruebas de OpenAPI y la compilación de
producción del portal finalizaron correctamente.

## Aceptación funcional de RF-25

**Aprobado el 28 de diciembre de 2026** para la tarea 4.5. El responsable
de MS-BEC toma y registra la decisión por delegación de los equipos de
MS-PLT y MS-AUD, según la autorización comunicada en este trabajo.
El alcance corresponde a BC-07, RN-BEC-05 y al [cambio de seguimiento académico](../../../openspec/changes/rf19-rf27-int4-msbeca/specs/ms-beca/seguimiento-academico/spec.md)
sobre la base `399ce10` con los cambios locales de RF-25.

| Evento de MS-BEC | Campo aditivo del payload | Uso aceptado en MS-PLT |
| --- | --- | --- |
| `ReporteAcademicoEntregado` | `postulanteEstudianteId` | Dirigir el acuse al titular. El cierre del plazo conserva las reglas de RF-24. |
| `EvaluacionPermanenciaRegistrada` | `programaBecaId` | Avisar a la coordinación del programa solo ante incumplimiento. |
| `ConsecuenciaPermanenciaAplicada` | `postulanteEstudianteId` | Resolver al titular en Keycloak y evitar un segundo aviso por el mismo cambio de estado. |

Se acepta el [contrato de MS-PLT](../ms-plt/eventos-academicos-becas.md)
y la [proyección de MS-AUD](../ms-aud/eventos.md#hitos-de-seguimiento-académico-de-ms-bec).
Los identificadores UUID del [AsyncAPI](asyncapi.json) son aditivos y los
lectores admiten mensajes anteriores sin esos campos. MS-AUD conserva el
contexto del historial y reintenta si aún no dispone del hecho de beca.
Los tres mensajes excluyen calificaciones, datos de contacto, texto libre
y secretos de autenticación. Solo la suspensión y la revocación generan
una transición de beca. La aplicación requiere decisión del coordinador
y la revocación exige además OTP.

La evidencia de esta misma acta cubre 13 hitos proyectados y la reentrega
de 28 mensajes sin efectos duplicados. El acuerdo cubre estos tres eventos
en el entorno de integración verificado. No autoriza un despliegue en
producción ni modifica los contratos de renovación o pausa.

# RF-24 · Entrega de reportes académicos

Prueba local del 28 de diciembre de 2026, rama
`feature/rf24-reportes-academicos-periodicos`, base `79755e2` con cambios
de trabajo. Es evidencia técnica de MS-BEC. La aceptación interequipos
permanece pendiente.

## Preparación y alcance

- Bases PostgreSQL de prueba, RabbitMQ aislado, almacenamiento local de PDF,
  Mailpit y servicios MS-BEC, MS-PRG, MS-PLT y MS-AUD. Se prepararon becas
  activas sintéticas con universidad conocida. Se aplicó la migración de
  origen en la copia de MS-BEC. No se ensayó un nuevo otorgamiento.
- Habilitar en el proceso de prueba de MS-BEC el token de servicio y las
  compuertas de calendario y vínculo universitario. Consultar MS-PRG con
  `ms-bec-internal`. El calendario respondió `200`, activo, con fecha
  límite 2026-10-31. El vínculo respondió `200`, programa y universidad
  activos, convenio vigente, universidad elegible y `usuarioEnlaceId: null`.
- Autenticación Authorization Code con PKCE. El titular usó Keycloak local.
  Para el enlace se importó en un Keycloak 26 temporal una copia del realm
  con usuario sintético y mapper `universidad_id`. El emisor de usuario
  se configuró solo para esa prueba. Las llamadas S2S conservaron el emisor
  compartido. Se ejercitó la API directamente, sin automatizar el navegador.

## Comprobaciones

Enviar el formulario de [seguimiento](seguimiento-academico.md) con promedio
17, cinco materias aprobadas, cero reprobadas, matrícula vigente y PDF con
hash coincidente. Repetir los mismos bytes y clave, luego cambiar únicamente
la clave. Consultar el detalle y contrastar PostgreSQL y RabbitMQ.

| Caso | Resultado observado |
| --- | --- |
| Titular, BECA-E2E-RF24-B | POST `201`, repetición `201` con el mismo reporte `01a2bb8a-1fd7-7dc7-ad0e-2428f3a91e18`, lectura `200`, otra clave `409`. Una fila `BECARIO`, tardía. |
| Enlace, BECA-E2E-RF24-C | Destino por código `200`, POST y repetición `201` con el mismo reporte `01a2bb8f-090c-7313-a965-8d462a7b029f`, otra clave `409`. Una fila `UNIVERSIDAD`, tardía. Listados generales y lectura de detalle `403`. |
| MS-AUD | El primer ensayo falló por promedio ausente. Tras la corrección, un hecho por cada una de las becas B y C con promedio 17,00. La cola de error conservó únicamente el fallo anterior. |
| MS-PLT | Para B y C, alerta tardía a coordinación en estado `ENVIADA`. El acuse al becario quedó `FALLIDA` con `DESTINATARIO_SIN_CORREO`. |
| Reentrega de B | Republicados los tres mensajes con nuevos identificadores de transporte y los mismos `eventId`. Una alerta, un acuse fallido y una fila institucional tras la reentrega. Entrega y hecho compartieron `01a2bb8a-1fd9-762a-ade4-db3b25f1f767`. Alerta `01a2bb8a-1fd9-7814-8086-5590bed07273`. Solo el hecho contenía promedio. |

Las pruebas automatizadas cubren entrega a tiempo y tardía, error de calendario,
pertenencia, enlace asignado, ausencia de convenio, PDF, duplicado y Outbox.
Ejecutar desde la raíz con Docker disponible:

```bash
dotnet test Apps/services/ms-becas/Ascenso.Becas.sln -c Release -m:1 -warnaserror
dotnet format Apps/services/ms-becas/Ascenso.Becas.sln --verify-no-changes --no-restore
```

## Pendientes de cierre

- MS-PLT/Identidad debe emitir el claim en el entorno compartido y comprobar
  con MS-BEC la entrega desde el portal con una identidad vinculada.
- En MS-PLT, `ProcesarReporteAcademicoEntregadoCommandHandler.ResolverDestinatarios`
  prioriza el identificador de postulante como si fuera el de usuario.
  Probar la resolución con identificadores distintos, correo registrado y
  plazo creado desde la activación. Aquí no existía ese plazo ni se acreditó
  un acuse entregado al titular. La alerta al coordinador es independiente.
- Registrar la aceptación de calendario y consumidores. No se acreditan
  consecuencias académicas de RF-25, Firebase real ni despliegue productivo.

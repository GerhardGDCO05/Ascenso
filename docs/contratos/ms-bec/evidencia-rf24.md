# RF-24 · Entrega de reportes académicos

Prueba local del 28 de diciembre de 2026, rama
`feature/rf24-reportes-academicos-periodicos`, base `79755e2` con cambios
de trabajo. Es evidencia técnica de MS-BEC. La aceptación se registra al final del documento.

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

## Segunda corrida · Identidad, portal y plazos de MS-PLT

El 28 de diciembre de 2026 se verificaron los cambios locales sobre `5fc66d0`.
Se importó el realm actualizado en Keycloak 26 aislado con un enlace sintético.
Se usaron bases PostgreSQL de prueba, RabbitMQ, Mailpit, MS-BEC, MS-PRG,
MS-PLT y el portal con autenticación PKCE. Se habilitaron el vínculo y el
calendario solo en los procesos de prueba. Se prepararon cinco becas activas
y se inyectaron sus eventos de activación en RabbitMQ. El otorgamiento y
MS-AUD quedaron fuera de esta segunda corrida.

| Comprobación | Resultado observado |
| --- | --- |
| Entrega universitaria | Dos entregas por API y tres en el navegador desde Reportes con código y PDF. Destino HTTP 200 y alta 201. En las dos pruebas de API, repetir la clave devolvió el mismo ID y cambiarla dio 409. |
| Portal | La primera consulta de la campana dio 503 por falta de `MS_PLT_API_URL`. Tras configurarla en el portal temporal las dos últimas consultas dieron 200. |
| Destinatario | Con `postulanteEstudianteId` distinto del usuario de Keycloak se recibieron cinco acuses en Mailpit. Cuatro entregas puntuales y una tardía generaron una única alerta a coordinación. |
| Plazos | La activación con fecha ya vencida no abrió plazo. Las cuatro restantes generaron cuatro plazos de entrega. Los cuatro quedaron cumplidos. |
| Recordatorio | Para la fecha 2026-12-30 se invocó dos veces el manejador real de recordatorios antes de entregar. Envió uno y omitió el duplicado. Dos ejecuciones tras entregar enviaron cero. Se verificó el manejador, sin esperar al disparador programado. |
| Reentregas | Se duplicó una activación y se reenviaron los cinco eventos de entrega y la alerta conservando cada `eventId`. Quedaron 11 eventos procesados, cuatro plazos y 12 correos contando los cinco de activación. Ningún mensaje pendiente en las colas de MS-PLT. |

Las suites Release de MS-PLT y MS-BEC pasaron con 764 y 1.177 pruebas
respectivamente. Se omitió la prueba opcional del emulador de Firebase.
Se verificaron el formato de MS-PLT y la generación del realm local.

## Aceptación funcional de RF-24

**Aprobado el 28 de diciembre de 2026** para registro periódico por becario
y universidad. MS-BEC registra la aceptación por autorización del equipo,
comunicada por el responsable de la rama. El alcance es el RF-24 del PRD
y los contratos verificados en estas tres corridas sobre la rama indicada.
La tercera utiliza la base `5fc66d0` y los cambios locales de identidad y acuses.

### Verificación con el realm compartido local

- Se añadió al perfil del realm `ascenso` el atributo único `universidad_id`,
  editable solo por administración, y sus mappers de acceso para
  `ascenso-web` y `ms-bec`. Se comprobaron los valores contra el JSON
  versionado. Se conservaron los mappers anteriores.
- Se emplearon cuentas temporales con el rol `ENLACE_UNIVERSIDAD` y
  Authorization Code con PKCE S256. Se verificó `sub` y el valor del
  atributo para ambos clientes. Sin universidad y con una distinta,
  la consulta de destino devolvió `403`. Con `UNI-LOCAL` devolvió `200`
  para ambos clientes. El convenio estaba vigente y permitía intercambio.
- Se usó una beca de prueba con origen universitario en una copia aislada
  de datos. Se probó la API con el token de `ascenso-web` y un PDF con
  SHA-256. Alta `201`, repetición `201`, clave distinta `409`. PostgreSQL
  confirmó un único reporte `UNIVERSIDAD` tardío
  (`01a2bcfa-ef22-7804-9867-fdcbede80352`). Se retiraron las cuentas de
  prueba. El alta de enlaces reales requiere verificar su universidad.
- MS-PRG en Docker rechazó con `401` el token emitido para el nombre
  de host local. Con el emisor interno `http://keycloak:8080/realms/ascenso`
  devolvió `200` en vínculo y calendario. El recorrido de escritura usó
  MS-BEC y MS-PRG locales con `http://localhost:8080/realms/ascenso`,
  bases aisladas y las dos compuertas habilitadas solo para la prueba.

### Contratos aceptados

1. Identidad y [vínculo](../ms-prg/vinculo-programa-universidad.md) permiten
   entregar únicamente para la universidad de origen con convenio y vínculo
   vigentes. Si existe un enlace individual, se exige coincidencia con `sub`.
2. Se acepta el calendario académico de MS-PRG para el programa y periodo
   consultados, con fecha oficial de entrega y estado activo. Una entrega
   posterior genera la alerta de coordinación.
3. Se aceptan los [consumidores de MS-PLT](../ms-plt/eventos-academicos-becas.md)
   para acuse, alerta, recordatorio y cierre idempotente, y la proyección
   de MS-AUD del resultado académico según las pruebas anteriores.

La aceptación no habilita producción, almacenamiento en Firebase, ventanas
de renovación ni consecuencias de permanencia de RF-25.

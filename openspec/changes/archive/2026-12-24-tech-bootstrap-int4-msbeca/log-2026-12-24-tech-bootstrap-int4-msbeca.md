# Bitácora de modificaciones — MS-BEC

## Alcance

Registro de cambios técnicos, documentales y de pruebas realizados para la base
del microservicio `MS-BEC` y el almacenamiento Firebase Storage Emulator. Esta
bitácora no incorpora resultados de auditorías.

## Modificaciones registradas

- Se organizó `MS-BEC` como solución .NET con capas Domain, Application,
  Infrastructure y API, proyectos de pruebas, dependencias controladas y
  configuración común de compilación.
- Se implementaron el modelo de otorgamiento de becas y ofertas, sus
  transiciones, aceptación y rechazo, expiración programada, compromiso del
  becario, historial inmutable, idempotencia y reglas de no doble beneficio.
- Se incorporaron persistencia PostgreSQL, migraciones, restricciones e índices,
  concurrencia optimista, bloqueos transaccionales, Outbox/Inbox y trabajos
  persistentes con Hangfire.
- Se agregaron autenticación y autorización con Keycloak, 2FA, alcance por
  programa y propiedad, tokens de servicio, correlación, manejo de errores y
  protección de datos sensibles en los logs.
- Se implementaron clientes y contratos de integración para las operaciones de
  `MS-POS`, `MS-PRG` y `MS-PLT`, junto con pruebas locales mediante dobles y
  WireMock. Se añadieron intenciones durables y reconciliación para operaciones
  que coordinan cambios locales con movimientos remotos.
- Se extendió el dominio y la API para desembolsos y datos de pago, incidencias
  y reintentos, autorizaciones OTP, suspensión, reanudación y revocación,
  reportes académicos, evaluación de permanencia, renovación, pausa y eventos
  de integración. Las operaciones que dependen de contratos no aceptados
  permanecen protegidas por configuración o fallan cerradas.
- Se agregó almacenamiento de archivos local y soporte configurable para
  Firebase Storage Emulator. `Local` permanece como proveedor predeterminado;
  el modo emulador requiere configuración explícita y no necesita credenciales
  cloud. Se conservaron separadas las opciones de Cloud Storage y su identidad
  externa, sin conectar CI con proyectos Firebase reales.
- Se actualizaron Compose, stubs, configuración de seguridad local,
  documentación de API y eventos, instrucciones de desarrollo y materiales de
  ejecución y pruebas.
- Se sincronizaron las especificaciones principales de `MS-BEC`:
  `desembolsos-pagos`, `fundacion-servicio` y `otorgamiento-beca`.

## Verificaciones registradas

- La solución de `MS-BEC` pasó **998 pruebas**; una prueba optativa del emulador
  quedó omitida en esa ejecución.
- Se verificó por separado el flujo contra Firebase Storage Emulator:
  carga, lectura y eliminación de un objeto.
- `openspec validate --specs` terminó con **46 especificaciones aprobadas y 0
  fallidas**. Se conservaron advertencias ya existentes de validación, sin
  relación con el acto de archivado.
- La comparación posterior confirmó que las tres especificaciones principales
  contienen el contenido de sus deltas bajo el formato de especificación
  principal.

## Estado conservado al archivar

Al archivar originalmente, el cambio tenía **160 de 193 tareas completas**.
Al preparar la rama desde la versión actual de `develop`, se incorporaron los
avances de integración ya registrados allí; el archivo conserva **163 de 193
tareas completas** y **30 pendientes**. Las pendientes no se marcaron como
terminadas ni se certifican aquí las integraciones que aún requieren
validación de sus servicios propietarios.

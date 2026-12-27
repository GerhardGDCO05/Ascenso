# gestion-donantes Specification

## Purpose

Definir el comportamiento del módulo de gestión de donantes y aportes financieros en `/donantes` del portal web Ascenso, incluyendo consulta paginada, KPIs financieros reales, edición de contacto, transiciones de estado operativo y registro de aportes con comprobante inmutable en Firebase Storage consumiendo `ms-prg`.

## Requirements

### Requirement: Listado Paginado, Filtros y KPIs Financieros de Donantes (FR-13)
El sistema SHALL presentar en `/donantes` las tarjetas KPI derivadas de los datos reales de `GET /api/v1/donantes` (`saldoTotalHistorico`, `saldoDisponibleAsignacion` y comprometido derivado `saldoTotalHistorico - saldoDisponibleAsignacion`) junto con una tabla paginada y filtrable por `busqueda`, `tipoDonante` y `estadoDonante` consumiendo `ms-prg` vía `/api/proxy/prg/api/v1/donantes`.

#### Scenario: Consulta y filtrado paginado de donantes
- **GIVEN** un usuario autenticado en `/donantes`
- **WHEN** aplica filtros por texto, `tipoDonante` (`EMPRESA`, `ORGANIZACION`, `EGRESADO_PERSONA`), `estadoDonante` (`ACTIVO`, `INACTIVO`) o cambia de página
- **THEN** el sistema consulta `GET /api/proxy/prg/api/v1/donantes` con los parámetros correspondientes y actualiza la tabla y paginación
- **AND** muestra estados de carga, vacío o `ProblemAlert` ante errores de red o backend.

#### Scenario: Exportación CSV en cliente del listado visible
- **GIVEN** registros de donantes cargados en `/donantes`
- **WHEN** el usuario selecciona descargar el reporte contable
- **THEN** el sistema genera y descarga un archivo `.csv` en el navegador con los datos visibles sin invocar un endpoint inexistente en `ms-prg`.

### Requirement: Registro, Edición de Contacto y Estado Operativo de Donante
El sistema SHALL permitir registrar donantes (`POST /api/v1/donantes`), actualizar sus datos de contacto (`PUT /api/v1/donantes/{donanteId}/contacto`), desactivarlos (`POST .../desactivar`) y reactivarlos (`POST .../reactivar`), traduciendo respuestas `400` y `409` (`IDENTIFICACION_FISCAL_DUPLICADA`, `DONANTE_CON_FONDOS`) en mensajes claros mediante `ProblemDetails`.

#### Scenario: Alta exitosa y rechazo por identificación fiscal duplicada
- **GIVEN** un usuario autorizado con el modal de nuevo donante abierto
- **WHEN** envía los datos requeridos y `ms-prg` responde `201 Created` o `409 Conflict` (`IDENTIFICACION_FISCAL_DUPLICADA`)
- **THEN** ante `201` cierra el modal, refresca la lista y los KPIs y muestra confirmación
- **AND** ante `400` o `409` mantiene los datos ingresados y muestra el mensaje específico de error por campo o regla de negocio.

#### Scenario: Bloqueo de desactivación de donante con fondos comprometidos
- **GIVEN** un donante `ACTIVO` seleccionado en la tabla
- **WHEN** el usuario solicita desactivarlo y `ms-prg` responde `409 Conflict` (`DONANTE_CON_FONDOS`)
- **THEN** el sistema informa claramente que el donante posee fondos comprometidos en programas vigentes y mantiene su estado visual en `ACTIVO`.

### Requirement: Historial y Registro de Aportes con Comprobante en Firebase Storage
El sistema SHALL listar el historial de aportes del donante seleccionado (`GET /api/v1/donantes/{donanteId}/aportes`) con filtro por período y permitir registrar nuevos aportes (`POST .../aportes`) desde un drawer lateral subiendo primero el comprobante mediante `StorageAdapter` (perfil `comprobante-aporte`) y manejando errores `400` (`COMPROBANTE_REQUERIDO`) y `409` (`REFERENCIA_DUPLICADA`).

#### Scenario: Registro de aporte con carga real de comprobante
- **GIVEN** un donante `ACTIVO` y un archivo comprobante válido seleccionado en el drawer de aporte
- **WHEN** el usuario confirma el formulario con `montoAporte > 0`, `moneda = "USD"`, `periodoAcademicoId`, `fechaAporte`, `bancoEmisor` y `numeroReferenciaBancaria`
- **THEN** el sistema sube primero el archivo vía `StorageAdapter` bajo `donantes/{donanteId}/aportes/{uuid}.{ext}` y envía la URI inmutable en `urlComprobanteFirebase` al endpoint `POST /api/proxy/prg/api/v1/donantes/{donanteId}/aportes`
- **AND** tras `201 Created`, refresca el historial de aportes, los saldos del donante y los KPIs.

#### Scenario: Rechazo por referencia bancaria duplicada o fallo de validación de archivo
- **GIVEN** un aporte con `numeroReferenciaBancaria` ya existente o un archivo que no supera la validación MIME/tamaño de `StorageAdapter`
- **WHEN** el usuario intenta confirmar el aporte
- **THEN** el sistema muestra el error de validación local antes de llamar al backend o el error `409 REFERENCIA_DUPLICADA` devuelto por `ms-prg`, sin perder el resto de los campos ingresados.

### Requirement: Visibilidad de Acciones de Escritura y Navegación por Rol en Donantes (`/donantes`)
El sistema SHALL mostrar los controles de escritura en `/donantes` (**Registrar donante**, **+ Aporte**, **Editar contacto**, **Desactivar/Reactivar**) únicamente a usuarios con roles autorizados (`ADMIN_FINANCIERO`, `COORDINADOR_PROGRAMA` o `DIRECCION`), ocultándolos por completo para roles de solo lectura y bloqueando el acceso a roles externos (`POSTULANTE`, `BECARIO`).

#### Scenario: Rol de solo lectura accede a `/donantes`
- **WHEN** un usuario con rol de solo lectura (como `AUDITOR_INTERNO`, `AUDITOR_EXTERNO` o `MIEMBRO_COMITE`) visualiza `/donantes`
- **THEN** puede consultar el listado y los KPIs sin ver los botones **Registrar donante**, **+ Aporte**, **Editar contacto** ni **Desactivar/Reactivar**.

#### Scenario: Rol externo intenta abrir `/donantes` por URL
- **WHEN** un usuario con sesión exclusivamente externa (`POSTULANTE` o `BECARIO`) intenta navegar directamente a `/donantes`
- **THEN** `middleware.ts` lo redirige al portal externo sin cargar la vista de donantes.

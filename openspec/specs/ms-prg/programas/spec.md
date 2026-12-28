# ms-prg/programas Specification

## Purpose

Especificar el contrato de comportamiento del módulo de Programas de Becas (`RF-11`) en el microservicio `MS-PRG` (`Ascenso.Programas`), abarcando la creación de la estructura base y parámetros del programa (`ProgramaBeca`, `PoliticaCobertura`, `[HU-11.1]`), la asignación y control presupuestario atómico desde los saldos disponibles de los donantes (`AsignacionFondoPrograma`, `[HU-11.2]`, `RN-PRG-02`), y la configuración por composición de los criterios de elegibilidad (`CriteriosElegibilidadPrograma`) y condiciones de permanencia (`CondicionesPermanencia`) para transicionar el programa al estado `CONFIGURADO` (`[HU-11.3]`, `RN-PRG-01`).

## Requirements

### Requirement: [HU-11.1] Creación de Estructura Base y Parámetros del Programa de Becas
El sistema `MS-PRG` SHALL permitir crear un `ProgramaBeca` con `codigo` unívoco, `nombre`, `descripcion`, `PoliticaCobertura` (`modalidad`: `TOTAL`, `PARCIAL` o `MONTO_FIJO`, `porcentajeCobertura`, `montoFijoPeriodo`, `moneda`: `USD`), `cupoTotal > 0`, `duracionPeriodos > 0`, `periodoInicialId` y ventana `vigenciaHasta > vigenciaDesde`, naciendo en estado `BORRADOR` con presupuesto y cupos ocupados en `0`, y MUST emitir el evento `ProgramaBecaCreado`.

#### Scenario: [HU-11.1] Creación exitosa de programa de becas en estado borrador
- **GIVEN** un operador autorizado que envía una solicitud `POST /api/v1/programas` con un `codigo` no registrado previamente, `nombre`, `descripcion`, `politicaCobertura` válida (`TOTAL`, `PARCIAL` o `MONTO_FIJO` en `USD`), `cupoTotal > 0`, `duracionPeriodos > 0`, `periodoInicialId` y `vigenciaHasta > vigenciaDesde`
- **WHEN** el sistema procesa el comando `CrearProgramaBecaCommand`
- **THEN** crea el agregado `ProgramaBeca` en estado `BORRADOR` con `presupuestoTotalAsignado = 0.00` y `cuposOcupados = 0`
- **AND** encola el evento de integración `ProgramaBecaCreado` en el `Transactional Outbox` y responde `201 Created`.

#### Scenario: [HU-11.1] Rechazo de creación de programa por código duplicado
- **GIVEN** que ya existe un `ProgramaBeca` registrado en `MS-PRG` con el mismo `codigo` (normalizado en mayúsculas sin espacios extremos)
- **WHEN** se intenta crear un nuevo `ProgramaBeca` con dicho `codigo`
- **THEN** el sistema rechaza la operación con código HTTP `409 Conflict` (`CODIGO_PROGRAMA_DUPLICADO`)
- **AND** no persiste ningún registro duplicado ni emite eventos de integración.

#### Scenario: [HU-11.1] Rechazo de creación de programa por fechas de vigencia o parámetros de cobertura inválidos
- **GIVEN** una solicitud de creación de `ProgramaBeca` donde `vigenciaHasta <= vigenciaDesde`, `cupoTotal <= 0`, `duracionPeriodos <= 0` o los parámetros de `politicaCobertura` son inconsistentes con la modalidad seleccionada
- **WHEN** el sistema valida la solicitud en la capa de aplicación o en el dominio
- **THEN** rechaza la operación con código HTTP `400 Bad Request` (`FECHAS_VIGENCIA_PROGRAMA_INVALIDAS` o `POLITICA_COBERTURA_INVALIDA`)
- **AND** no persiste el programa ni publica eventos.

### Requirement: [HU-11.2] Asignación Atómica de Presupuesto de Donantes al Programa (RN-PRG-02)
El sistema `MS-PRG` SHALL permitir asignar fondos de uno o más donantes a un `ProgramaBeca` mediante entidades `AsignacionFondoPrograma` (`montoAsignado > 0`), exigiendo que cada `Donante` esté en estado `ACTIVO` y posea `saldoDisponibleAsignacion >= montoAsignado`, y MUST deducir el saldo del donante e incrementar `presupuestoTotalAsignado` del programa en una única transacción atómica emitiendo `PresupuestoProgramaAsignado`.

#### Scenario: [HU-11.2] Asignación exitosa de fondos de donante activo con saldo suficiente (RN-PRG-02)
- **GIVEN** un `ProgramaBeca` existente en estado `BORRADOR` o `CONFIGURADO` y un `Donante` en estado `ACTIVO` cuyo `saldoDisponibleAsignacion` es mayor o igual al `montoAsignado` solicitado (`montoAsignado > 0`)
- **WHEN** se envía `POST /api/v1/programas/{programaId}/asignaciones-presupuesto` y se procesa `AsignarPresupuestoDonantesCommand`
- **THEN** en una misma transacción atómica se deduce `montoAsignado` de `Donante.saldoDisponibleAsignacion`, se registra `AsignacionFondoPrograma` en estado `ASIGNADA` y se incrementa `ProgramaBeca.presupuestoTotalAsignado`
- **AND** se encola el evento `PresupuestoProgramaAsignado` en el `Transactional Outbox` y el sistema responde `201 Created`.

#### Scenario: [HU-11.2] Rechazo de asignación de fondos por saldo insuficiente o donante inactivo (RN-PRG-02)
- **GIVEN** un intento de asignar fondos a un `ProgramaBeca` desde un `Donante` donde `montoAsignado > Donante.saldoDisponibleAsignacion` o donde `Donante.estado != ACTIVO`
- **WHEN** el sistema valida el comando `AsignarPresupuestoDonantesCommand`
- **THEN** rechaza la operación con código HTTP `409 Conflict` (`SALDO_DONANTE_INSUFICIENTE` o `DONANTE_INACTIVO`)
- **AND** revierte cualquier cambio sin alterar el saldo del donante ni el presupuesto del programa.

### Requirement: [HU-11.2] Reajuste y Desasignación de Presupuesto con Bloqueo en Ejecución (RN-PRG-02)
El sistema `MS-PRG` SHALL permitir reajustar o desasignar parcial o totalmente una `AsignacionFondoPrograma` devolviendo el saldo correspondiente a `Donante.saldoDisponibleAsignacion` únicamente cuando el `ProgramaBeca` esté en estado `BORRADOR` o `CONFIGURADO`, y MUST bloquear cualquier reducción o desasignación cuando el programa se encuentre en estado `ACTIVO` con convocatoria en curso (`409 PRESUPUESTO_EN_EJECUCION`).

#### Scenario: [HU-11.2] Reajuste o desasignación exitosa en programa en borrador o configurado y bloqueo cuando está activo (RN-PRG-02)
- **GIVEN** un `ProgramaBeca` con una `AsignacionFondoPrograma` en estado `ASIGNADA`
- **WHEN** se solicita reducir o desasignar fondos mediante `POST /api/v1/programas/{programaId}/asignaciones-presupuesto/{asignacionId}/reajustar` (`ReajustarPresupuestoDonanteCommand`)
- **THEN** si el programa está en `BORRADOR` o `CONFIGURADO`, el sistema reduce `ProgramaBeca.presupuestoTotalAsignado`, restituye la diferencia a `Donante.saldoDisponibleAsignacion` (marcando la asignación como `DESASIGNADA` si el monto resultante es `0`) y responde `200 OK`
- **AND** si el programa está en estado `ACTIVO` (o en ejecución), el sistema rechaza la operación con código HTTP `409 Conflict` (`PRESUPUESTO_EN_EJECUCION`) manteniendo intactos los saldos.

### Requirement: [HU-11.3] Configuración por Composición de Criterios de Elegibilidad y Condiciones de Permanencia y Transición a Configurado (RN-PRG-01)
El sistema `MS-PRG` SHALL permitir configurar en `ProgramaBeca` los objetos de valor compuestos `CriteriosElegibilidadPrograma` y `CondicionesPermanencia` (con promedios mínimos entre `0.00` y `20.00` y al menos una universidad y carrera elegible), y MUST transicionar el programa a `CONFIGURADO` emitiendo `ProgramaBecaConfigurado` solo si `presupuestoTotalAsignado > 0`, `cupoTotal > 0` y todas las universidades elegibles poseen un `Convenio` en estado `VIGENTE`.

#### Scenario: [HU-11.3] Configuración exitosa de criterios y transición del programa al estado configurado (RN-PRG-01)
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR` con `presupuestoTotalAsignado > 0` y `cupoTotal > 0`, y un conjunto de `universidadesElegiblesIds` y `carrerasElegiblesIds` cuyas universidades aliadas existen, están activas y tienen al menos un `Convenio` en estado `VIGENTE`
- **WHEN** se envía `PUT /api/v1/programas/{programaId}/configuracion-elegibilidad` con `CriteriosElegibilidadPrograma` y `CondicionesPermanencia` válidos (`promedioMinimoIngreso` y `promedioMinimoRenovacion` en `[0.00, 20.00]`)
- **THEN** el sistema compone ambos objetos de valor en `ProgramaBeca`, transiciona su estado a `CONFIGURADO`
- **AND** encola el evento `ProgramaBecaConfigurado` en el `Transactional Outbox` y responde `200 OK`.

#### Scenario: [HU-11.3] Rechazo de transición a configurado por falta de presupuesto o universidad sin convenio vigente (RN-PRG-01)
- **GIVEN** un `ProgramaBeca` cuyo `presupuestoTotalAsignado == 0` o cuya lista `universidadesElegiblesIds` incluye alguna universidad inexistente, inactiva o sin `Convenio` en estado `VIGENTE` (o carreras que no pertenecen a las universidades seleccionadas)
- **WHEN** se intenta ejecutar `ConfigurarCriteriosElegibilidadCommand` para pasar el programa a `CONFIGURADO`
- **THEN** el sistema rechaza la transición con código HTTP `422 Unprocessable Entity` (`PROGRAMA_NO_CONFIGURABLE`)
- **AND** el programa permanece en estado `BORRADOR` sin publicar `ProgramaBecaConfigurado`.

#### Scenario: [HU-11.3] Rechazo de configuración por promedio académico fuera del rango 0.00 a 20.00
- **GIVEN** una solicitud de configuración donde `promedioMinimoIngreso` o `promedioMinimoRenovacion` es menor que `0.00` o mayor que `20.00`, o donde `universidadesElegiblesIds` o `carrerasElegiblesIds` están vacías
- **WHEN** el sistema valida `ConfigurarCriteriosElegibilidadCommand`
- **THEN** rechaza la operación con código HTTP `400 Bad Request` (`PROMEDIO_ACADEMICO_INVALIDO` o error de validación)
- **AND** no modifica el estado del `ProgramaBeca`.

### Requirement: [HU-11.3] Consultas Paginadas y Detalle de Programas de Becas
El sistema `MS-PRG` SHALL proveer consultas de lectura para listar `ProgramaBeca` de forma paginada (filtrable por `estado`, `periodoInicialId` y `modalidadCobertura`) y obtener el detalle completo de un programa por su identificador (incluyendo `PoliticaCobertura`, `AsignacionFondoPrograma`, `CriteriosElegibilidadPrograma` y `CondicionesPermanencia`).

#### Scenario: [HU-11.3] Consulta paginada de programas y obtención de detalle completo por ID
- **GIVEN** programas de becas registrados en `MS-PRG` con sus políticas de cobertura, asignaciones de donantes y criterios configurados
- **WHEN** se consulta `GET /api/v1/programas` (con filtros opcionales de estado, período y modalidad de cobertura) o `GET /api/v1/programas/{programaId}`
- **THEN** el sistema responde `200 OK` devolviendo el listado paginado de resúmenes o el detalle integral del `ProgramaBeca` (o `404 Not Found` si el `programaId` no existe).

### Requirement: Contrato Interno de Consulta de Condiciones de Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/condiciones?carreraId={guid}&periodoId={guid}` bajo el permiso PBAC `programas:leer`, devolviendo un DTO 1:1 con `ProgramasClient.cs` (programa, cobertura, permanencia, arancel vigente y convenio). MUST responder `422 CONVENIO_VENCIDO` si no hay convenio vigente (`RN-PRG-05`), `404` si falta programa, carrera elegible, permanencia o arancel vigente, y `400` si los parámetros son inválidos.

#### Scenario: Consulta exitosa de condiciones vigentes de un programa para carrera y período
- **GIVEN** un `ProgramaBeca` existente con `CondicionesPermanencia` configuradas, una `CarreraElegible` activa incluida en `CriteriosElegibilidad.CarrerasElegiblesIds` perteneciente a una `UniversidadAliada` activa con `Convenio` en estado `VIGENTE` y `FechaFin >= fechaReferencia`, y un `CostoMatriculaReferencia` en estado `VIGENTE` para esa carrera y el `periodoId`
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema responde `200 OK` con el DTO completo (`programaBecaId`, `codigo`, `nombre`, `duracionPeriodos`, `permiteAcumulacion`, `requiereCompromisoFirmado`, `estado`, `carreraId`, `periodoAcademicoId`, `universidadAliadaId`, `politicaCobertura`, `condicionesPermanencia`, `costoMatricula` con `fechaVigenciaDesde` y `fechaVigenciaHasta` proyectadas a `DateOnly`, y `convenio` con `universidadAliadaId`, `convenioId`, `estado = "VIGENTE"` y `fechaFin`).

#### Scenario: Rechazo con 422 CONVENIO_VENCIDO cuando la universidad no tiene convenio vigente
- **GIVEN** un `ProgramaBeca` y una `CarreraElegible` válida cuya `UniversidadAliada` propietaria se encuentra inactiva o sin ningún `Convenio` vigente en la fecha de referencia (`RN-PRG-05`)
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema rechaza la operación con `422 Unprocessable Entity` y cuerpo `ProblemDetails` con `codigo = "CONVENIO_VENCIDO"`.

#### Scenario: Respuesta 404 cuando falta programa, carrera elegible, permanencia o arancel vigente
- **GIVEN** un `programaBecaId` inexistente, una `carreraId` que no existe, está inactiva o no forma parte de `CriteriosElegibilidad.CarrerasElegiblesIds`, un programa sin `CondicionesPermanencia` o la ausencia de un `CostoMatriculaReferencia` en estado `VIGENTE` para `(carreraId, periodoId)`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/condiciones?carreraId={carreraId}&periodoId={periodoId}`
- **THEN** el sistema responde `404 Not Found`.

#### Scenario: Rechazo 400 cuando los parámetros de consulta son inválidos
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/condiciones` donde `programaBecaId`, `carreraId` o `periodoId` es `Guid.Empty` o falta algún parámetro obligatorio
- **WHEN** el sistema valida los parámetros de entrada
- **THEN** responde `400 Bad Request`.

### Requirement: Contrato Interno de Consulta de Disponibilidad de Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/disponibilidad` bajo el permiso PBAC `programas:leer`, devolviendo un DTO 1:1 con `DisponibilidadRankingClient.cs` (`programaBecaId`, `moneda`, `presupuestoDisponible`, `comprometidoRenovacionesPendientes`, `cuposDisponibles`), donde `presupuestoDisponible` expresa el saldo bruto antes de descontar `comprometidoRenovacionesPendientes`.

#### Scenario: Consulta exitosa de disponibilidad sin renovaciones pendientes
- **GIVEN** un `ProgramaBeca` existente con `Moneda = "USD"`, `CuposDisponibles = 5`, `PresupuestoDisponible = 12000.00` y sin reservas de tipo `RENOVACION` pendientes ni confirmadas
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `200 OK` con `programaBecaId`, `moneda = "USD"`, `presupuestoDisponible = 12000.00`, `comprometidoRenovacionesPendientes = 0.00` y `cuposDisponibles = 5`.

#### Scenario: Consulta exitosa de disponibilidad con renovaciones pendientes evitando doble descuento
- **GIVEN** un `ProgramaBeca` existente con `PresupuestoDisponible = 8000.00` y reservas de tipo `RENOVACION` en estado `Reservada` o `Confirmada` cuya sumatoria de monto es `2000.00`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `200 OK` con `presupuestoDisponible = 10000.00` (`PresupuestoDisponible + 2000.00`) y `comprometidoRenovacionesPendientes = 2000.00`, preservando la identidad `presupuestoDisponible - comprometidoRenovacionesPendientes == ProgramaBeca.PresupuestoDisponible`.

#### Scenario: Respuesta 404 cuando el programa no existe en disponibilidad
- **GIVEN** un `programaBecaId` que no corresponde a ningún `ProgramaBeca` registrado
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **THEN** el sistema responde `404 Not Found`.

### Requirement: Autorización PBAC para Contratos Internos de Programas
El sistema `MS-PRG` SHALL resolver dinámicamente en `ProveedorPoliticasPermiso` las políticas PBAC `programas:*` (`programas:leer`, `programas:asignar_cupos`, `programas:crear`, `programas:editar`) validando el claim JWT `permissions` como arreglo de strings, rechazando solicitudes no autenticadas con `401 Unauthorized` y solicitudes sin el permiso exigido con `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

#### Scenario: Rechazo 401 y 403 PERMISO_DENEGADO en endpoints internos de programas
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/condiciones` o `GET /internal/v1/programas/{programaBecaId}/disponibilidad`
- **WHEN** la solicitud carece de token autenticado o presenta un token sin el permiso `programas:leer` en el claim `permissions`
- **THEN** el sistema responde `401 Unauthorized` si no está autenticada, o `403 Forbidden` con `ProblemDetails.Extensions["codigo"] = "PERMISO_DENEGADO"` si carece del permiso requerido.

### Requirement: Contrato Interno de Consulta de Calendario Académico del Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, fechaLimiteReporteAcademico, activo: true }` compatible 1:1 con `CalendarioAcademicoProgramaClient`. MUST responder `404` ante ausencia/inactividad y `400` ante parámetros vacíos.

#### Scenario: Consulta exitosa de calendario académico activo para programa y período
- **GIVEN** un `ProgramaBeca` en estado operativo (`CONFIGURADO` o `ACTIVO`) con un `CalendarioAcademicoPrograma` activo registrado para `(programaBecaId, periodoAcademicoId)` con `fechaLimiteReporteAcademico = 2027-06-15`
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId, fechaLimiteReporteAcademico: "2027-06-15", activo: true }`.

#### Scenario: Respuesta 404 cuando el programa no existe o está inactivo
- **GIVEN** un `programaBecaId` inexistente o un `ProgramaBeca` en estado no operativo (`BORRADOR`, `CERRADO` o `ARCHIVADO`)
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "PROGRAMA_BECA_NO_ENCONTRADO"` o `codigo = "PROGRAMA_BECA_INACTIVO"` respectivamente.

#### Scenario: Respuesta 404 cuando el período carece de calendario o el calendario está inactivo
- **GIVEN** un `ProgramaBeca` operativo sin `CalendarioAcademicoPrograma` para `periodoAcademicoId` o con un calendario marcado con `activo = false`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "CALENDARIO_ACADEMICO_NO_ENCONTRADO"`, sin devolver `200 OK` con `activo: false`.

#### Scenario: Rechazo 400, 401 y 403 por parámetros inválidos o autorización insuficiente en calendario académico
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `programaBecaId` o `periodoAcademicoId` es `Guid.Empty`, falta autenticación o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Contrato Interno de Consulta de Plan de Desembolsos del Programa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, frecuencia, destinatario, fechaInicio, fechaFin, cuotas }` compatible 1:1 con `PlanDesembolsoProgramaClient`. MUST responder `404` ante ausencia/inactividad y `400` ante parámetros vacíos.

#### Scenario: Consulta exitosa de plan de desembolsos activo con cuotas ordenadas y válidas
- **GIVEN** un `ProgramaBeca` en estado operativo (`CONFIGURADO` o `ACTIVO`) con un `PlanDesembolsoPrograma` activo para `(programaBecaId, periodoAcademicoId)`, `frecuencia = "MENSUAL"`, `destinatario = "BECARIO"`, `fechaInicio = 2027-01-01`, `fechaFin = 2027-06-30` y cuotas consecutivas desde `1` en orden cronológico con montos positivos de hasta dos decimales
- **WHEN** un cliente de servicio con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **THEN** el sistema responde `200 OK` con el payload completo exacto y `cuotas` ordenadas ascendentemente por `numeroCuota`.

#### Scenario: Respuesta 404 cuando el programa no existe, está inactivo o el período no tiene plan activo
- **GIVEN** un `programaBecaId` inexistente, un `ProgramaBeca` en estado no operativo (`BORRADOR`, `CERRADO` o `ARCHIVADO`), o un período sin `PlanDesembolsoPrograma` activo (`activo = false` o inexistente)
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y código específico (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `PLAN_DESEMBOLSOS_NO_ENCONTRADO`).

#### Scenario: Rechazo 400, 401 y 403 por parámetros inválidos o autorización insuficiente en plan de desembolsos
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `programaBecaId` o `periodoAcademicoId` es `Guid.Empty`, falta autenticación o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Configuración Administrativa de Calendario Académico por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` protegido por PBAC `programas:editar` para registrar o actualizar el `CalendarioAcademicoPrograma` de un período, validando `fechaLimiteReporteAcademico`, ventana de renovación opcional, `periodoSiguienteId` opcional distinto del período actual y estado editable del programa.

#### Scenario: Registro o actualización exitosa de calendario académico para un programa y período
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico` con `fechaLimiteReporteAcademico` válida, `activo = true`, opcionalmente `ventanaRenovacionInicio <= ventanaRenovacionFin` y opcionalmente `periodoSiguienteId` distinto de `periodoAcademicoId`
- **THEN** el sistema persiste o actualiza el `CalendarioAcademicoPrograma` único para `(programaId, periodoAcademicoId)` y responde `200 OK` con el detalle configurado incluyendo `periodoSiguienteId`.

#### Scenario: Rechazo por fechas de calendario inválidas o programa cerrado/archivado
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `fechaLimiteReporteAcademico` está vacía, se informa solo un extremo de la ventana de renovación o `ventanaRenovacionFin < ventanaRenovacionInicio`, `periodoSiguienteId == periodoAcademicoId` o `Guid.Empty`, o el programa está en estado `CERRADO` o `ARCHIVADO`
- **THEN** el sistema rechaza la operación con `400 Bad Request` para errores de validación o `409 Conflict` (`ESTADO_PROGRAMA_INVALIDO`) si el programa no admite configuración.

### Requirement: Configuración Administrativa de Plan de Desembolsos por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` protegido por PBAC `programas:editar` para registrar o actualizar el `PlanDesembolsoPrograma` y sus `CuotaPlanDesembolso` por `(programaId, periodoAcademicoId)`, admitiendo además `costoMatriculaReferenciaId`, `requiereNuevaFirma` y `urlPlantillaCompromiso` opcionales para sustentar el plan de renovación.

#### Scenario: Registro o actualización exitosa de plan de desembolsos con cuotas válidas
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos` con `frecuencia` (`MENSUAL` o `SEMESTRAL`), `destinatario` (`BECARIO` o `INSTITUCION`), `fechaInicio <= fechaFin`, cuotas válidas y opcionalmente `costoMatriculaReferenciaId`, `requiereNuevaFirma` (coherente con `ProgramaBeca.RequiereCompromisoFirmado`) y `urlPlantillaCompromiso` (`<= 2048` caracteres)
- **THEN** el sistema persiste o reconcilia atómicamente el `PlanDesembolsoPrograma` y sus cuotas para `(programaId, periodoAcademicoId)` y responde `200 OK` con el plan configurado.

#### Scenario: Rechazo por invariantes inválidas de cuotas, fechas o códigos de enumeración
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `frecuencia`, `destinatario`, `fechaInicio`/`fechaFin` o `cuotas` violan las invariantes, `requiereNuevaFirma == true` en un programa con `requiereCompromisoFirmado == false`, o `urlPlantillaCompromiso` excede `2048` caracteres
- **THEN** el sistema rechaza la operación con `400 Bad Request` (`PLAN_DESEMBOLSOS_INVALIDO` o `VALIDACION_INVALIDA`) sin modificar el estado persistido.

### Requirement: Contrato Interno de Consulta de Ventana de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/renovacion` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, ventanaRenovacionInicio, ventanaRenovacionFin, activo, permiteRenovacionTardiaExcepcional }` compatible 1:1 con `VentanaRenovacionProgramaClient`. MUST responder `404` si falta programa, está inactivo, faltan condiciones o no tiene ventana configurada, y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de ventana de renovación configurada
- **GIVEN** un `ProgramaBeca` operativo (`CONFIGURADO` o `ACTIVO`) con `CondicionesPermanencia` (`permiteRenovacionTardiaExcepcional = true`) y un `CalendarioAcademicoPrograma` para `periodoSolicitadoId` con `ventanaRenovacionInicio = 2027-06-20`, `ventanaRenovacionFin = 2027-06-30` y `activo = true`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId: periodoSolicitadoId, ventanaRenovacionInicio: "2027-06-20", ventanaRenovacionFin: "2027-06-30", activo: true, permiteRenovacionTardiaExcepcional: true }`.

#### Scenario: Respuesta 404 cuando falta programa, está inactivo o carece de ventana de renovación
- **GIVEN** un `programaBecaId` inexistente, un programa en estado no operativo (`BORRADOR`, `CERRADO`, `ARCHIVADO`), un programa sin `CondicionesPermanencia`, o un período sin calendario o con `ventanaRenovacionInicio`/`ventanaRenovacionFin` nulas
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y código específico (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `VENTANA_RENOVACION_NO_ENCONTRADA`).

#### Scenario: Rechazo 400, 401 y 403 en ventana de renovación
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/renovacion`
- **WHEN** `programaBecaId` o `periodoSolicitadoId` es `Guid.Empty`, falta autenticación o el token carece de `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request`, `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Contrato Interno de Consulta de Período Siguiente de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoOrigenId:guid}/siguiente` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoOrigenId, periodoSiguienteId, ventana }` compatible 1:1 con `PeriodoSiguienteRenovacionProgramaClient`. MUST responder `404` si no existe enlace explícito a un período siguiente distinto con ventana configurada, y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de período siguiente y su ventana de renovación
- **GIVEN** un `ProgramaBeca` operativo con `CondicionesPermanencia`, un `CalendarioAcademicoPrograma` para `periodoOrigenId` con `periodoSiguienteId = P2` (`P2 != periodoOrigenId`), y un `CalendarioAcademicoPrograma` para `P2` con ventana de renovación configurada
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoOrigenId, periodoSiguienteId: P2, ventana: { periodoAcademicoId: P2, ventanaRenovacionInicio, ventanaRenovacionFin, activo, permiteRenovacionTardiaExcepcional } }`.

#### Scenario: Respuesta 404 cuando el período origen no tiene siguiente o el siguiente carece de ventana
- **GIVEN** un `ProgramaBeca` inexistente/inactivo, un período origen sin calendario o con `periodoSiguienteId == null`, o un período siguiente sin ventana de renovación configurada
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoOrigenId}/siguiente`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO`, `PERIODO_SIGUIENTE_NO_ENCONTRADO` o `VENTANA_RENOVACION_NO_ENCONTRADA`).

### Requirement: Contrato Interno de Consulta de Plan de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/plan-renovacion` bajo PBAC `programas:leer`, devolviendo el plan completo compatible 1:1 con `PlanNuevoPeriodoProgramaClient` (programa, arancel vigente, cobertura, permanencia, firma/plantilla y cuotas). MUST responder `404` si falta cualquiera de las piezas vigentes o las cuotas no coinciden con la cobertura calculada.

#### Scenario: Consulta exitosa de plan de renovación completo y consistente
- **GIVEN** un `ProgramaBeca` operativo con `CondicionesPermanencia`, `PlanDesembolsoPrograma` activo para `periodoSolicitadoId`, `CostoMatriculaReferencia` en estado `VIGENTE` para `periodoSolicitadoId` en `USD`, `urlPlantillaCompromiso` presente cuando `requiereCompromisoFirmado == true`, y suma de cuotas igual al monto calculado por `PoliticaCobertura`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion`
- **THEN** el sistema responde `200 OK` con todos los campos requeridos por `PlanNuevoPeriodoProgramaClient` (`programaBecaId`, `periodoAcademicoId`, `nombrePrograma`, `permiteAcumulacion`, `costoMatricula`, `politicaCobertura`, `condicionesPermanencia`, `requiereCompromisoFirmado`, `requiereNuevaFirma`, `urlPlantillaCompromiso`, `frecuencia`, `destinatario`, `fechaInicio`, `fechaFin` y `cuotas` ordenadas).

#### Scenario: Respuesta 404 cuando falta arancel vigente, plan activo, plantilla obligatoria o consistencia financiera
- **GIVEN** un `ProgramaBeca` inexistente/inactivo, sin `CondicionesPermanencia`, sin `PlanDesembolsoPrograma` activo para `periodoSolicitadoId`, sin `CostoMatriculaReferencia` vigente para ese período, con `requiereCompromisoFirmado == true` sin `urlPlantillaCompromiso`, o cuya suma de cuotas difiere del monto de cobertura
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `PLAN_RENOVACION_NO_ENCONTRADO`).

### Requirement: Contrato Interno de Consulta Preliminar de Disponibilidad de Renovación
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/disponibilidad-renovacion?montoSolicitado={0.00}` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, montoSolicitado, tieneDisponibilidad }` compatible 1:1 con `PresupuestoRenovacionProgramaClient` sin comprometer fondos. MUST responder `400` si `montoSolicitado <= 0` o tiene más de dos decimales y `404` si el programa no existe o está inactivo.

#### Scenario: Consulta preliminar con disponibilidad suficiente e insuficiente sin mutar presupuesto
- **GIVEN** un `ProgramaBeca` operativo con `PresupuestoDisponible = 1000.00`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/disponibilidad-renovacion?montoSolicitado=800.00` y luego con `montoSolicitado=1200.00`
- **THEN** el sistema responde `200 OK` con `tieneDisponibilidad = true` para `800.00` y `tieneDisponibilidad = false` para `1200.00`, repitiendo `programaBecaId`, `periodoAcademicoId` y `montoSolicitado` sin modificar `PresupuestoReservado` ni `PresupuestoDisponible`.

#### Scenario: Rechazo 400 por monto inválido y 404 por programa inexistente o inactivo
- **GIVEN** una solicitud a `disponibilidad-renovacion`
- **WHEN** `montoSolicitado <= 0`, tiene más de dos decimales o algún GUID es vacío, o bien el programa no existe o no está operativo
- **THEN** el sistema responde `400 Bad Request` para parámetros inválidos o `404 Not Found` (`PROGRAMA_BECA_NO_ENCONTRADO` / `PROGRAMA_BECA_INACTIVO`) para programa ausente o inactivo.

### Requirement: Contrato Interno de Consulta de Política de Pausa
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/politica-pausa?periodoId={periodoAcademicoId}` bajo PBAC `programas:leer`, devolviendo `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos, estado: "ACTIVO" }`. MUST validar que el programa exista, esté `ACTIVO`, tenga `CondicionesPermanencia` y posea un calendario académico activo (`Activo == true`) para `periodoId`; responderá `404` en caso contrario y `400` ante `Guid.Empty`.

#### Scenario: Consulta exitosa de política de pausa en programa activo
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` con `CondicionesPermanencia.DuracionMaximaPausaPeriodos = 2` (o `0` cuando no habilita pausas) y un `CalendarioAcademicoPrograma` activo (`Activo = true`) para `periodoAcademicoId`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `200 OK` con `{ programaBecaId, periodoAcademicoId, duracionMaximaPausaPeriodos: 2, estado: "ACTIVO" }`.

#### Scenario: Respuesta 404 cuando el programa no existe, no está en estado ACTIVO o carece de condiciones
- **GIVEN** un `programaBecaId` inexistente, un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO`, `CERRADO` o `ARCHIVADO`, o un programa sin `CondicionesPermanencia`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` (`PROGRAMA_BECA_NO_ENCONTRADO`, `PROGRAMA_BECA_INACTIVO` o `POLITICA_PAUSA_NO_ENCONTRADA`).

#### Scenario: Respuesta 404 cuando el período no existe o está inactivo en calendarios_academicos_programa
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` con `CondicionesPermanencia` válidas y un `periodoId` que no tiene registro en `programas.calendarios_academicos_programa` o cuyo registro tiene `Activo = false`
- **WHEN** se consulta `GET /internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails.Extensions["codigo"] = "POLITICA_PAUSA_NO_ENCONTRADA"`.

#### Scenario: Rechazo 400 cuando periodoId es ausente o Guid.Empty
- **GIVEN** una solicitud a `GET /internal/v1/programas/{programaBecaId}/politica-pausa` sin parámetro `periodoId` o con `periodoId = 00000000-0000-0000-0000-000000000000`
- **WHEN** el sistema valida la solicitud
- **THEN** responde `400 Bad Request` con `codigo = "SOLICITUD_INVALIDA"`.

### Requirement: Contrato Interno de Consulta de Vínculo Programa–Universidad
El sistema `MS-PRG` SHALL exponer `GET /internal/v1/programas/{programaBecaId:guid}/universidades/{universidadAliadaId:guid}/vinculo` bajo S2S y PBAC `programas:leer`, respondiendo `200 OK` con `{ programaBecaId, universidadAliadaId, programaEstado, universidadActiva, tieneConvenioVigente, vinculadaAlPrograma, usuarioEnlaceId }`. MUST responder `400 SOLICITUD_INVALIDA` ante `Guid.Empty`, `404` diferenciado si falta programa o universidad, y `401`/`403 PERMISO_DENEGADO` sin autorización.

#### Scenario: Consulta exitosa de universidad activa con convenio vigente vinculada al programa
- **GIVEN** un `ProgramaBeca` en estado `ACTIVO` cuyos `CriteriosElegibilidad.UniversidadesElegiblesIds` incluyen a una `UniversidadAliada` en estado `ACTIVA` con al menos un `Convenio` en estado `VIGENTE` y `FechaFin >= fechaUtcServidor` y `UsuarioEnlaceId` asignado
- **WHEN** un cliente de servicio autenticado con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `200 OK` con `programaEstado = "ACTIVO"`, `universidadActiva = true`, `tieneConvenioVigente = true`, `vinculadaAlPrograma = true` y el `usuarioEnlaceId` correspondiente.

#### Scenario: Respuesta 200 OK con el estado real del programa y banderas en falso ante universidad no vinculada, convenio vencido, universidad inactiva o programa no activo
- **GIVEN** un `ProgramaBeca` existente (en estado `BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO`) y una `UniversidadAliada` existente que puede no figurar en `UniversidadesElegiblesIds` (o el programa carecer de criterios configurados), estar en estado `INACTIVA` o tener todos sus convenios vencidos/suspendidos o con `FechaFin < fechaUtcServidor`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `200 OK` (sin devolver `404` por estado no activo del programa) exponiendo el código canónico real en `programaEstado` (`BORRADOR`, `CONFIGURADO`, `ACTIVO`, `CERRADO` o `ARCHIVADO`) y evaluando cada bandera en `false` según corresponda (`vinculadaAlPrograma`, `universidadActiva`, `tieneConvenioVigente`).

#### Scenario: Respuesta 404 diferenciada cuando no existe el programa o no existe la universidad aliada
- **GIVEN** una solicitud con identificadores `Guid` no vacíos donde `programaBecaId` no corresponde a ningún `ProgramaBeca` o donde el programa existe pero `universidadAliadaId` no corresponde a ninguna `UniversidadAliada`
- **WHEN** un cliente con permiso `programas:leer` consulta `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **THEN** el sistema responde `404 Not Found` con `ProblemDetails` y `codigo = "PROGRAMA_BECA_NO_ENCONTRADO"` si falta el programa, o `codigo = "UNIVERSIDAD_ALIADA_NO_ENCONTRADA"` si falta la universidad aliada.

#### Scenario: Rechazo 400, 401 y 403 por parámetros vacíos o autorización insuficiente
- **GIVEN** una solicitud hacia `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`
- **WHEN** `programaBecaId` o `universidadAliadaId` es `Guid.Empty`, falta token autenticado o el token carece del permiso `programas:leer`
- **THEN** el sistema responde respectivamente `400 Bad Request` (`codigo = "SOLICITUD_INVALIDA"`), `401 Unauthorized` o `403 Forbidden` (`codigo = "PERMISO_DENEGADO"`).

### Requirement: Semántica UTC y Privacidad del Vínculo Programa–Universidad
El sistema `MS-PRG` SHALL calcular `tieneConvenioVigente` contra la fecha UTC del servidor (`DateOnly` de `DateTimeOffset.UtcNow`), evaluar `vinculadaAlPrograma` en fallo cerrado (`false` si `CriteriosElegibilidad` es nulo o `UniversidadesElegiblesIds` está vacía o no contiene la universidad), y MUST restringir la entrega de `usuarioEnlaceId` exclusivamente a la respuesta HTTP S2S sin registrarlo en logs ni exponerlo en eventos o APIs públicas.

#### Scenario: Evaluación determinista con fecha UTC del servidor en el límite de vigencia del convenio
- **GIVEN** una `UniversidadAliada` en estado `ACTIVA` cuyo único `Convenio` vigente tiene `FechaFin = 2026-12-31`
- **WHEN** se consulta el vínculo con fecha UTC del servidor `2026-12-31` y luego con fecha UTC del servidor `2027-01-01`
- **THEN** el sistema devuelve `tieneConvenioVigente = true` en `2026-12-31` y `tieneConvenioVigente = false` en `2027-01-01`, manteniendo `universidadActiva = true`.

#### Scenario: Evaluación en fallo cerrado cuando el programa no tiene criterios o no incluye la universidad
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR` sin `CriteriosElegibilidad` configurados (o con `UniversidadesElegiblesIds` vacía o sin contener `universidadAliadaId`)
- **WHEN** se consulta el vínculo para esa `universidadAliadaId`
- **THEN** el sistema devuelve `200 OK` con `vinculadaAlPrograma = false`, sin interpretar listas vacías como acceso abierto ni habilitar vínculos indirectos por carreras fuera de `UniversidadesElegiblesIds`.

#### Scenario: Restricción de privacidad sobre usuarioEnlaceId en la consulta interna
- **GIVEN** una `UniversidadAliada` con `UsuarioEnlaceId` asignado (o `null`)
- **WHEN** `MS-PRG` procesa la consulta de vínculo programa–universidad
- **THEN** `usuarioEnlaceId` se retorna únicamente en el payload JSON de `GET /internal/v1/programas/{programaBecaId}/universidades/{universidadAliadaId}/vinculo`, sin emitirse en eventos de integración, sin escribirse en registros de `ILogger` y sin exponerse en endpoints públicos `/api/v1/...`.

### Requirement: Verificación Persistente en PostgreSQL del Contrato Interno de Plan de Desembolsos
El sistema `MS-PRG` SHALL demostrar en PostgreSQL real que `ConfigurarPlanDesembolsos` y `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` persisten, reconcilian in-place y consultan planes `MENSUAL`/`SEMESTRAL` y `BECARIO`/`INSTITUCION` con cuotas ordenadas consecutivamente, devolviendo `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` ante planes inactivos o inexistentes.

#### Scenario: Persistencia, actualización in-place sin colisión de índice único y lectura ordenada en PostgreSQL
- **GIVEN** un `ProgramaBeca` activo en PostgreSQL y una configuración inicial `MENSUAL`/`BECARIO` con 3 cuotas para `periodoAcademicoId`
- **WHEN** se consulta el plan por `ObtenerPlanDesembolsosInternoQueryHandler`, luego se actualiza in-place a `SEMESTRAL`/`INSTITUCION` con 2 cuotas vía `ConfigurarPlanDesembolsosCommandHandler` y se vuelve a consultar
- **THEN** la primera consulta devuelve `MENSUAL`/`BECARIO` con 3 cuotas ordenadas `1..3`, la actualización no colisiona con el índice único `(plan_desembolso_programa_id, numero_cuota)` y la segunda consulta devuelve `SEMESTRAL`/`INSTITUCION` con exactamente 2 cuotas ordenadas `1..2`

#### Scenario: Respuesta 404 en PostgreSQL para plan inactivo, período sin plan o programa inexistente
- **GIVEN** un programa existente con un plan marcado `activo = false` para `periodoAcademicoId`, otro período sin plan configurado y un `programaBecaId` inexistente
- **WHEN** se consulta `ObtenerPlanDesembolsosInternoQueryHandler` para cada uno de los tres casos
- **THEN** el sistema lanza respectivamente `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (plan inactivo), `404 PLAN_DESEMBOLSOS_NO_ENCONTRADO` (período sin plan) y `404 PROGRAMA_BECA_NO_ENCONTRADO` (programa inexistente)

### Requirement: Causa de indisponibilidad de política de pausa

MS-PRG SHALL conservar el código HTTP 404 y `codigo = POLITICA_PAUSA_NO_ENCONTRADA` del contrato v1 e identificar la causa mediante una extensión de ProblemDetails.

#### Scenario: Programa sin condiciones

- **WHEN** el programa activo carece de condiciones válidas de permanencia
- **THEN** la causa es `POLITICA_PAUSA_NO_CONFIGURADA`

#### Scenario: Periodo sin calendario

- **WHEN** el programa tiene condiciones válidas pero no tiene calendario activo para el periodo solicitado
- **THEN** la causa es `CALENDARIO_ACADEMICO_NO_ENCONTRADO`

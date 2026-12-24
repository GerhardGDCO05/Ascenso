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
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` protegido por PBAC `programas:editar` para registrar o actualizar el `CalendarioAcademicoPrograma` de un período específico, validando `fechaLimiteReporteAcademico` obligatoria, coherencia de ventana de renovación opcional (`ventanaRenovacionInicio <= ventanaRenovacionFin`) y estado editable del programa.

#### Scenario: Registro o actualización exitosa de calendario académico para un programa y período
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico` con `fechaLimiteReporteAcademico` válida, `activo = true` y opcionalmente `ventanaRenovacionInicio <= ventanaRenovacionFin`
- **THEN** el sistema persiste o actualiza el `CalendarioAcademicoPrograma` único para `(programaId, periodoAcademicoId)` y responde `200 OK` con el detalle configurado.

#### Scenario: Rechazo por fechas de calendario inválidas o programa cerrado/archivado
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/calendario-academico`
- **WHEN** `fechaLimiteReporteAcademico` está vacía, se informa solo un extremo de la ventana de renovación o `ventanaRenovacionFin < ventanaRenovacionInicio`, o el programa está en estado `CERRADO` o `ARCHIVADO`
- **THEN** el sistema rechaza la operación con `400 Bad Request` para errores de validación de fechas o `409 Conflict` (`ESTADO_PROGRAMA_INVALIDO`) si el programa no admite configuración.

### Requirement: Configuración Administrativa de Plan de Desembolsos por Período
El sistema `MS-PRG` SHALL exponer `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` protegido por PBAC `programas:editar` para registrar o actualizar el `PlanDesembolsoPrograma` y sus `CuotaPlanDesembolso` por `(programaId, periodoAcademicoId)`, haciendo cumplir en dominio todas las invariantes exigidas por `PlanDesembolsoProgramaClient`.

#### Scenario: Registro o actualización exitosa de plan de desembolsos con cuotas válidas
- **GIVEN** un `ProgramaBeca` en estado `BORRADOR`, `CONFIGURADO` o `ACTIVO` y un operador con permiso `programas:editar`
- **WHEN** envía `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos` con `frecuencia` (`MENSUAL` o `SEMESTRAL`), `destinatario` (`BECARIO` o `INSTITUCION`), `fechaInicio <= fechaFin`, `activo = true` y al menos una cuota con `numeroCuota` consecutivo desde `1`, `fechaProgramada` dentro de `[fechaInicio, fechaFin]` en orden no decreciente y `monto > 0` con hasta dos decimales
- **THEN** el sistema persiste o reemplaza atómicamente el `PlanDesembolsoPrograma` y sus cuotas para `(programaId, periodoAcademicoId)` y responde `200 OK` con el plan configurado.

#### Scenario: Rechazo por invariantes inválidas de cuotas, fechas o códigos de enumeración
- **GIVEN** una solicitud `PUT /api/v1/programas/{programaId}/periodos/{periodoAcademicoId}/plan-desembolsos`
- **WHEN** `frecuencia` no es `MENSUAL|SEMESTRAL`, `destinatario` no es `BECARIO|INSTITUCION`, `fechaFin < fechaInicio`, `cuotas` está vacía, `numeroCuota` no es consecutivo desde `1`, alguna `fechaProgramada` queda fuera de `[fechaInicio, fechaFin]` o desordenada, o algún `monto <= 0` o posee más de dos decimales
- **THEN** el sistema rechaza la operación con `400 Bad Request` (`PLAN_DESEMBOLSOS_INVALIDO` o `VALIDACION_INVALIDA`) sin modificar el estado persistido.

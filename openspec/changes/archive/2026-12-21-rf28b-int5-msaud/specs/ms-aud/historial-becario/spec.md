# Spec Delta: MS-AUD Historial Integral por la Fundación (HU-28B)

## Purpose

Permitir que el personal autorizado de la Fundación audite la trayectoria completa de una persona y verifique la regla de no doble beneficio activo (`RF-28`, `HU-28B`).

## ADDED Requirements

### Requirement: Ficha completa de la persona

Un usuario con el permiso `historial:leer` (asignado por defecto a `COORDINADOR_PROGRAMA`, `ADMIN_FINANCIERO` y `DIRECCION`) SHALL consultar la ficha de cualquier postulante o becario con todas sus becas en cualquier programa y periodo, el último estado de cada beca y sus hechos paginados, opcionalmente filtrados por un periodo académico histórico.

#### Scenario: Consulta de la ficha

- **GIVEN** una persona con becas en distintos programas y periodos
- **WHEN** un coordinador consulta su ficha
- **THEN** recibe todas sus becas con su último estado y sus hechos del más reciente al más antiguo

#### Scenario: Selección de un periodo histórico

- **GIVEN** una persona con hechos en varios periodos
- **WHEN** el coordinador selecciona un periodo académico
- **THEN** los hechos se limitan a ese periodo y la ficha conserva todas las becas

#### Scenario: Usuario sin permiso

- **GIVEN** un becario con solo `historial:leer_propio`
- **WHEN** intenta consultar la ficha de otra persona
- **THEN** el acceso es denegado con `403`

### Requirement: Alerta de doble beneficio activo

La ficha SHALL incluir una alerta de conflicto por cada periodo académico en el que la persona tenga dos o más becas cuyo último estado sea `ACTIVA`.

#### Scenario: Dos becas activas en el mismo periodo

- **GIVEN** una persona con dos becas `ACTIVA` en el mismo periodo
- **WHEN** se consulta su ficha
- **THEN** la ficha indica conflicto de doble beneficio con el periodo, las becas y los programas involucrados

#### Scenario: Sin conflicto

- **GIVEN** una persona con una beca `ACTIVA` y otra `CONCLUIDA` en el mismo periodo
- **WHEN** se consulta su ficha
- **THEN** la ficha no muestra alerta

### Requirement: Búsqueda por programa o periodo

Un usuario con `historial:leer` SHALL buscar las becas de un programa y/o periodo académico con su último estado, paginadas. Una búsqueda sin programa ni periodo SHALL rechazarse con `400 CONSULTA_INVALIDA`.

#### Scenario: Búsqueda por programa

- **GIVEN** becas de varios programas
- **WHEN** finanzas busca por un programa
- **THEN** recibe solo las becas de ese programa con su último estado

#### Scenario: Búsqueda sin filtros

- **GIVEN** un usuario autorizado
- **WHEN** busca sin programa ni periodo
- **THEN** la consulta es rechazada con `400 CONSULTA_INVALIDA`

### Requirement: Constancia de la consulta administrativa

Cada consulta de la ficha o búsqueda SHALL registrarse antes de responder en `audit.registro_acceso_consulta` con el usuario del token, sus roles, la persona consultada y los filtros. La constancia SHALL ser inmutable en el motor de base de datos.

#### Scenario: Registro de la consulta

- **GIVEN** un coordinador autenticado
- **WHEN** consulta la ficha de una persona
- **THEN** queda una constancia con su identificador, sus roles, la persona consultada y la fecha

#### Scenario: Intento de borrar constancias

- **GIVEN** constancias registradas
- **WHEN** se ejecuta `DELETE` o `TRUNCATE` sobre la tabla
- **THEN** PostgreSQL rechaza la operación

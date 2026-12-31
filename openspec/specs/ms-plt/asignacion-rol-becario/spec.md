# ms-plt/asignacion-rol-becario Specification

## Purpose

Garantizar en `MS-PLT` la asignación automática, aditiva e idempotente del rol de realm `BECARIO` en Keycloak cuando `MS-BEC` publica `BecaActivada`, manteniendo desacoplada la autorización de compromisos en `MS-BEC`.

## Requirements

### Requirement: Consumo de BecaActivada en cola dedicada

`MS-PLT` SHALL escuchar el evento de integración `Ascenso.Becas:BecaActivada` desde RabbitMQ en una cola dedicada (`ms-plt.asignacion-rol-becario`) sin declarar ni alterar el exchange de `MS-BEC`.

#### Scenario: Evento válido recibido con postulanteEstudianteId

- **GIVEN** un mensaje `BecaActivada` con `eventId`, `correlationId` y `postulanteEstudianteId` válidos
- **WHEN** el consumidor procesa el mensaje
- **THEN** invoca la asignación del rol `BECARIO` en Keycloak para el usuario cuyo atributo exacto `postulante_id` coincide con `postulanteEstudianteId`
- **AND** registra el `eventId` como procesado tras completar la operación.

### Requirement: Asignación estrictamente aditiva e idempotente del rol BECARIO

La asignación del rol `BECARIO` SHALL preservar los roles existentes del usuario (incluyendo `POSTULANTE` y roles técnicos de Keycloak) y no SHALL revocar sesiones ni fallar si el usuario ya posee el rol.

#### Scenario: Postulante sin rol BECARIO recibe el rol automáticamente

- **GIVEN** un usuario en Keycloak con `postulante_id` coincidente y roles `POSTULANTE` y `default-roles-ascenso`
- **WHEN** se procesa `BecaActivada`
- **THEN** se agrega únicamente el rol `BECARIO` sin eliminar `POSTULANTE` ni roles técnicos
- **AND** las sesiones existentes del usuario no se revocan.

#### Scenario: Evento duplicado o usuario que ya tiene el rol

- **GIVEN** un `eventId` previamente registrado como procesado o un usuario que ya posee el rol `BECARIO`
- **WHEN** llega `BecaActivada`
- **THEN** el sistema omite la mutación duplicada de forma idempotente sin error.

### Requirement: Manejo tolerante de advertencias y reintentos transitorios

El consumidor SHALL diferenciar ausencias de datos o de usuario (que se registran con advertencia estructurada y se marcan para evitar bucles infinitos) respecto a fallos transitorios del proveedor de identidad (que se propagan para reintento exponencial sin marcar el `eventId`).

#### Scenario: Evento sin postulanteEstudianteId o usuario no encontrado

- **GIVEN** un evento `BecaActivada` con `postulanteEstudianteId` nulo/vacío o sin coincidencia exacta en Keycloak
- **WHEN** se procesa el evento
- **THEN** se registra una advertencia estructurada con `eventId`, `correlationId` y `becaId`
- **AND** el evento se marca como procesado sin lanzar reintentos infinitos.

#### Scenario: Fallo transitorio de Keycloak

- **GIVEN** Keycloak responde con error HTTP transitorio o timeout al buscar o asignar el rol `BECARIO`
- **WHEN** se procesa el evento
- **THEN** el manejador propaga la excepción de dependencia no disponible para reintento exponencial
- **AND** no persiste el `eventId` como procesado hasta que una ejecución posterior concluya.

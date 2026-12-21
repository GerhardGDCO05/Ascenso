# Spec Delta: MS-AUD Panel Consolidado Institucional (HU-34A)

## Purpose

Dar a la Dirección una visión global y filtrable de postulantes, becarios activos y ejecución presupuestaria de todos los programas (`RF-34`, `HU-34A`).

## ADDED Requirements

### Requirement: Proyección de hechos reportables

`MS-AUD` SHALL consumir `HechoReportable` y guardar cada hecho en `audit.hecho_reporte_institucional`, una sola vez por `eventId`, rechazando sin reintentos los hechos con tipo desconocido o sin los datos que su tipo exige. La proyección SHALL ser inmutable en el motor de base de datos.

#### Scenario: Hecho válido reenviado

- **GIVEN** un `DESEMBOLSO_CONFIRMADO` con monto y moneda
- **WHEN** llega dos veces con el mismo `eventId`
- **THEN** se proyecta una sola vez

#### Scenario: Tipo desconocido

- **GIVEN** un `HechoReportable` con un `tipoHecho` que no existe
- **WHEN** `MS-AUD` lo recibe
- **THEN** no se proyecta y pasa a la cola de error

#### Scenario: Intento de alterar la proyección

- **GIVEN** hechos proyectados
- **WHEN** se ejecuta un `UPDATE` directo sobre la tabla
- **THEN** PostgreSQL rechaza la operación

### Requirement: Panel consolidado de la Dirección

Un usuario con el permiso `reportes:leer_institucional` SHALL obtener el total de postulantes distintos, los becarios activos (becas activadas sin finalización), el balance por moneda entre el presupuesto asignado y lo desembolsado neto de reversiones con su porcentaje de ejecución, el desglose por programa y la fecha de corte, filtrables por periodo académico, universidad aliada, carrera y programa.

#### Scenario: Indicadores globales

- **GIVEN** postulaciones, becas activadas y finalizadas, presupuestos y desembolsos de varios programas
- **WHEN** la Dirección consulta el panel de un periodo
- **THEN** recibe postulantes distintos, becarios activos, el balance por moneda con el porcentaje ejecutado y el desglose por programa

#### Scenario: Filtros multidimensionales

- **GIVEN** postulaciones de varias universidades y carreras
- **WHEN** la Dirección filtra por una universidad y una carrera
- **THEN** los indicadores se limitan a esas dimensiones

#### Scenario: Usuario sin permiso

- **GIVEN** un coordinador sin `reportes:leer_institucional`
- **WHEN** consulta el panel
- **THEN** el acceso es denegado con `403`, y sin autenticación con `401`

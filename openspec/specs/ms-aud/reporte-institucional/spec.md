# ms-aud/reporte-institucional Specification

## Purpose

Dar a la Dirección una visión global y filtrable de postulantes, becarios activos y ejecución presupuestaria de todos los programas (`RF-34`, `HU-34A`).

## Requirements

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

### Requirement: Cortes precalculados en segundo plano

`MS-AUD` SHALL servir el panel de Dirección desde cortes precalculados, reutilizados mientras estén vigentes, y SHALL recalcular periódicamente el corte global en segundo plano. Cada respuesta SHALL indicar su fecha de corte, y un fallo del recálculo no SHALL detener el servicio.

#### Scenario: Corte vigente

- **GIVEN** un corte del panel calculado hace menos que la vigencia configurada
- **WHEN** la Dirección vuelve a consultar con el mismo filtro
- **THEN** recibe el mismo corte, con su fecha de corte, sin ejecutar agregaciones

#### Scenario: Corte vencido

- **GIVEN** un corte más antiguo que la vigencia configurada
- **WHEN** la Dirección consulta
- **THEN** el panel se recalcula y la respuesta lleva la nueva fecha de corte

#### Scenario: Recálculo en segundo plano

- **GIVEN** el servicio iniciado con la actualización habilitada
- **WHEN** se cumple el intervalo configurado
- **THEN** el corte global se recalcula, y si la base falla se reintenta en el siguiente ciclo

### Requirement: Aislamiento de la carga de reportería

Las consultas de reportería SHALL ejecutarse con un pool de conexiones propio y limitado, en transacciones de solo lectura y con un tiempo máximo por consulta, y no SHALL ejecutarse más consultas de reportería a la vez que las configuradas.

#### Scenario: Intento de escritura

- **GIVEN** la conexión de reportería
- **WHEN** se intenta escribir en la base
- **THEN** PostgreSQL rechaza la operación por ser de solo lectura

#### Scenario: Consulta demasiado larga

- **GIVEN** un tiempo máximo de consulta configurado
- **WHEN** una consulta de reportería lo supera
- **THEN** PostgreSQL la cancela sin afectar a otras conexiones

#### Scenario: Muchas consultas a la vez

- **GIVEN** un máximo de una consulta de reportería simultánea
- **WHEN** varios usuarios piden filtros distintos al mismo tiempo
- **THEN** las consultas se ejecutan de una en una

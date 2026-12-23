# Spec Delta: MS-AUD Fundación del Servicio y Reglas Base del Dominio

## Purpose

Establecer la fundación arquitectónica hexagonal, el _Shared Kernel_ táctico de dominio y las invariantes fundamentales de negocio del microservicio `MS-AUD` (`Ascenso.Auditoria`) para la auditoría inmutable de decisiones, el historial unificado del becario y la reportería institucional y para donantes.

## ADDED Requirements

### Requirement: Aislamiento de la arquitectura hexagonal en MS-AUD

La solución `Ascenso.Auditoria.sln` SHALL estructurarse en cuatro capas con dependencias estrictamente hacia adentro: `Domain` no SHALL referenciar frameworks externos (`EntityFrameworkCore`, `AspNetCore`, `MassTransit`, `Npgsql`, `Firebase`, `Keycloak`), `Application` SHALL depender únicamente de `Domain`, `Infrastructure` SHALL implementar los puertos de `Domain` y `Application`, y `Api` SHALL actuar como punto de composición.

#### Scenario: Verificación de independencia del dominio y dirección de dependencias

- **GIVEN** los ensamblados compilados de `Ascenso.Auditoria.Domain`, `Application`, `Infrastructure` y `Api`
- **WHEN** se ejecuta la suite de pruebas de arquitectura (`Ascenso.Auditoria.ArchitectureTests`)
- **THEN** se comprueba que `Domain` no referencia ningún paquete de infraestructura ni capas externas
- **AND** se comprueba que `Application` no referencia `Infrastructure` ni `Api`, y que `Infrastructure` no referencia `Api`

### Requirement: Encapsulamiento estricto y Shared Kernel táctico del dominio

Toda entidad mutable de `MS-AUD` SHALL heredar de `EntidadAuditable` o `AggregateRoot` con identificador `UUIDv7` y token de concurrencia optimista (`Version`), todo registro de auditoría o histórico SHALL heredar de `EntidadInmutable` (_append-only_), y ninguna propiedad en `Ascenso.Auditoria.Domain` SHALL exponer un `set` público.

#### Scenario: Bloqueo de setters públicos en entidades del dominio

- **GIVEN** las clases de entidad y raíces de agregado definidas en `Ascenso.Auditoria.Domain`
- **WHEN** se inspeccionan sus propiedades mediante las pruebas de arquitectura y unitarias del _Shared Kernel_
- **THEN** ninguna propiedad mutable posee un método `set` público
- **AND** al actualizar la auditoría de una `EntidadAuditable` se incrementa `Version` y se registra la marca de tiempo en UTC

#### Scenario: Identificadores ordenables en el tiempo

- **GIVEN** dos entidades del dominio creadas de forma consecutiva
- **WHEN** se generan sus identificadores mediante `UuidV7`
- **THEN** ambos identificadores son de versión 7 y el segundo es mayor o igual que el primero en orden temporal

### Requirement: Inmutabilidad y encadenamiento criptográfico del registro de auditoría (RN-AUD-01)

Todo `RegistroAuditoria` SHALL ser _append-only_: una vez registrado no SHALL poder modificarse ni eliminarse, y SHALL encadenarse con el registro anterior mediante `hashAnterior` y `hashRegistro` (SHA-256) ordenados por `secuencia`. Toda decisión que cambie el estado de una postulación o beca SHALL incluir un `motivoJustificado`.

#### Scenario: Intento de modificar un registro de auditoría existente

- **GIVEN** un `RegistroAuditoria` ya registrado
- **WHEN** cualquier actor intenta modificarlo o eliminarlo
- **THEN** la operación es rechazada y el registro original permanece intacto

#### Scenario: Detección de manipulación en la cadena de auditoría

- **GIVEN** una secuencia de registros de auditoría encadenados
- **WHEN** se recalcula el `hashRegistro` de cada registro a partir de su contenido y del `hashAnterior`
- **THEN** cualquier alteración del contenido de un registro produce una discrepancia que identifica la `secuencia` comprometida

### Requirement: Anonimización de reportes a donantes (RN-AUD-02)

Ningún `ReporteImpactoDonante` SHALL exponer el ingreso familiar exacto ni datos personales individuales; solo SHALL incluir `RangoIngresoFamiliar` y datos agregados, salvo que el becario tenga un `ConsentimientoDatosBecario` vigente con `permiteDatosIndividuales == true` y `revocado == false`.

#### Scenario: Reporte a donante sin consentimiento individual

- **GIVEN** un becario financiado por un donante sin `ConsentimientoDatosBecario` vigente
- **WHEN** se genera el `ReporteImpactoDonante`
- **THEN** el becario solo aparece en métricas agregadas y anonimizadas

#### Scenario: Reporte a donante con consentimiento revocado

- **GIVEN** un becario cuyo `ConsentimientoDatosBecario` tiene `revocado == true`
- **WHEN** se genera el `ReporteImpactoDonante`
- **THEN** no se incluye ningún dato individual del becario

### Requirement: Recepción idempotente de eventos de integración (C8)

`MS-AUD` SHALL recibir de forma asíncrona los eventos de dominio publicados por `MS-PLT`, `MS-PRG`, `MS-POS` y `MS-BEC`, y SHALL procesar cada evento como máximo una vez según su `eventId`, sin bloquear las operaciones del microservicio que lo publica.

#### Scenario: Entrega duplicada de un mismo evento

- **GIVEN** un evento de integración con un `eventId` ya procesado por `MS-AUD`
- **WHEN** el mismo evento se recibe nuevamente por un reintento de entrega
- **THEN** no se genera un segundo `RegistroAuditoria` ni se altera ninguna proyección de reportería

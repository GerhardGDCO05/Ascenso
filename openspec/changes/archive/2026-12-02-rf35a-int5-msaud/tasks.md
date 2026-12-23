# Tasks

## 1. Dominio: RegistroAuditoria y cadena SHA-256 (HU-35A)

- [x] 1.1 Crear la enumeración `TipoAccionAuditoria` (`APROBACION`, `RECHAZO`, `OTORGAMIENTO`, `ACTIVACION`, `SUSPENSION`, `REANUDACION`, `REVOCACION`, `RENOVACION`, `CIERRE_OFERTA`) en `Ascenso.Auditoria.Domain/Auditoria/Enums/`, verificando con pruebas que los valores coinciden con el diseño.
- [x] 1.2 Crear el objeto de valor `DatosDecisionAuditada` y la excepción `DecisionAuditadaInvalidaException`, verificando que una decisión sin `UsuarioAutorId`, `RolAutor`, `MotivoJustificado`, entidad afectada o `EventoOrigenId` es rechazada.
- [x] 1.3 Implementar `CalculadoraHashAuditoria` (SHA-256 hexadecimal sobre la representación canónica, génesis de 64 ceros), verificando con pruebas que el hash es determinista y que cambia si se altera cualquier campo o el `HashAnterior`.
- [x] 1.4 Implementar el agregado `RegistroAuditoria : EntidadInmutable` con la fábrica `Registrar(...)`, sin setters públicos, verificando el encadenamiento (`Secuencia` N + 1 y `HashAnterior` igual al hash previo) y la clasificación `CIERRE_OFERTA` (`DEC-03`).

## 2. Aplicación: registro idempotente de decisiones

- [x] 2.1 Definir los puertos `IRegistroAuditoriaRepository` (bloqueo de la cadena, último eslabón, existencia por `EventoOrigenId` y alta) e `IUnitOfWork` (el reloj se inyecta con `TimeProvider` de .NET), verificando que pasan las pruebas de arquitectura.
- [x] 2.2 Implementar `RegistrarDecisionAuditadaCommand` y su handler, verificando con `NSubstitute` el registro del primer eslabón, el encadenamiento con el anterior y que un `EventoOrigenId` repetido no crea un segundo registro.

## 3. Persistencia: PostgreSQL inmutable (esquema `audit`)

- [x] 3.1 Agregar a `Infrastructure` los paquetes `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Relational`, `Npgsql.EntityFrameworkCore.PostgreSQL` y `Microsoft.EntityFrameworkCore.Design`, y a `IntegrationTests` el paquete `Testcontainers.PostgreSql`, regenerando los `packages.lock.json`.
- [x] 3.2 Implementar `AuditoriaDbContext` y la configuración de `registro_auditoria` (esquema `audit`, `snake_case`, enums `varchar`, índices únicos en `secuencia` y `evento_origen_id`), verificando que el modelo compila.
- [x] 3.3 Crear la migración inicial con la función `audit.bloquear_modificacion_registro()` y los triggers `BEFORE UPDATE OR DELETE` y `BEFORE TRUNCATE`, verificando con Testcontainers que un `UPDATE`, `DELETE` o `TRUNCATE` directo es rechazado.
- [x] 3.4 Implementar `RegistroAuditoriaRepository` y `UnitOfWork` con `pg_advisory_xact_lock`, verificando con Testcontainers que diez registros simultáneos obtienen secuencias consecutivas sin bifurcar la cadena y que la fecha se trunca a microsegundos para conservar el hash íntegro.

## 4. Mensajería: contrato `DecisionAuditable` (RabbitMQ)

- [x] 4.1 Definir el contrato `DecisionAuditable` y el sobre `EventoIntegracion<T>` en el espacio de nombres `Ascenso.Contratos.Auditoria`, y documentarlo en `docs/contratos/ms-aud/eventos.md`.
- [x] 4.2 Implementar `DecisionAuditableConsumidor` y su registro en MassTransit (intercambio `Ascenso.Auditoria:DecisionAuditable`, cola `ms-aud.registro-auditoria`, reintentos exponenciales y cola de error sin reintentos para decisiones inválidas), con idempotencia por `eventId` (`EventoOrigenId`), verificando con el arnés de pruebas de MassTransit que un mensaje válido crea el registro, que un mensaje entregado dos veces no crea otro y que un mensaje sin justificación o con tipo de acción desconocido se rechaza.

## 5. Verificación, bitácora y cierre

- [x] 5.1 Ejecutar `dotnet restore --locked-mode`, `dotnet build -c Release --warnaserror`, `dotnet format --verify-no-changes` y `dotnet test -c Release` sobre `Apps/services/ms-aud/Ascenso.Auditoria.sln`, verificando 0 advertencias y el 100 % de las pruebas en verde.
- [x] 5.2 Ejecutar `openspec validate rf35a-int5-msaud --strict` y crear la bitácora `log-2026-12-02-rf35a-int5-msaud.md` con las salidas reales de validación.
- [x] 5.3 Marcar `HU-35A` en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.

## Workflow follow-up

- Archivar con `openspec archive rf35a-int5-msaud` y abrir el Pull Request hacia `develop`.

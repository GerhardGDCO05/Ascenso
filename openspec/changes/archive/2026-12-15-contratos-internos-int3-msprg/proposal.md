# Proposal

## Why

Los microservicios consumidores `MS-BEC` (`ProgramasClient.cs`) y `MS-POS` (`CatalogoAcademicoClient.cs` y `DisponibilidadRankingClient.cs`) ya dependen de contratos REST síncronos internos bajo `/internal/v1/programas/...` y `/internal/v1/universidades/...` especificados en `docs/Explicacion_del_DDD_V7.md` (Sección 6.2) y `openspec/specs/ms-prg/spec_prg.md`. Sin embargo, `MS-PRG` actualmente solo expone `ConvocatoriasInternasController` (`internal/v1/convocatorias`).

Sin estos contratos internos en `MS-PRG`, no es posible:
1. Consultar condiciones estructurales, arancel vigente (`CostoMatriculaReferencia`) y vigencia de convenio para emitir ofertas de beca y evaluar renovaciones desde `MS-BEC`, ni consultar disponibilidad bruta de cupos y presupuesto para el ranking y lista de espera en `MS-POS`.
2. Ejecutar el ciclo completo de reservas presupuestarias internas (`RESERVAR -> CONFIRMAR -> ACTIVAR` o `LIBERAR`) con idempotencia real basada en el encabezado `Idempotency-Key`, TTL de expiración explícito (`ExpiraEn`) y transición `CONFIRMADA -> ACTIVADA` que transfiera monto y cupo de ofertas pendientes hacia becas activas sin producir doble descuento sobre el presupuesto o cupo disponible (`RN-PRG-03`, `C2`).
3. Validar y listar universidades aliadas activas con convenio vigente desde `MS-POS` mediante la superficie interna `/internal/v1/universidades/...`.
4. Proteger las rutas internas mediante políticas PBAC (`programas:*` y `universidades:*`) alineadas con el catálogo de permisos en Keycloak (`deploy/keycloak/ascenso-realm.json`).

## What Changes

Se implementan los contratos REST internos de `MS-PRG` respetando la Arquitectura Hexagonal (`Domain`, `Application`, `Infrastructure`, `Api`), sin modificar `ms-becas` ni `ms-postulaciones` y manteniendo compatibilidad hacia atrás con los endpoints públicos existentes (`api/v1/programas` y `api/v1/universidades`):

- **Controlador interno `ProgramasInternosController` (`internal/v1/programas`):**
  - `GET {programaBecaId:guid}/condiciones?carreraId={guid}&periodoId={guid}` (`[Authorize(Policy = PermisosPrograma.Leer)]`): responde `200 OK` con DTO 1:1 con `ProgramasClient.cs`, `404 Not Found` si no existe el programa/carrera/arancel vigente, o `422 Unprocessable Entity` con `codigo: "CONVENIO_VENCIDO"` si la universidad está inactiva o sin convenio vigente (`RN-PRG-05`).
  - `GET {programaBecaId:guid}/disponibilidad` (`[Authorize(Policy = PermisosPrograma.Leer)]`): responde `200 OK` con DTO 1:1 con `DisponibilidadRankingClient.cs`, exponiendo `presupuestoDisponible` bruto (antes de descontar renovaciones pendientes) y `comprometidoRenovacionesPendientes` por separado para evitar doble descuento en `MS-POS`.
  - `POST {programaBecaId:guid}/reservas` (`[Authorize(Policy = PermisosPrograma.AsignarCupos)]`): exige encabezado `Idempotency-Key`, ejecuta reserva atómica `C2` vía `ExecuteUpdateAsync` en PostgreSQL, crea la `ReservaPresupuestaria` con estado `PENDIENTE` (`Reservada`), `tipoReserva` (`OFERTA_BECA` o `RENOVACION`), `cupos` y `expiraEn`, y devuelve `409 Conflict` (`codigo: "SIN_CUPO_O_PRESUPUESTO"`) ante insuficiencia o conflicto de concurrencia.
  - `POST {programaBecaId:guid}/reservas/{reservaId:guid}/confirmar` (`[Authorize(Policy = PermisosPrograma.AsignarCupos)]`): exige `Idempotency-Key`, transiciona `Reservada -> Confirmada` manteniendo el monto/cupo retenido en ofertas pendientes y registra movimiento inmutable `ConfirmacionReserva`.
  - `POST {programaBecaId:guid}/reservas/{reservaId:guid}/activar` (`[Authorize(Policy = PermisosPrograma.AsignarCupos)]`): exige `Idempotency-Key`, transiciona `Confirmada -> Activada` transfiriendo `PresupuestoReservado -> ComprometidoBecasActivas` y `CuposReservados -> CuposOcupados` sin alterar `PresupuestoDisponible` ni `CuposDisponibles` (cero doble descuento), y registra movimiento inmutable `ActivacionBeca`.
  - `POST {programaBecaId:guid}/reservas/{reservaId:guid}/liberar` (`[Authorize(Policy = PermisosPrograma.AsignarCupos)]`): exige `Idempotency-Key`, transiciona `Reservada` o `Confirmada -> Liberada` restituyendo monto y cupos al disponible y registra movimiento inmutable `LiberacionReserva`.
- **Controlador interno `UniversidadesInternasController` (`internal/v1/universidades`):**
  - `GET activas` (`[Authorize(Policy = PermisosUniversidad.Leer)]`): devuelve las universidades aliadas activas con convenio vigente y sus carreras activas.
  - `GET {universidadAliadaId:guid}/validar` (`[Authorize(Policy = PermisosUniversidad.Leer)]`): devuelve DTO 1:1 con `CatalogoAcademicoClient.cs` (`id`, `nombre`, `estado`, `tieneConvenioVigente`, `carreras`) o `404 Not Found` si no existe.
- **Idempotencia real persistida:** Tabla `programas.idempotencia_operaciones` con índice único sobre `(clave_idempotencia, operacion)` y validación de huella SHA-256 del payload para garantizar reintentos `2xx` seguros sin duplicar movimientos ni mutaciones, rechazando reuso conflictivo con `409 IDEMPOTENCY_KEY_CONFLICTO`.
- **Evolución del modelo y nueva migración EF Core:** Extensión de `EstadoReservaPresupuestaria` (`Activada`), `TipoMovimientoPresupuestario` (`ConfirmacionReserva`, `ActivacionBeca`), nuevo enum `TipoReservaPresupuestaria`, columnas nuevas en `programas_beca` (`comprometido_becas_activas`) y `reservas_presupuestarias` (`tipo_reserva`, `cupos`, `expira_en`), más tabla `idempotencia_operaciones` mediante una nueva migración EF Core.
- **Extensión PBAC y Keycloak:** Extensión de `ProveedorPoliticasPermiso` y `ManejadorResultadoAutorizacionConvocatorias` para `programas:*` y `universidades:*`, e incorporación exclusiva de `universidades:leer` en el catálogo `roles.client["ascenso-permissions"]` de `deploy/keycloak/ascenso-realm.json` (sin agregar usuarios ni secretos).

**Fuera de alcance:**
- No modificar código de `Apps/services/ms-becas/` ni `Apps/services/ms-postulaciones/`.
- No implementar el endpoint `POST /internal/v1/programas/{id}/movimientos-presupuesto` ni el job `ExpirarReservasPendientesJob` (quedan para su propio cambio).
- No alterar los contratos públicos existentes `/api/v1/programas/...` ni `/api/v1/universidades/...`.

## Capabilities

### New Capabilities

Ninguna. Todos los contratos pertenecen a las capacidades ya existentes de `MS-PRG`.

### Modified Capabilities

- `ms-prg/programas`: se agregan los contratos internos de lectura de condiciones (`GET /internal/v1/programas/{programaBecaId}/condiciones`) y disponibilidad (`GET /internal/v1/programas/{programaBecaId}/disponibilidad`), junto con la autorización PBAC `programas:*`.
- `ms-prg/presupuesto`: se agregan los contratos internos de reserva atómica `C2`, confirmación, activación (`CONFIRMADA -> ACTIVADA` sin doble descuento) y liberación por `reservaId` con idempotencia real vía `Idempotency-Key`, además del seguimiento de `ComprometidoBecasActivas`.
- `ms-prg/universidades`: se agregan los contratos internos de consulta de universidades activas (`GET /internal/v1/universidades/activas`) y validación de elegibilidad (`GET /internal/v1/universidades/{universidadAliadaId}/validar`) con autorización PBAC `universidades:leer`.

## Impact

- **Dominio (`Ascenso.Programas.Domain`):** Nuevo enum `TipoReservaPresupuestaria`, nuevo valor `EstadoReservaPresupuestaria.Activada`, nuevos valores en `TipoMovimientoPresupuestario`, extensión de `ReservaPresupuestaria` y `ProgramaBeca` (propiedades con `private set`, métodos expresivos, invariante de no doble descuento), excepción `SinCupoOPresupuestoException` (`409 SIN_CUPO_O_PRESUPUESTO`) y excepciones de idempotencia. Sin dependencias de infraestructura.
- **Aplicación (`Ascenso.Programas.Application`):** DTOs internos 1:1, puertos `IProgramaInternoReader`, `IIdempotenciaOperacionStore`, `IRelojProgramas`, 4 queries/handlers y 4 commands/validators/handlers registrados en `DependencyInjection.cs`.
- **Infraestructura (`Ascenso.Programas.Infrastructure`):** Entidad técnica `RegistroIdempotencia` y su configuración EF Core, actualización de `ProgramaBecaConfiguracion`, `ReservaPresupuestariaConfiguracion`, `MovimientoPresupuestarioConfiguracion`, `ProgramasDbContext`, repositorios/lectores internos con `ExecuteUpdateAsync` atómico `C2` y nueva migración EF Core en el esquema `programas`.
- **API y Seguridad (`Ascenso.Programas.Api` y `deploy/keycloak/ascenso-realm.json`):** `ProgramasInternosController`, `UniversidadesInternasController`, `PermisosPrograma`, `PermisosUniversidad`, extensión de `ProveedorPoliticasPermiso` y `ManejadorResultadoAutorizacionConvocatorias`, y alta de `universidades:leer` en `roles.client["ascenso-permissions"]`.
- **Pruebas (`tests/`):** Pruebas unitarias en `Domain.Tests` y `Application.Tests`, validación en `ArchitectureTests` y pruebas de persistencia, concurrencia `C2`, idempotencia y PBAC en `IntegrationTests`.
- **Microservicios externos:** Cero modificaciones en `ms-becas` y `ms-postulaciones`.

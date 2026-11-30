# Specification: MS-AUD (Microservicio de Auditoría Inmutable, Historial Unificado y Reportería Institucional)

> En la especificación maestra (`docs/Explicacion_del_DDD_V7.md`) este contexto corresponde a **BC-08 (Parcial)** (_Reportería Institucional, Impacto a Donantes y Auditoría Transversal_), de tipo _Supporting_ y crítico para los requisitos no funcionales.

## Context

Registro inmutable y verificable de todas las decisiones que afectan a postulantes y becarios (`RegistroAuditoria`, `RegistroAccesoConsulta`), historial longitudinal del becario (`EventoHistorialBecario`), reportería institucional y financiera mediante proyecciones CQRS de solo lectura (`ReporteConsolidadoInstitucional`, `ReporteFinancieroPrograma`, `IndicadorDireccion`), reportes de impacto anonimizados para donantes (`ReporteImpactoDonante`, `BecaResumenAnonimizadoVista`, `ConsentimientoDatosBecario`) y exportación de paquetes para auditorías externas (`PlantillaExportacionAuditoria`, `ExportacionAuditoriaExterna`). `MS-AUD` no ejecuta decisiones de negocio de otros contextos: las recibe como eventos de integración publicados por `MS-PLT`, `MS-PRG`, `MS-POS` y `MS-BEC`.

## Invariants

- Todo agregado y entidad mutable hereda de `EntidadAuditable` con identificador `UUIDv7` (`Guid.CreateVersion7()`), marcas de tiempo en UTC y token de concurrencia optimista (`Version`).
- Todo registro de auditoría, acceso o histórico hereda de `EntidadInmutable` (_append-only_, sin actualización ni borrado).
- Ninguna entidad ni agregado del dominio expone setters públicos en propiedades mutables; toda modificación de estado ocurre mediante métodos de dominio expresivos.
- `RegistroAuditoria` reside en un esquema `audit` donde el usuario de la aplicación solo posee permisos `INSERT` y `SELECT`, y un trigger bloquea `UPDATE` y `DELETE` (`RN-AUD-01`).
- Cada `RegistroAuditoria` encadena `hashAnterior` y `hashRegistro` (SHA-256) por `secuencia`, de modo que cualquier alteración sea detectable.
- Ninguna proyección de reportería almacena el ingreso familiar exacto ni datos personales individuales sin consentimiento vigente (`RN-AUD-02`).
- Los montos monetarios se expresan en `Decimal(18,2)` en `USD` y las marcas de tiempo en `DateTimeOffset` UTC.

## Scenarios

<!-- Los escenarios GIVEN/WHEN/THEN detallados se incorporan al archivar cada cambio por requerimiento funcional -->

## Behaviors / Business Rules

### 1. Trazabilidad Inmutable y Auditoría de Decisiones (RF-35, RN-AUD-01)

- Toda decisión que afecte a un postulante o becario (aprobación, rechazo, suspensión, revocación, renovación) se registra en `RegistroAuditoria` con `usuarioAutorId`, `rolAutor`, `fechaHoraExacta`, `estadoAnterior`, `estadoNuevo` y `motivoJustificado`.
- Una decisión que cambie el estado de una postulación o beca sin `motivoJustificado` es rechazada en origen (`400 JUSTIFICACION_REQUERIDA`).
- La integridad de la cadena se verifica recalculando `hashRegistro` a partir del contenido del registro y del `hashAnterior`; una discrepancia identifica la `secuencia` comprometida.
- Las operaciones críticas confirmadas con OTP quedan marcadas con `operacionCriticaConOTP = true`.

### 2. Historial Completo del Becario (RF-18, RF-28)

- `EventoHistorialBecario` reconstruye la línea de tiempo de otorgamiento, desembolsos, reportes académicos, renovaciones, suspensiones y pausas.
- Las múltiples filas de `Beca` de una misma cadena de renovaciones se agrupan longitudinalmente por `cadenaBecaId`.
- Toda consulta del historial genera un `RegistroAccesoConsulta` con el usuario, rol, IP y filtros aplicados.

### 3. Reportería Institucional y Financiera CQRS (RF-23, RF-34, RF-40)

- `ReporteConsolidadoInstitucional` presenta total de postulantes, becarios activos y presupuesto gestionado y desembolsado, con filtros por periodo, universidad y carrera.
- `ReporteFinancieroPrograma` e `IndicadorDireccion` se alimentan de eventos y se consultan desde el esquema de lectura de `MS-AUD`, sin afectar el rendimiento transaccional de los demás microservicios.
- Las consultas de listados soportan paginación estricta.

### 4. Reporte de Impacto Anonimizado para Donantes (RF-33, RN-AUD-02)

- `ReporteImpactoDonante` expone número de becarios financiados, perfil general anonimizado, ejecución presupuestaria y resultados académicos agregados.
- Los becarios se representan mediante `seudonimoBecario` y `RangoIngresoFamiliar`; el ingreso exacto nunca sale de `MS-POS`.
- Un becario solo se presenta de forma individual si tiene un `ConsentimientoDatosBecario` con `permiteDatosIndividuales == true` y `revocado == false`.

### 5. Exportación para Auditorías Externas (RF-36)

- `PlantillaExportacionAuditoria` define filtros reutilizables por periodo, programa, donante y universidad.
- `ExportacionAuditoriaExterna` exige que el solicitante haya completado el segundo factor (`RN-PLT-01`), registra el hash SHA-256 del paquete generado y la sumatoria de desembolsos verificada.

### 6. Integraciones de Negocio (C8, DEC-03, DEC-08)

- `MS-AUD` consume por RabbitMQ (MassTransit) los eventos envueltos en `EventoIntegracion<T>` (`eventId`, `occurredAt`, `correlationId`, `producer`, `aggregateId`, `aggregateVersion`), aplicando _Idempotent Inbox_ por `eventId`.
- Las becas cerradas con `tipoCierre ∈ {OFERTA_RECHAZADA, OFERTA_EXPIRADA, OFERTA_ANULADA}` se clasifican como ofertas declinadas o expiradas y no como revocaciones disciplinarias (`DEC-03`).
- `MS-AUD` no modifica la base de datos de ningún otro microservicio; las consultas síncronas necesarias se realizan por endpoints internos `/internal/v1/...`.

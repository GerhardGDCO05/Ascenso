## Why

`MS-BEC` es el microservicio Core de `BC-05`, `BC-06` (parcial) y `BC-07`. Este cambio comenzó para crear su fundación técnica y la primera rebanada vertical de otorgamiento. El plan activo conserva la continuidad de desembolsos, seguimiento académico y renovación y debe mantenerse alineado con DEC-08 del DDD: los catálogos y las mutaciones entre servicios se consultan por REST interno, mientras los eventos informan a auditoría y comunicaciones.

## What Changes

- Crear la solución .NET `Ascenso.Becas` con arquitectura hexagonal estricta: `Domain`, `Application`, `Infrastructure` y `API`, más proyectos de pruebas.
- Implementar el *shared kernel* de dominio: `EntidadAuditable`, `EntidadInmutable`, identificadores `UUIDv7`, objetos de valor, excepciones y puertos de repositorio.
- Modelar el primer corte del agregado `Beca`: `Beca`, `OfertaBeca`, `CompromisoBecario` e `HistorialEstadoBeca`, con la máquina de estados de la Tabla 3.2 y las invariantes `RN-BEC-01` y `RN-BEC-02`.
- Implementar los casos de uso de otorgamiento: emitir oferta, aceptar, rechazar, anular, expirar a los 15 días y consultar becas activas.
- Exponer la API pública protegida por Keycloak y los endpoints internos `/internal/v1/...` con *Service Tokens* e `Idempotency-Key`.
- Integrar llamadas síncronas *fail-closed* hacia `MS-POS` (postulación adjudicable y otorgamiento) y `MS-PRG` (condiciones oficiales, reserva y transiciones de cupo/presupuesto), y publicar eventos informativos hacia `MS-AUD` y `MS-PLT` mediante MassTransit + RabbitMQ con Outbox local.
- Consultar por REST la configuración vigente de programa, costo de matrícula y convenio al emitir; tomar fotografías inmutables en la oferta y la beca sin tablas espejo ni consumidores de catálogos de `MS-PRG`.
- Persistir en PostgreSQL `ascenso_becas` con migraciones EF Core, concurrencia optimista, bloqueo pesimista por fila e índices únicos parciales de no doble beneficio.
- Configurar Hangfire (`critical`) para `ExpirarOfertaBecaJob`, observabilidad, health checks y un entorno local con Docker Compose.
- Incorporar pruebas unitarias de dominio, pruebas de integración con Testcontainers y pipeline de CI.
- Preparar el adaptador de Google Cloud Storage para el bucket Firebase existente, con soporte explícito del emulador Firebase Storage para desarrollo local. `Local` sigue siendo el proveedor predeterminado y CI no se conecta a proyectos Firebase reales; las credenciales cloud serán externas al repositorio.

**Continuidad dentro de este cambio:** las secciones 15–22 de `tasks.md` documentan el plan completo de `MS-BEC`. La sección 16 incorpora `CalendarioDesembolso`, `Desembolso`, `DatosPagoBecario` e `IncidenciaDesembolso` con sus casos de uso y contratos. Los criterios que exigen aceptación de equipos propietarios de otros microservicios permanecen pendientes hasta esa validación.

**Fuera de la sección 16:** `SuspensionDesembolso`, revocación definitiva, `ReporteAcademico`, `EvaluacionPermanencia`, `SolicitudRenovacion`, `PausaAplazamiento`, reportería y despliegue productivo se tratan en las secciones posteriores del mismo plan.

## Capabilities

### New Capabilities

- `ms-beca/fundacion-servicio`: arranque del microservicio con arquitectura hexagonal, persistencia PostgreSQL, seguridad Keycloak, publicación Outbox hacia auditoría/comunicaciones, trabajos Hangfire, observabilidad, entorno local y CI.
- `ms-beca/otorgamiento-beca`: ciclo de otorgamiento de la beca (emisión, aceptación, rechazo, anulación y expiración de `OfertaBeca`), compuerta de `CompromisoBecario`, consulta de becas activas y eventos de integración asociados.
- `ms-beca/desembolsos-pagos`: programación, ejecución y confirmación de pagos, incidencias, reintentos, datos de pago protegidos y suspensión de desembolsos según las etapas del plan.

### Modified Capabilities

- Ninguna. La especificación maestra `docs/Explicacion_del_DDD_V7.md` se mantiene como fuente de verdad del dominio.

## Impact

- **Código de MS-BEC:** solución `Ascenso.Becas.sln` en `Apps/services/ms-becas/` y proyectos de pruebas en `Apps/services/ms-becas/tests/`; el cambio activo incorpora las etapas posteriores sobre esa implementación.
- **Base de datos:** base `ascenso_becas` con esquema `becas`, tablas de MassTransit Outbox y Hangfire; las tablas espejo de catálogos se retiran por DEC-08 mediante una migración nueva.
- **Infraestructura:** RabbitMQ (exchanges de publicación saliente de `MS-BEC` hacia `MS-AUD` y `MS-PLT`), PostgreSQL, Keycloak (cliente `ms-bec`, roles y *service accounts*) y almacenamiento local predeterminado para desarrollo/CI. El adaptador de Google Cloud Storage admite el emulador Firebase Storage como opción local explícita; no se conecta ni aprovisiona un bucket real. El acceso cloud requiere Blaze y una identidad externa autorizada.
- **Integraciones salientes:** `GET /internal/v1/postulaciones/{id}/adjudicable` y `POST /internal/v1/postulaciones/{id}/otorgar` (`MS-POS`); `GET /internal/v1/programas/{id}/condiciones` y rutas de reserva, activación, liberación y movimientos (`MS-PRG`); `POST /internal/v1/otp/consumir` (`MS-PLT`). Los contratos reales de otros equipos siguen pendientes de validación.
- **Integraciones entrantes:** `MS-POS` consulta `GET /internal/v1/becas/activas`. Los eventos `OfertaBecaEmitida`, `OfertaBecaRechazada`, `OfertaBecaExpirada`, `OfertaBecaAnulada`, `BecaActivada` y los de compromiso se destinan a `MS-AUD`/`MS-PLT` para auditoría y comunicaciones; las mutaciones de `MS-POS` y `MS-PRG` se hacen por REST.
- **Eventos consumidos de catálogos:** ninguno. `MS-BEC` no replica por mensajería programa, arancel ni convenio.
- **Contrato de identidad:** Keycloak emite los JWT con los claims `roles`, `postulante_id`, `programa_ids` y los de segundo factor (`acr`/`amr`); `MS-PLT` es dueño del RBAC de dominio y coordina sus asignaciones con el responsable del realm.
- **Operación:** workers de Hangfire para expiración de ofertas y jobs de reconciliación de Outbox; trazas, métricas y logs correlacionados por `correlationId`.

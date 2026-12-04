# Design

## Context

Ver `proposal.md` para la motivación. El estado actual del repositorio es:

- `MS-POS` ya cuenta con `Postulante` (`EstadoPerfil`: `Incompleto` / `Completo`), `IConvocatoriasClient` + `ConvocatoriasClient` (con `ServiceTokenProvider` y `TokenServicioDelegatingHandler`), `ConvocatoriasController` (`GET /api/v1/convocatorias/abiertas` y `GET /api/v1/convocatorias/{id}`), y `PostulacionesDbContext` (esquema `postulaciones`).
- `MS-BEC` ya expone `GET /internal/v1/becas/activas?postulanteId={guid}&periodoId={guid}` (`InternalBecasController`, protegido con *Service Account Token*), devolviendo `IReadOnlyList<BecaActivaDto>` con `becaId`, `programaBecaId`, `periodoAcademicoId`, `estado`, `modalidadCobertura`, `porcentajeCobertura`, `montoFijoPeriodo`, `moneda` y `permiteAcumulacion`.
- `MS-PRG` ya expone `GET /api/v1/programas/{programaId}` (`ProgramasController`), devolviendo `ProgramaBecaDetalleDto` con `politicaCobertura.modalidad` (`TOTAL`, `PARCIAL`, `MONTO_FIJO`) y `permiteAcumulacion`.
- Aún no existen `BorradorPostulacion` ni `Postulacion` en `Ascenso.Postulaciones.Domain`.

## Goals / Non-Goals

**Goals:**

- Filtrar síncronamente con `TimeProvider` en `ConsultarConvocatoriasAbiertasQueryHandler` que solo se devuelvan convocatorias con `fechaApertura <= ahora <= fechaCierre`.
- Modelar el agregado raíz `BorradorPostulacion` (`DEC-01`) con `EstadoBorrador` (`EN_PROGRESO`, `ENVIADO`, `DESCARTADO`) y restricción única compuesta `(postulante_id, convocatoria_id)` en PostgreSQL.
- Implementar `POST /api/v1/borradores-postulacion` (creación `201` o retomado idempotente `200`) validando: perfil `COMPLETO`, vigencia síncrona de convocatoria, no doble beneficio (`DEC-05`) y unicidad concurrente.
- Implementar `GET /api/v1/borradores-postulacion/mios` y `GET /api/v1/borradores-postulacion/{borradorId}` aislados al postulante autenticado.
- Consumir `MS-BEC` (`IBecasActivasClient`) y `MS-PRG` (`IProgramasClient`) de forma *fail-closed* (`503 DEPENDENCIA_NO_DISPONIBLE`), con soporte opcional de *Service Account Token* para `MS-BEC`.

**Non-Goals:**

- Agregar Hangfire, workers o purga automática de borradores abandonados.
- Crear la entidad `Postulacion` oficial ni implementar carga de documentos (`HU 3.2/3.3`) o envío formal (`RECIBIDA`).
- Modificar `MS-PRG`, `MS-BEC` o módulos del Integrante 2 en `MS-POS`.

## Decisions

### 1. Agregado `BorradorPostulacion` y servicio de dominio `ValidadorNoDobleBeneficio`

En `Ascenso.Postulaciones.Domain/Borradores/`:
- `BorradorPostulacion : AggregateRoot` con propiedades de solo lectura/private set: `PostulanteId`, `ConvocatoriaId`, `ProgramaBecaId`, `PeriodoAcademicoId`, `EstadoBorrador Estado`. Nace siempre en `EstadoBorrador.EnProgreso` mediante `BorradorPostulacion.Crear(...)`. Expone métodos `EstaEnProgreso()` y `FueEnviado()`.
- `EstadoBorrador` (enum): `EnProgreso` (`EN_PROGRESO`), `Enviado` (`ENVIADO`), `Descartado` (`DESCARTADO`).
- `ModalidadCobertura` (enum): `Total` (`TOTAL`), `Parcial` (`PARCIAL`), `MontoFijo` (`MONTO_FIJO`).
- `ValidadorNoDobleBeneficio` (servicio de dominio puro): recibe `ProgramaBecaPolitica` destino y `IReadOnlyList<BecaActivaInformacion>` (solo considera aquellas con `estado == "ACTIVA"`):
  1. Si existe alguna beca activa con `ModalidadCobertura == ModalidadCobertura.Total` y `programaDestino.ModalidadCobertura == ModalidadCobertura.Total` → lanza `DobleBeneficioException` indicando conflicto de beca de cobertura total.
  2. Si existe alguna beca activa con `PeriodoAcademicoId == periodoAcademicoId` y `!(beca.PermiteAcumulacion && programaDestino.PermiteAcumulacion)` → lanza `DobleBeneficioException` indicando que no se permite acumulación en el periodo académico.
- Excepciones de dominio:
  - `PerfilIncompletoException` (`422 PERFIL_INCOMPLETO`)
  - `ConvocatoriaCerradaException` (`422 CONVOCATORIA_CERRADA`)
  - `DobleBeneficioException` (`422 DOBLE_BENEFICIO`)
  - `PostulacionDuplicadaException` (`409 POSTULACION_DUPLICADA`)
  - `BorradorNoEncontradoException` (`404 BORRADOR_NO_ENCONTRADO`)

### 2. Puertos de integración hacia `MS-PRG` y `MS-BEC`

- `IProgramasClient` en `Domain/Interfaces/`: `Task<ProgramaBecaPolitica?> ObtenerPoliticaPorIdAsync(Guid programaBecaId, CancellationToken cancellationToken = default)` → `ProgramasClient` consume `GET api/v1/programas/{programaBecaId:D}` usando `ServiciosExternos:Programas:UrlBase` (mismo patrón *fail-closed* que `CatalogoAcademicoClient`). Si `MS-PRG` devuelve `404` o error, en el caso de uso de borrador se falla cerrado con `503 DEPENDENCIA_NO_DISPONIBLE`.
- `IBecasActivasClient` en `Domain/Interfaces/`: `Task<IReadOnlyList<BecaActivaInformacion>> ConsultarActivasAsync(Guid postulanteId, Guid periodoAcademicoId, CancellationToken cancellationToken = default)` → `BecasActivasClient` consume `GET internal/v1/becas/activas?postulanteId={postulanteId:D}&periodoId={periodoAcademicoId:D}` usando `ServiciosExternos:Becas:UrlBase` y opcionalmente `TokenServicioDelegatingHandler` cuando `ServiciosExternos:Becas:UsaServiceToken == true`. Política estrictamente *fail-closed* (`503 DEPENDENCIA_NO_DISPONIBLE`).

### 3. Concurrencia e idempotencia al iniciar/retomar `BorradorPostulacion`

Tabla `postulaciones.borradores_postulacion`:
- `id uuid PK`, `postulante_id uuid NOT NULL FK -> postulaciones.postulantes(id)`, `convocatoria_id uuid NOT NULL`, `programa_beca_id uuid NOT NULL`, `periodo_academico_id uuid NOT NULL`, `estado varchar(20) NOT NULL CHECK (estado IN ('EN_PROGRESO','ENVIADO','DESCARTADO'))`, campos de auditoría y `version` (`IsConcurrencyToken`).
- Índice único compuesto: `ux_borradores_postulacion_postulante_convocatoria` sobre `(postulante_id, convocatoria_id)`.
- En `TraductorExcepcionesPersistencia`: violación de `ux_borradores_postulacion_postulante_convocatoria` se traduce a `ExcepcionConflictoConcurrencia` con `CodigoRestriccionUnicidad`.
- En `IniciarORetomarBorradorCommandHandler`:
  - Valida perfil `COMPLETO`, convocatoria `PUBLICADA` y dentro de ventana (`EstaAbiertaEn(ahora)`).
  - Si ya existe borrador para `(postulante.Id, convocatoriaId)`:
    - Si `FueEnviado()` → lanza `PostulacionDuplicadaException` (`409 POSTULACION_DUPLICADA`).
    - Si `EstaEnProgreso()` → valida `DEC-05` y devuelve `(dto, EsNuevo: false)` → `200 OK`.
  - Si no existe: valida `DEC-05`, crea `BorradorPostulacion` y guarda. Si `GuardarCambiosAsync` lanza `ExcepcionConflictoConcurrencia` (carrera concurrente de doble clic), consulta el borrador persistido en BD: si está `EN_PROGRESO` lo retorna con `EsNuevo: false` (`200 OK`), si está `ENVIADO` lanza `PostulacionDuplicadaException` (`409`).

### 4. API pública y pruebas de integración

`BorradoresPostulacionController` en `Api/Controllers/v1/` (`[ApiController]`, `[Authorize]`, `[Route("api/v1/borradores-postulacion")]`):
- `POST /api/v1/borradores-postulacion` (`{ convocatoriaId }`) → `201 Created` (nuevo, con `Location` hacia `GET /{borradorId}`) o `200 OK` (retomado), `400`, `401`, `404`, `409`, `422`, `503`.
- `GET /api/v1/borradores-postulacion/mios` → `200 OK` (`IReadOnlyList<BorradorPostulacionResumenDto>`), `401`.
- `GET /api/v1/borradores-postulacion/{borradorId:guid}` → `200 OK` (`BorradorPostulacionDto`), `400`, `401`, `404`.

Todas las fábricas de prueba (`PostulacionesWebApplicationFactory`, `EnsambladoApiTests`, `SwaggerApiTests` y `Controllers/`/`Seguridad/` que crean su propia fábrica) registrarán los 3 nuevos puertos (`IBorradorPostulacionRepository`, `IProgramasClient`, `IBecasActivasClient`) para garantizar validación estricta de DI en CI. `BorradoresPostulacionControllerTests` reutilizará `PostulacionesWebApplicationFactory`.

## Risks / Trade-offs

- **Filtro por `periodoId` en `MS-BEC`:** `GET /internal/v1/becas/activas` en `MS-BEC` actualmente requiere `periodoId` y consulta solo ese periodo. Mitigación: `ValidadorNoDobleBeneficio` ya evalúa cualquier beca `TOTAL` activa recibida sin asumir que todas son del mismo periodo; si `MS-BEC` amplía su consulta para incluir becas `TOTAL` de otros periodos, `MS-POS` las bloqueará sin cambios adicionales.
- **Tres llamadas HTTP síncronas al iniciar borrador (`MS-PRG` convocatoria, `MS-PRG` programa, `MS-BEC` becas):** Mitigación: timeouts cortos (3s), política *fail-closed* y solo ocurren en `POST /api/v1/borradores-postulacion` (las consultas `GET /mios` y `GET /{id}` son 100% locales en PostgreSQL).

# Proposal

## Why

Con la HU 2.1 (`rf2-1-int1-mspos`), `MS-POS` ya consulta el catálogo de convocatorias desde `MS-PRG`, pero los postulantes aún no pueden iniciar ni retomar un borrador de postulación validando los prerrequisitos de negocio. Para habilitar el flujo previo a la carga de documentos (`HU 3.2/3.3`) respetando los 7 estados oficiales de `Postulacion` (`DEC-01`) y las reglas de elegibilidad temporal y no doble beneficio (`RF-02`, `DEC-05`), se necesita modelar `BorradorPostulacion` en `MS-POS` junto con sus validaciones síncronas contra `MS-PRG` y `MS-BEC`.

## What Changes

- **Validación síncrona de ventana en catálogo de convocatorias abiertas:** `ConsultarConvocatoriasAbiertasQueryHandler` filtra en tiempo real con `TimeProvider` que cada convocatoria devuelta por `MS-PRG` cumpla `fechaApertura <= ahora <= fechaCierre` (23:59:59 UTC-4), sin jobs ni Hangfire.
- **Nuevo agregado `BorradorPostulacion` (`DEC-01`):** entidad raíz en `Ascenso.Postulaciones.Domain` con `EstadoBorrador` (`EN_PROGRESO`, `ENVIADO`, `DESCARTADO`), asociada a `postulanteId`, `convocatoriaId`, `programaBecaId` y `periodoAcademicoId`, sin crear todavía `Postulacion` ni violar sus 7 estados del PRD.
- **Validaciones bloqueantes al iniciar o retomar un borrador (`POST /api/v1/borradores-postulacion`):**
  - **Perfil completo:** exige que el postulante autenticado exista y tenga `EstadoPerfil == COMPLETO`; si no, rechaza con `422 PERFIL_INCOMPLETO` indicando la sección pendiente por completar.
  - **Vigencia de convocatoria en tiempo real:** consulta `IConvocatoriasClient.ObtenerPorIdAsync` en `MS-PRG`; oculta `BORRADOR`/`CANCELADA` o inexistente con `404 CONVOCATORIA_NO_ENCONTRADA` y rechaza con `422 CONVOCATORIA_CERRADA` si está fuera de ventana o `CERRADA`.
  - **No doble beneficio (`DEC-05`):** consulta `IProgramasClient` (`GET /api/v1/programas/{programaId}` en `MS-PRG`) para modalidad de cobertura y `permiteAcumulacion`, y `IBecasActivasClient` (`GET /internal/v1/becas/activas?postulanteId=&periodoId=` en `MS-BEC`, *fail-closed* con soporte opcional de Service Account Token) para validar prohibición de dos becas `TOTAL` activas y de dos becas activas en el mismo periodo sin acumulación mutua (`422 DOBLE_BENEFICIO`).
  - **Unicidad y concurrencia:** índice único compuesto `(postulante_id, convocatoria_id)` en PostgreSQL (`ux_borradores_postulacion_postulante_convocatoria`). Si ya existe un borrador `EN_PROGRESO`, lo retoma (`200 OK`); si ya fue enviado (`ENVIADO`), bloquea con `409 POSTULACION_DUPLICADA`.
- **Consultas de borradores propios:** `GET /api/v1/borradores-postulacion/mios` y `GET /api/v1/borradores-postulacion/{borradorId}` aisladas al postulante autenticado.

**Fuera de alcance:** Hangfire, jobs en segundo plano, expiración/purga automática de borradores, carga de documentos de soporte (`HU 3.2/3.3`), envío formal de `Postulacion` (`RECIBIDA`), cambios en `MS-PRG` o `MS-BEC`, y modificaciones a módulos del Integrante 2.

## Capabilities

### New Capabilities

- `ms-pos/borradores-postulacion`: creación idempotente, retomado y consulta de `BorradorPostulacion` en `MS-POS` validando perfil completo, ventana de postulación vigente, unicidad por `(postulanteId, convocatoriaId)` y regla de no doble beneficio (`DEC-05`) contra `MS-PRG` y `MS-BEC`.

### Modified Capabilities

- `ms-pos/convocatorias`: refuerzo de la consulta `GET /api/v1/convocatorias/abiertas` para verificar de forma síncrona con el reloj del servidor que solo se devuelvan convocatorias dentro de su ventana vigente (`fechaApertura <= ahora <= fechaCierre`).

## Impact

- **Dominio (`Ascenso.Postulaciones.Domain`):** nuevo módulo `Borradores` (`BorradorPostulacion`, `ValidadorNoDobleBeneficio`), enums `EstadoBorrador` y `ModalidadCobertura`, excepciones (`PerfilIncompletoException`, `ConvocatoriaCerradaException`, `DobleBeneficioException`, `PostulacionDuplicadaException`, `BorradorNoEncontradoException`), puertos (`IBorradorPostulacionRepository`, `IProgramasClient`, `IBecasActivasClient`) y contratos inmutables.
- **Aplicación (`Ascenso.Postulaciones.Application`):** nuevo módulo `Borradores` (`IniciarORetomarBorradorCommand`, `ListarMisBorradoresQuery`, `ObtenerMiBorradorQuery`, validadores, DTOs y mapeadores) y ajuste de `ConsultarConvocatoriasAbiertasQueryHandler` para inyectar `TimeProvider`.
- **Infraestructura (`Ascenso.Postulaciones.Infrastructure`):** tabla `postulaciones.borradores_postulacion` con índice único compuesto `(postulante_id, convocatoria_id)`, configuración EF Core, migración, `BorradorPostulacionRepository`, adaptadores HTTP *fail-closed* `ProgramasClient` y `BecasActivasClient`, extensión de `ServiciosExternosOptions` (`Becas`) y registro en `DependencyInjection.cs`.
- **API (`Ascenso.Postulaciones.Api`):** nuevo `BorradoresPostulacionController` en `Controllers/v1/`, configuración `ServiciosExternos:Becas` en `appsettings.json` (sin secretos) y documentación Swagger.
- **Pruebas:** pruebas unitarias de dominio y aplicación, pruebas de persistencia PostgreSQL (índice único y concurrencia), pruebas de adaptadores HTTP, pruebas de controlador reutilizando `PostulacionesWebApplicationFactory` y pruebas de Swagger/arquitectura.

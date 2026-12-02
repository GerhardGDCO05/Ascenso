# Bitácora de archivo: rf2-2-int1-mspos

**Fecha:** 2026-12-02  
**Microservicio:** MS-POS  
**Change:** `rf2-2-int1-mspos`

## Resultado

Se implementó en `MS-POS` la Historia 2.2 (`RF-02`): visualización de convocatorias vigentes (filtrado síncrono con `TimeProvider` en `ConsultarConvocatoriasAbiertasQueryHandler`) e inicio/retomado idempotente de borradores de postulación (`BorradorPostulacion`).

- **Dominio**: enums `EstadoBorrador` y `ModalidadCobertura`, excepciones `PerfilIncompletoException` (`422`), `ConvocatoriaCerradaException` (`422`), `DobleBeneficioException` (`422`), `PostulacionDuplicadaException` (`409`) y `BorradorNoEncontradoException` (`404`), agregado `BorradorPostulacion`, servicio de dominio `ValidadorNoDobleBeneficio` (`DEC-05`), contratos inmutables y puertos `IBorradorPostulacionRepository`, `IProgramasClient` e `IBecasActivasClient`.
- **Aplicación**: `IniciarORetomarBorradorCommand` + handler/validador, `ListarMisBorradoresQuery` + handler, `ObtenerMiBorradorQuery` + handler/validador, DTOs y mapeador.
- **Infraestructura**: tabla `postulaciones.borradores_postulacion` con índice único compuesto `ux_borradores_postulacion_postulante_convocatoria`, repositorio `BorradorPostulacionRepository`, migración EF Core `20261202231437_BorradoresPostulacion` y adaptadores HTTP *fail-closed* `ProgramasClient` (`MS-PRG`) y `BecasActivasClient` (`MS-BEC`, con soporte opcional de Service Account Token). Sin Hangfire ni jobs en segundo plano.
- **API y OpenAPI**: `BorradoresPostulacionController` (`POST /api/v1/borradores-postulacion`, `GET /api/v1/borradores-postulacion/mios`, `GET /api/v1/borradores-postulacion/{borradorId:guid}`), sección `ServiciosExternos:Becas` en `appsettings.json`, y refuerzo de determinismo de reloj y fábrica compartida en pruebas del Integrante 1.

Las specs delta se sincronizaron en `openspec/specs/ms-pos/borradores-postulacion/spec.md` y `openspec/specs/ms-pos/convocatorias/spec.md`.

## Verificación

- `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --configuration Release --warnaserror`: correcto, 0 errores y 0 advertencias.
- `dotnet test Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --configuration Release --no-build` (`ASPNETCORE_ENVIRONMENT=Development`): 1,811 pruebas correctas (`Domain.Tests`: 697, `Application.Tests`: 528, `ArchitectureTests`: 11, `IntegrationTests`: 575).
- `openspec validate rf2-2-int1-mspos --strict`: válido.

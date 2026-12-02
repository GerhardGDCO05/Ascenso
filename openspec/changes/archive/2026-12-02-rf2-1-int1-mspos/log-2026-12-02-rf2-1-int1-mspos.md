# Bitácora de archivo: rf2-1-int1-mspos

**Fecha:** 2026-12-02  
**Microservicio:** MS-POS  
**Change:** `rf2-1-int1-mspos`

## Resultado

Se implementó en `MS-POS` el lado consumidor del contrato interno de convocatorias de `MS-PRG` para la HU 2.1 (`RF-02`): puerto `IConvocatoriasClient`, contratos inmutables de dominio, adaptador HTTP *fail-closed* `ConvocatoriasClient`, autenticación máquina-a-máquina opcional mediante *Service Account Token* (`ServiceTokenOptions`, `ServiceTokenProvider`, `TokenServicioDelegatingHandler`), consultas CQRS-Lite (`ConsultarConvocatoriasAbiertasQuery` y `ObtenerConvocatoriaPublicaQuery`) y controlador público `ConvocatoriasController` (`GET /api/v1/convocatorias/abiertas` y `GET /api/v1/convocatorias/{convocatoriaId}`), ocultando estados `BORRADOR` y `CANCELADA` con `404 CONVOCATORIA_NO_ENCONTRADA`.

La spec delta se sincronizó en `openspec/specs/ms-pos/convocatorias/spec.md`.

## Verificación

- `dotnet build Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln`: correcto, 0 errores y 0 advertencias.
- `dotnet test Apps\services\ms-postulaciones\Ascenso.Postulaciones.sln --no-build`: 896 pruebas correctas (`Domain.Tests`: 328, `Application.Tests`: 283, `ArchitectureTests`: 11, `IntegrationTests`: 274).
- `openspec validate rf2-1-int1-mspos --strict`: válido.

# Tasks

> Convenciones para todas las tareas: rutas relativas a `Apps/services/ms-postulaciones/`; namespaces *file-scoped*; nombres de dominio en español; sin setters públicos; todo método asíncrono recibe y propaga `CancellationToken`; `TreatWarningsAsErrors` activo; **sin Hangfire**; pruebas alineadas al estándar de testing (una regla por prueba, `Metodo_Escenario_ResultadoEsperado`, `Fake` en memoria en `Application`, relojes fijos `FakeTimeProvider` / `RelojFijo`, y actualización obligatoria de **todas** las fábricas de pruebas de integración según `.agents/rules/ms-postulaciones-verificacion-y-ci.md`).

## 1. Dominio: agregado `Postulacion`, `DocumentoPostulacion` congelado, evento y puertos

- [x] 1.1 Crear enums `EstadoPostulacion.cs` (`Recibida`) y `EstadoDocumentoPostulacion.cs` (`Congelado`, `Verificado`, `Rechazado`) en `Ascenso.Postulaciones.Domain/Enums/`.
- [x] 1.2 Crear excepciones `DocumentosObligatoriosIncompletosException.cs` (`422 DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS`), `PostulacionDuplicadaException.cs` (`409 POSTULACION_DUPLICADA`) y `PostulacionNoEncontradaException.cs` (`404 POSTULACION_NO_ENCONTRADA`) en `Ascenso.Postulaciones.Domain/Excepciones/`.
- [x] 1.3 Crear evento `PostulacionRecibidaEvento.cs`, entidad hija `DocumentoPostulacion.cs` (inmutable/congelada) y agregado raíz `Postulacion.cs` (`CrearDesdeBorrador(...)` con generación de `CodigoPostulacion`, `Estado = Recibida`, congelamiento de documentos y emisión de `PostulacionRecibidaEvento`) en `Ascenso.Postulaciones.Domain/Postulaciones/`.
- [x] 1.4 Crear puertos `IPostulacionRepository.cs` e `IPublicadorEventosPostulacion.cs` en `Ascenso.Postulaciones.Domain/Interfaces/`.
- [x] 1.5 Crear pruebas unitarias atómicas en `tests/Ascenso.Postulaciones.Domain.Tests/Postulaciones/PostulacionTests.cs` y verificar `Domain.Tests` y `ArchitectureTests` en `Release --warnaserror`.

## 2. Aplicación: resumen previo, envío atómico, trazabilidad y consulta de postulaciones

- [x] 2.1 Crear DTOs y mapeadores en `Ascenso.Postulaciones.Application/Postulaciones/DTOs/` (`PostulacionDto`, `PostulacionResumenDto`, `DocumentoPostulacionDto`, `ResumenPrevioEnvioBorradorDto`, `DocumentoFaltanteObligatorioDto`, `PostulacionMapeador`).
- [x] 2.2 Crear `ObtenerResumenPrevioEnvioQuery`, validador y handler en `Ascenso.Postulaciones.Application/Borradores/Consultas/ObtenerResumenPrevioEnvio/`.
- [x] 2.3 Crear `EnviarPostulacionCommand`, validador y handler en `Ascenso.Postulaciones.Application/Postulaciones/Comandos/EnviarPostulacion/` (revalida perfil `Completo`, convocatoria `Publicada` y `<= 23:59:59 UTC-4`, no doble beneficio, completitud de obligatorios, unicidad; cierra borrador y crea `Postulacion` en una transacción; registra auditoría y publica `PostulacionRecibidaEvento` tras el commit).
- [x] 2.4 Crear consultas `ListarMisPostulacionesQuery` y `ObtenerMiPostulacionQuery` + validadores + handlers en `Ascenso.Postulaciones.Application/Postulaciones/Consultas/`, registrar los 4 handlers en `Application/DependencyInjection.cs` y actualizar `InyeccionDependenciasTests.cs`.
- [x] 2.5 Crear pruebas unitarias atómicas en `tests/Ascenso.Postulaciones.Application.Tests/Postulaciones/EnvioPostulacionTests.cs` (con `FakePostulacionRepository`, `FakeBorradorPostulacionRepository` y reloj fijo) cubriendo resumen previo, envío exitoso, faltantes obligatorios `422`, opcionales omitidos, cierre `23:59:59 UTC-4` vs `00:00:00`, perfil incompleto `422`, doble beneficio `409`, borrador ya enviado `409`, duplicidad `409`, auditoría, evento `PostulacionRecibida` y aislamiento por propietario; verificar `Application.Tests`.

## 3. Infraestructura: persistencia PostgreSQL, migración y publicador de eventos

- [x] 3.1 Crear `PostulacionConfiguracion.cs` (tabla `postulaciones.postulaciones`, índice único `ux_postulaciones_postulante_convocatoria` y `ux_postulaciones_codigo`) y `DocumentoPostulacionConfiguracion.cs` (tabla `postulaciones.documentos_postulacion`, FK a `postulaciones`, índice único `(postulacion_id, documento_requerido_id)`), actualizar `PostulacionesDbContext.cs` y `TraductorExcepcionesPersistencia.cs` (duplicidad `409 POSTULACION_DUPLICADA` y concurrencia optimista en borrador -> `409 BORRADOR_NO_EDITABLE`).
- [x] 3.2 Crear `PostulacionRepository.cs`, `PublicadorEventosPostulacionSinOperacion.cs` y registrarlos en `Infrastructure/DependencyInjection.cs` (con `using` ordenados alfabéticamente).
- [x] 3.3 Generar la migración EF Core `PostulacionesYCongelamientoDocumentos` en `Infrastructure/Persistence/Migrations/` y verificar compilación `Release --warnaserror`.
- [x] 3.4 Crear pruebas de integración en PostgreSQL real en `tests/Ascenso.Postulaciones.IntegrationTests/Persistencia/PostulacionPostgreSqlTests.cs` (persistencia atómica borrador `ENVIADO` + `Postulacion` `RECIBIDA` + documentos congelados, restricción única `(postulante_id, convocatoria_id)` y concurrencia optimista de borrador); verificar con `dotnet test ... --filter "PostulacionPostgreSqlTests"`.

## 4. API, OpenAPI, TODAS las fábricas de prueba y verificación integral

- [x] 4.1 Exponer `GET /{borradorId:guid}/resumen-envio` y `POST /{borradorId:guid}/enviar` (`201 Created`) en `BorradoresPostulacionController.cs`, y crear `PostulacionesController.cs` con `GET /api/v1/postulaciones/mias` y `GET /api/v1/postulaciones/{postulacionId:guid}`.
- [x] 4.2 Registrar `Substitute.For<IPostulacionRepository>()` y `Substitute.For<IPublicadorEventosPostulacion>()` en **todas** las fábricas de pruebas de integración (`PostulacionesWebApplicationFactory.cs`, `EnsambladoApiTests.cs`, `SwaggerApiTests.cs`, `Controllers/*Tests.cs` y `Seguridad/*Tests.cs`).
- [x] 4.3 Agregar pruebas HTTP en `BorradoresPostulacionControllerTests.cs` / `PostulacionesControllerTests.cs` (resumen `200`, envío `201`, faltantes `422`, convocatoria cerrada `422`, perfil incompleto `422`, doble beneficio `409`, enviado/duplicado `409`, consulta propia `200`, ajena `404`, no autenticado `401`) y aserciones OpenAPI en `SwaggerApiTests.cs`.
- [x] 4.4 Ejecutar compilación `Release --warnaserror`, verificación de formato (`using` y estilo sin tocar CRLF ajenos), suite completa de pruebas unitarias, arquitectura e integración en `Release`, y `openspec validate rf3-3-int1-mspos --strict`.

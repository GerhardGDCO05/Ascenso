# Tasks

> Convenciones para todas las tareas: rutas relativas a `Apps/services/ms-postulaciones/`; namespaces *file-scoped*; nombres de dominio en español; sin setters públicos; todo método asíncrono recibe y propaga `CancellationToken`; `TreatWarningsAsErrors` activo; **sin Hangfire ni jobs en segundo plano**; pruebas alineadas al estándar de testing (una regla por prueba, `Metodo_Escenario_ResultadoEsperado`, `Fake` en memoria en `Application`, sin `Received` sobre consultas).

## 1. Dominio: entidad `DocumentoSoporteBorrador`, validación de archivos y puerto de almacenamiento

- [x] 1.1 Crear las excepciones de dominio en `Ascenso.Postulaciones.Domain/Excepciones/`: `BorradorNoEditableException` (`409 BORRADOR_NO_EDITABLE`), `DocumentoSoporteInvalidoException` (`422 DOCUMENTO_SOPORTE_INVALIDO`) y `DocumentoSoporteNoEncontradoException` (`404 DOCUMENTO_SOPORTE_NO_ENCONTRADO`).
- [x] 1.2 Crear el servicio de dominio `Ascenso.Postulaciones.Domain/Borradores/Servicios/ValidadorArchivoSoporte.cs` (valida tamaño `1..min(requisito, 5 MB)`, MIME permitido y *magic bytes* para PDF, JPG y PNG).
- [x] 1.3 Crear la entidad hija `Ascenso.Postulaciones.Domain/Borradores/Entidades/DocumentoSoporteBorrador.cs` y agregar `Documentos`, `RegistrarOReemplazarDocumento(...)`, `EliminarDocumento(...)` y `ObtenerDocumento(...)` en `BorradorPostulacion.cs`.
- [x] 1.4 Crear el contrato `ResultadoArchivoAlmacenado.cs` / `UrlPrevisualizacionDocumento.cs` en `Domain/Interfaces/Contratos/`, el puerto `IAlmacenamientoArchivosBorrador.cs` en `Domain/Interfaces/` y agregar `ObtenerParaActualizarPorIdAsync` a `IBorradorPostulacionRepository.cs`.
- [x] 1.5 Crear pruebas unitarias atómicas de dominio en `tests/Ascenso.Postulaciones.Domain.Tests/Borradores/DocumentosSoporteBorradorTests.cs` (bordes `0 B`, `1 B`, `5 MB`, `5 MB + 1 B`, PDF/JPG/PNG válidos y corruptos, reemplazo atómico sin duplicados, eliminación y bloqueo `409` en borrador `ENVIADO`); verificar con `dotnet test tests/Ascenso.Postulaciones.Domain.Tests` y `tests/Ascenso.Postulaciones.ArchitectureTests`.

## 2. Aplicación: carga, reemplazo, eliminación, previsualización y completitud

- [x] 2.1 Enriquecer `BorradorPostulacionDtos.cs` y `BorradorPostulacionMapeador.cs` con `DocumentoSoporteBorradorDto`, `UrlPrevisualizacionDocumentoDto`, `DocumentosCargados`, `ObligatoriosCargados` y `TotalObligatorios`.
- [x] 2.2 Crear `CargarDocumentoBorradorCommand`, `CargarDocumentoBorradorCommandValidator` y `CargarDocumentoBorradorCommandHandler` en `Application/Borradores/Comandos/CargarDocumentoBorrador/` (valida propiedad `404`, estado `EN_PROGRESO` `409`, vigencia síncrona `UTC-4` `422`, requisito en convocatoria `404`, archivo `422`, sube a almacenamiento, guarda en BD y limpia archivo anterior/huérfano *best-effort*).
- [x] 2.3 Crear `EliminarDocumentoBorradorCommand` + validador + handler en `Application/Borradores/Comandos/EliminarDocumentoBorrador/` y `ObtenerPrevisualizacionDocumentoQuery` + validador + handler en `Application/Borradores/Consultas/ObtenerPrevisualizacionDocumento/`.
- [x] 2.4 Registrar los 3 nuevos handlers en `Ascenso.Postulaciones.Application/DependencyInjection.cs` y actualizar `tests/Ascenso.Postulaciones.Application.Tests/Configuracion/InyeccionDependenciasTests.cs`.
- [x] 2.5 Crear pruebas unitarias atómicas en `tests/Ascenso.Postulaciones.Application.Tests/Borradores/GestionDocumentosBorradorTests.cs` (usando `FakeBorradorPostulacionRepository` y `FakeAlmacenamientoArchivosBorrador` en memoria, cubriendo carga, reemplazo con borrado del anterior, eliminación, previsualización, bordes `23:59:59 UTC-4` vs `00:00:00`, borrador ajeno `404`, borrador enviado `409`, archivo inválido `422` y completitud `X de Y`); verificar con `dotnet test tests/Ascenso.Postulaciones.Application.Tests`.

## 3. Infraestructura: persistencia, migración y adaptador de almacenamiento Firebase/Local

- [x] 3.1 Crear `DocumentoSoporteBorradorConfiguracion.cs` (tabla `postulaciones.documentos_soporte_borrador`, FK a `borradores_postulacion`, `CHECK (tamanio_bytes > 0 AND tamanio_bytes <= 5242880)` e índice único `ux_documentos_soporte_borrador_documento_requerido`), actualizar `BorradorPostulacionConfiguracion.cs`, `PostulacionesDbContext.cs`, `TraductorExcepcionesPersistencia.cs` y `BorradorPostulacionRepository.cs` (`Include(b => b.Documentos)` + `ObtenerParaActualizarPorIdAsync`).
- [x] 3.2 Generar la migración EF Core `DocumentosSoporteBorrador` en `Infrastructure/Persistence/Migrations/` y verificar compilación con `dotnet build Ascenso.Postulaciones.sln --configuration Release --warnaserror`.
- [x] 3.3 Agregar `<PackageReference Include="Google.Cloud.Storage.V1" />` a `Ascenso.Postulaciones.Infrastructure.csproj` y actualizar `packages.lock.json` (`dotnet restore --force-evaluate`), implementar `OpcionesAlmacenamientoBorrador.cs`, `AlmacenamientoLocalArchivosBorrador.cs` y `AlmacenamientoFirebaseArchivosBorrador.cs` (acceso privado + URLs firmadas temporales) en `Infrastructure/Adapters/Almacenamiento/`, y registrarlos en `Infrastructure/DependencyInjection.cs`.
- [x] 3.4 Agregar pruebas de integración contra PostgreSQL real y adaptador local en `tests/Ascenso.Postulaciones.IntegrationTests/Persistencia/DocumentoSoporteBorradorPostgreSqlTests.cs` y `Adapters/AlmacenamientoArchivosBorradorTests.cs`; verificar con `dotnet test tests/Ascenso.Postulaciones.IntegrationTests --filter "DocumentoSoporteBorrador|AlmacenamientoArchivosBorrador"`.

## 4. API, OpenAPI, fábricas de prueba y verificación integral

- [x] 4.1 Agregar sección `"Almacenamiento"` (sin secretos, proveedor `"Local"` por defecto) en `Ascenso.Postulaciones.Api/appsettings.json` y exponer `PUT`, `DELETE` y `GET .../previsualizacion` en `BorradoresPostulacionController.cs`.
- [x] 4.2 Registrar `Substitute.For<IAlmacenamientoArchivosBorrador>()` en `PostulacionesWebApplicationFactory.cs`, `EnsambladoApiTests.cs`, `SwaggerApiTests.cs` y las fábricas de `Controllers/` y `Seguridad/` sin cadena de conexión.
- [x] 4.3 Agregar pruebas HTTP en `BorradoresPostulacionControllerTests.cs` (carga `200`, reemplazo `200`, eliminación `204`, previsualización `200`, `401`, `404` ajeno, `409` enviado, `422` > 5 MB / corrupto / cerrada) y aserciones OpenAPI en `SwaggerApiTests.cs`.
- [x] 4.4 Ejecutar `dotnet build Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --configuration Release --warnaserror`, `dotnet test Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --configuration Release --no-build` con `ASPNETCORE_ENVIRONMENT=Development`, y `openspec validate rf3-2-int1-mspos --strict`.

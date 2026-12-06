---
trigger: always_on
---

# Reglas y memoria local del proyecto (`ms-postulaciones`)

## 1. Fábricas de pruebas de integración y dependencias DI en MS-POS

Antes de terminar cualquier cambio que agregue handlers o dependencias de inyección en `ms-postulaciones`, revisa **todas** las fábricas de pruebas, no solo la fábrica común (`PostulacionesWebApplicationFactory`).

Busca todos los usos en `Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/` de:
- `WebApplicationFactory<Program>`
- `IClassFixture<WebApplicationFactory<Program>>`
- `ConfigureTestServices` y `WithWebHostBuilder`
- Fábricas compartidas y registros de dobles de infraestructura (especialmente en `Controllers/`, `Seguridad/`, `SwaggerApiTests.cs` y `EnsambladoApiTests.cs`)

Verifica que cada fábrica pueda construir todos los handlers registrados en la aplicación (en CI sin `ConnectionStrings:Postulaciones`, `AddInfrastructure` no registra repositorios/adaptadores de infraestructura o el contenedor valida todas las dependencias al instanciar el host). Si agregas una dependencia nueva a un handler, registra el doble correspondiente (`Substitute.For<...>()` / servicio de prueba) en **cada fábrica afectada**, aunque ese test no use directamente el handler.

Después ejecuta siempre la suite completa de integración en `Release`:
```powershell
dotnet test Apps/services/ms-postulaciones/tests/Ascenso.Postulaciones.IntegrationTests/Ascenso.Postulaciones.IntegrationTests.csproj -c Release
```

- **No concluyas** que está corregido por compilar o por pasar solo las pruebas nuevas: confirma que **toda** la suite pasa.
- Si falla, inspecciona el `.trx` o salida de error y agrupa los errores por dependencia no resuelta antes de proponer otro cambio.
- Informa siempre qué fábricas revisaste y el resultado exacto de las pruebas.

## 2. Formato, compilación y lock files para CI (`ubuntu-latest`)

- El CI ejecuta `dotnet restore --locked-mode`, `dotnet build --no-restore --configuration Release --warnaserror` y `dotnet format --verify-no-changes --no-restore`.
- Verifica el orden alfabético de las directivas `using` y formato en los archivos nuevos o modificados (en Windows, evita que `dotnet format` reescriba masivamente CRLF a LF en archivos no tocados).
- Si se agrega un paquete NuGet, ejecuta `dotnet restore Apps/services/ms-postulaciones/Ascenso.Postulaciones.sln --force-evaluate` para actualizar `packages.lock.json`.
- En endpoints con `[FromForm] IFormFile`, envuelve `IFormFile` en un `record`/`class` de solicitud para que Swashbuckle genere el esquema OpenAPI sin errores `500`.

## 3. Relojes deterministas en pruebas

- Usa siempre relojes fijos (`FakeTimeProvider` / `RelojFijo`) y valores literales esperados en aserciones; no dependas de `DateTimeOffset.UtcNow` ni `TimeProvider.System` en pruebas.

## 4. Git y Pull Requests

- Crea siempre las ramas nuevas a partir de la última versión de `origin/develop`.
- Los PRs siempre deben apuntar a `develop` (usar el enlace `/compare/develop...<rama>?expand=1`, nunca `/pull/new/...` que apunta a `main`).
- Propón siempre el mensaje de commit al usuario antes de ejecutar `git commit`.

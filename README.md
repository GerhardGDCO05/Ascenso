# Ascenso

Base del proyecto Ascenso. Incluye el entorno de desarrollo, el frontend en React y los microservicios en .NET organizados bajo `Apps/services`.

## Organización del repositorio

- `Apps/services/<microservicio>/`: código y pruebas de cada microservicio.
- `openspec/specs/<microservicio>/`: especificaciones duraderas por microservicio.
- `openspec/changes/`: cambios activos; históricos en `openspec/changes/archive/YYYY-MM-DD-<cambio>/`.
- `docs/`: contexto general (PRD, DDD, convenciones y organización).
- `openspec/roadmaps/`: planificación general por integrante y microservicio.
- `.github/workflows/ci-cd.yml`: descubre automáticamente las soluciones de `Apps/services/` y ejecuta restore bloqueado, build, formato y pruebas.

La estructura completa y las reglas para incorporar nuevos microservicios están en [`docs/organizacion_repositorio.md`](docs/organizacion_repositorio.md). El trabajo activo se desarrolla en `ms-beca`; `ms-pos` y `ms-plt` son contexto de otros equipos.

## Requisitos

| Herramienta | Versión |
| :--- | :--- |
| .NET SDK | 10.0.403 (fijado en `global.json`) |
| Entity Framework Core Tools | 10.0.14 |
| Node.js | 24.19.0 |
| npm | 11.17.0 |
| Docker | 29.7.2 |
| Docker Compose | 5.5.0 |

## Configuración de `ms-becas`

La configuración del microservicio está dentro de `Apps/services/ms-becas/` para no imponer propiedades ni versiones a los demás microservicios:

- `Directory.Build.props`: `net10.0`, nullable, warnings-as-errors, analizadores, build determinista y lock files de NuGet.
- `Directory.Packages.props`: versiones centralizadas de todos los paquetes.
- `.editorconfig`: estilo C#, nombres y severidad de analizadores.
- `packages.lock.json`: lock files por proyecto. El CI restaura con `--locked-mode`.

En la raíz del repositorio están `global.json`, que fija el SDK `10.0.403`, y `.gitignore`, que excluye artefactos de build, entornos y archivos de usuario.

## Estructura de `ms-becas`

```text
Apps/services/ms-becas/
├── Ascenso.Becas.Domain/            # C# puro, sin dependencias externas
├── Ascenso.Becas.Application/       # Casos de uso, DTOs y puertos
├── Ascenso.Becas.Infrastructure/    # Adaptadores EF Core, mensajería, seguridad
├── Ascenso.Becas.Api/               # Controllers, middlewares y DI
└── tests/
    ├── Ascenso.Becas.Domain.Tests/        # Pruebas de dominio
    ├── Ascenso.Becas.Application.Tests/   # Pruebas de casos de uso y handlers
    ├── Ascenso.Becas.ArchitectureTests/   # Reglas de dependencia entre capas
    └── Ascenso.Becas.IntegrationTests/    # Persistencia, mensajería y API
```

La guía de incorporación, entorno local, tokens de prueba y solución de
problemas está en [`Apps/services/ms-becas/README.md`](Apps/services/ms-becas/README.md).

## Comandos de desarrollo

Desde la raíz del repositorio, con Docker Compose v2 o posterior, Python 3.10+, Make,
Node.js con npm, el SDK de `global.json` y `dotnet-ef` instalados en Linux, ejecuta

```bash
make dev-up
```

Mantén abierta la terminal. Cuando aparezca **Ascenso listo**, abre
[el portal](http://localhost:3000) y [Mailpit](http://localhost:8025) para los correos de prueba.
Usa **Ctrl+C** para detener las aplicaciones y los contenedores que inició el comando.
`make dev-check` comprueba herramientas, realm y configuración sin arrancar el proyecto.

- Docker reutiliza los contenedores de PostgreSQL, RabbitMQ y Keycloak y añade Mailpit.
  Las cinco API se compilan en Release y se ejecutan en Development directamente en el equipo.
  Los puertos predeterminados son 8081 (Becas), 8083 (Programas), 8084 (Postulaciones),
  8085 (Auditoría) y 5170 (Plataforma). El portal usa estas API, con autenticación
  de servicio entre ellas. Programa y Plataforma consultan Keycloak en el puerto 8080.
- El comando conserva `.env` y `frontend/.env.local`. Antes de migrar guarda una copia
  inicial de cada base existente con `pg_dump` en `.local/ascenso/respaldo-inicial/`.
  Plataforma comparte el servidor PostgreSQL de Becas en su propia base `ascenso_plataforma`.
  Los procesos en segundo plano pueden procesar eventos y vencimientos reales del entorno local.
- Si tienes cuentas cifradas de pruebas anteriores, exporta la clave original
  `BECAS_CUENTAS_AES_KEY_B64` antes del primer arranque. Si falta se genera una nueva
  que solo permite leer cuentas cifradas con ella. Conserva `.local/ascenso/cuentas.key`.
  No compartas esa carpeta, contiene secretos, copias y registros por servicio.
- Evita `docker compose down` y la recreación de Keycloak si quieres conservar usuarios y TOTP.
  El realm se importa en la primera creación. No se sobrescribe un realm ya registrado.
- Para MS-BEC aislado con WireMock usa `make run` en otra sesión de desarrollo con el
  entorno integrado detenido. `make dev-becas-up` prepara solo sus dependencias.
  Consulta la [guía de MS-BEC](Apps/services/ms-becas/README.md) para las pruebas aisladas.

## Herramientas

### `dotnet-ef`

`dotnet-ef` se instala como herramienta global y se agrega `~/.dotnet/tools` al `PATH`:

```bash
dotnet tool install --global dotnet-ef --version 10.0.14
export PATH="$PATH:$HOME/.dotnet/tools"
dotnet ef --version
```

En las terminales nuevas, `~/.bashrc` y `~/.profile` cargan el SDK y `~/.dotnet/tools` automáticamente.

### Base de datos local

El entorno local se administra con Docker Compose y `make dev-up`; este crea
la base `ascenso_becas` y aplica las migraciones de
`Apps/services/ms-becas/Ascenso.Becas.Infrastructure/Persistence/Migraciones/`.
La guía de MS-BEC documenta cómo configurar la conexión y depurar errores de
migración.

## Licencias de terceros

- **MassTransit 8.5.12**: Apache-2.0.
- **PdfSharpCore 1.3.67**: MIT. Arrastra `SixLabors.ImageSharp 1.0.4` (Apache-2.0), que tiene avisos de seguridad conocidos y no tiene parche en la línea 1.x. Se documenta la excepción y se revisará cuando PdfSharpCore actualice esa dependencia.

Las versiones están centralizadas en `Apps/services/ms-becas/Directory.Packages.props`.

## Documentación

- [`docs/Explicacion_del_DDD_V7.md`](docs/Explicacion_del_DDD_V7.md): especificación del dominio.
- [`docs/convenciones_c_y_ddd.md`](docs/convenciones_c_y_ddd.md): convenciones C#, DDD y arquitectura hexagonal.
- [`docs/organizacion_repositorio.md`](docs/organizacion_repositorio.md): organización general y reglas por microservicio.
- [`openspec/specs/ms-beca/spec_beca.md`](openspec/specs/ms-beca/spec_beca.md): visión general del dominio de MS-BECA. Los deltas OpenSpec de fundación y otorgamiento están en el cambio activo `tech-bootstrap-int4-msbeca` hasta que se archive.

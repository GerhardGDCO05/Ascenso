# Tasks

## 1. Estructura

- [x] 1.1 Mover `Mensajeria`, `Persistence` y `Reporteria` a `Infrastructure/Adapters`, actualizar namespaces y el recurso embebido, verificando build, formato y las 322 pruebas existentes.

## 2. Dominio y aplicación

- [x] 2.1 Declarar `HitosSeguimientoAcademico` e implementar `RegistrarHitoAcademicoCommand`, verificando las claves tomadas de la beca, el periodo del reporte, la excepción reintentable sin hechos, el rechazo sin beca o entidad y la traducción de códigos.

## 3. Infraestructura

- [x] 3.1 Declarar los contratos locales y `SeguimientoAcademicoConsumidor` en `ms-aud.seguimiento-academico`, verificando con el arnés de MassTransit el URN de `MS-BEC`, la secuencia reporte–evaluación–consecuencia, la reentrega, el fallo sin contexto y el rechazo de una consecuencia vacía.
- [x] 3.2 Verificar contra PostgreSQL que los hitos aparecen en la línea de tiempo y que un llamado de atención deja la beca `ACTIVA`.

## 4. Verificación y cierre

- [x] 4.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 4.2 Documentar los contratos en `docs/contratos/ms-aud/eventos.md`.
- [x] 4.3 Validar con `openspec validate --strict` y crear la bitácora.

# Tasks

## 1. Dominio y aplicación

- [x] 1.1 Implementar `PlantillaExportacionAuditoria` y sus excepciones, verificando las validaciones, la normalización de filtros, la versión y la desactivación.
- [x] 1.2 Implementar los comandos y consultas, verificando el nombre único, el `404` y el orden del listado.

## 2. Infraestructura y API

- [x] 2.1 Crear la migración `PlantillasExportacionAuditoria` con triggers, verificando contra PostgreSQL 17 que un `DELETE` se rechaza.
- [x] 2.2 Implementar el requisito de segundo factor y el controlador, verificando `401 SEGUNDO_FACTOR_REQUERIDO`, `403`, `400`, `404`, `409` y el ciclo de vida completo.

## 3. Verificación y cierre

- [x] 3.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 3.2 Declarar el permiso, validar con `openspec validate --strict`, crear la bitácora y marcar `HU-36A` en los roadmaps.

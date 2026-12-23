# Tasks

## 1. Dominio

- [x] 1.1 Implementar `DetectorDobleBeneficio`, verificando el conflicto con dos becas activas, y la ausencia de alerta con estados no activos, periodos distintos o sin becas.
- [x] 1.2 Implementar `RegistroAccesoConsulta`, verificando roles ordenados, fecha en UTC y recorte de filtros.

## 2. Aplicación

- [x] 2.1 Implementar `ObtenerHistorialIntegralQuery`, verificando la alerta, el filtro por periodo, la constancia registrada y el rechazo sin registrar acceso.
- [x] 2.2 Implementar `BuscarBecariosQuery`, verificando la búsqueda por programa con constancia y el rechazo sin filtros.

## 3. Infraestructura

- [x] 3.1 Implementar la lectura del último estado por beca y la migración `RegistroAccesoConsulta` con triggers, verificando contra PostgreSQL 17 la ficha con alerta, la búsqueda por programa y el rechazo de `DELETE`/`TRUNCATE`.

## 4. API

- [x] 4.1 Exponer `GET /api/v1/historial/becarios/{postulanteId}` y `GET /api/v1/historial/becarios` con el permiso `historial:leer`, verificando `401`, `403`, `200` con constancia del consultor y `400` sin filtros.

## 5. Verificación y cierre

- [x] 5.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 5.2 Declarar `historial:leer` en `docs/est_ndar_de_permisos_y_realm.md`.
- [x] 5.3 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-28B` y `RF-28` en los roadmaps.

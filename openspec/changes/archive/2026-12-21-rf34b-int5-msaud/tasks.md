# Tasks

## 1. Cortes precalculados

- [x] 1.1 Implementar `CorteReporteInstitucional`, verificando la reutilización del corte vigente, el recálculo al vencer y un corte por filtro.
- [x] 1.2 Implementar el límite de consultas simultáneas, verificando que con un máximo de 1 nunca corren dos cálculos a la vez.

## 2. Segundo plano

- [x] 2.1 Implementar `ActualizadorCorteInstitucional`, verificando que recalcula el corte global al iniciar y que un fallo no detiene el servicio.

## 3. Conexión aislada

- [x] 3.1 Implementar `FabricaContextoReportes`, verificando contra PostgreSQL 17 el rechazo de escrituras, la cancelación por `statement_timeout`, el nombre de la aplicación y el tamaño del pool.
- [x] 3.2 Registrar la reportería en DI y leer `Reporteria` y `ConnectionStrings:AuditoriaReportes`, verificando que el panel se sirve desde el corte.

## 4. Verificación y cierre

- [x] 4.1 Ejecutar build Release con `--warnaserror`, `dotnet format --verify-no-changes` y `dotnet test`, con el 100 % en verde.
- [x] 4.2 Validar con `openspec validate --strict`, crear la bitácora y marcar `HU-34B` y `RF-34` en los roadmaps.

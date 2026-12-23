# Tasks

## 1. Dominio

- [x] 1.1 Implementar `VerificadorCadenaAuditoria`, verificando con pruebas que detecta una cadena íntegra, un eslabón alterado, un eslabón faltante y que funciona por tramos.
- [x] 1.2 Centralizar los códigos de `TipoAccionAuditoria` en `CodigoTipoAccionAuditoria` y reutilizarlos en EF Core y en el consumidor, verificando la traducción en ambos sentidos.

## 2. Aplicación

- [x] 2.1 Definir el puerto `IRegistroAuditoriaLectura`, `PaginaResultado<T>` y `ConsultaInvalidaException`.
- [x] 2.2 Implementar `ObtenerRegistrosAuditoriaQuery` y su handler, verificando el rechazo de paginación inválida y fechas invertidas y la delegación de filtros en UTC.
- [x] 2.3 Implementar `VerificarIntegridadCadenaQuery` y su handler por tramos, verificando una cadena de más de un tramo y una cadena vacía.

## 3. Infraestructura

- [x] 3.1 Implementar `RegistroAuditoriaLectura` y registrarlo junto con los handlers, verificando contra PostgreSQL 17 los filtros por becario, resolutor y rango de fechas, la paginación y la detección de una manipulación directa.

## 4. API y seguridad

- [x] 4.1 Configurar JWT de Keycloak y la política PBAC `auditoria:leer`, y el manejo de errores con `ProblemDetails`.
- [x] 4.2 Exponer `GET /api/v1/auditoria/registros` y `GET /api/v1/auditoria/integridad`, verificando `401`, `403`, `200`, `400` y `405` para métodos de modificación.

## 5. Verificación y cierre

- [x] 5.1 Ejecutar `dotnet build -c Release --warnaserror`, `dotnet format --verify-no-changes` y `dotnet test` sobre `Ascenso.Auditoria.sln`, verificando el 100 % de las pruebas en verde.
- [x] 5.2 Ejecutar `openspec validate rf35b-int5-msaud --strict` y crear la bitácora `log-2026-12-20-rf35b-int5-msaud.md`.
- [x] 5.3 Marcar `HU-35B` y `RF-35` en `openspec/roadmaps/por_integrante.md` y `openspec/roadmaps/por_microservicio.md`.

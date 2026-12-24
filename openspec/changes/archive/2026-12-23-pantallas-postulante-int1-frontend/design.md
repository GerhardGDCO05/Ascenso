# Diseño Técnico: Portal del Postulante (`pantallas-postulante-int1-frontend`)

## 1. Arquitectura y Contratos Reales (`MS-POS`)

Todas las solicitudes desde el navegador pasan exclusivamente por el proxy BFF `/api/proxy/postulaciones/...` (`apiGet`, `apiPost`, `apiPut`, `apiDelete` en `frontend/src/lib/api/client.ts`), el cual ya soporta `FormData` para carga de archivos `multipart/form-data`.

### Endpoints consumidos

| Recurso | Método y Ruta (`postulaciones`) | Contrato / Notas clave |
|---|---|---|
| Registro postulante (`RF-01.1`) | `POST /api/v1/postulantes` | Body JSON con `numeroDocumentoIdentidad`, `nombres`, `apellidos`, `datosContacto: { correoElectronico, telefono }`, `universidadAliadaId`, `carreraId`, `periodoAcademicoId`, `condicionAcademica` (`ADMITIDO` \| `MATRICULADO`), `aceptaTratamientoDatos`, `fechaNacimiento` (`YYYY-MM-DD`). |
| Mi perfil | `GET /api/v1/postulantes/mio` | Retorna `PostulanteDto` o `404` si el usuario aún no completó el registro inicial. |
| Socioeconómico (`RF-01.2`) | `PUT /api/v1/postulantes/mio/socioeconomico` | `estadoCivil` (`SOLTERO` \| `CASADO` \| `DIVORCIADO` \| `VIUDO`), `promedioActual`, `trabaja`, `ocupacion`, `ingresoMensualPostulante`, `miembrosFamiliares[]`. |
| Convocatorias abiertas (`RF-02.2`) | `GET /api/v1/convocatorias/abiertas` | Lista `ConvocatoriaAbiertaDto[]` con `criteriosElegibilidad` y `documentosRequeridos`. |
| Detalle convocatoria | `GET /api/v1/convocatorias/{id}` | Retorna `ConvocatoriaPublicaDto`. |
| Iniciar / retomar borrador | `POST /api/v1/borradores-postulacion` | Body `{ convocatoriaId }`; retorna `201` o `200` con `BorradorPostulacionDto`. |
| Mis borradores | `GET /api/v1/borradores-postulacion/mios` | Lista `BorradorPostulacionResumenDto[]`. |
| Detalle borrador | `GET /api/v1/borradores-postulacion/{id}` | `BorradorPostulacionDto` con documentos requeridos, cargados y conteo de obligatorios. |
| Cargar documento (`RF-03.2`) | `PUT /api/v1/borradores-postulacion/{id}/documentos/{docReqId}` | `FormData` con campo `Archivo` (`IFormFile`, máx. 10 MB en endpoint / límite por documento requerido). |
| Eliminar documento | `DELETE /api/v1/borradores-postulacion/{id}/documentos/{docReqId}` | `204 No Content`. |
| Previsualizar documento | `GET /api/v1/borradores-postulacion/{id}/documentos/{docReqId}/previsualizacion` | `{ url, expiraEn }`. |
| Resumen previo al envío (`RF-03.3`) | `GET /api/v1/borradores-postulacion/{id}/resumen-envio` | `ResumenPrevioEnvioBorradorDto` con `puedeEnviar` y `documentosObligatoriosFaltantes`. |
| Enviar postulación (`RF-03.3`) | `POST /api/v1/borradores-postulacion/{id}/enviar` | `201 Created` → `PostulacionDto` (congela expediente y dispara elegibilidad). |
| Mis postulaciones | `GET /api/v1/postulaciones/mias` | Lista `PostulacionResumenDto[]`. |
| Detalle postulación | `GET /api/v1/postulaciones/{id}` | `PostulacionDto` (documentos congelados, verificación de elegibilidad, historial, `puedeRetirar`, `version`). |
| Verificación de elegibilidad (`RF-04`) | `GET /api/v1/postulaciones/{id}/verificacion-elegibilidad` | `VerificacionElegibilidadDto` con reglas evaluadas/incumplidas y mensaje amigable. |
| Subsanar documento (`RF-03.4`) | `PUT /api/v1/postulaciones/{id}/documentos/{docReqId}/subsanar` | `FormData` con campo `Archivo`. |
| Retirar postulación (`RF-05`) | `POST /api/v1/postulaciones/{id}/retirar` | `{ versionEsperada, motivo }`. Maneja `409 Conflict` indicando recargar estado actual. |

## 2. Catálogos Auxiliares y Cero UUIDs

- En `/mi-perfil`, los selectores de **Universidad Aliada**, **Carrera** y **Periodo Académico** se cargan desde los servicios existentes de `MS-PRG` (`listarUniversidades`, `listarCarrerasDeUniversidad`) y `MS-PLT` (`listarPeriodosAcademicos`).
- En `/convocatorias-abiertas` y `/mis-postulaciones`, se construye un mapa `programaBecaId -> nombre` y `periodoAcademicoId -> nombre` (con fallback legible `"Programa de beca"` / `"Periodo académico"`, jamás mostrando UUIDs crudos).
- Todos los errores del servidor pasan por `humanizarErrorServidor(error, mapaNombres)` y `<ProblemAlert ocultarMetadatosTecnicos />`, ampliando `TITULOS_LEGIBLES_POR_CODIGO` con los códigos de dominio de `MS-POS`.

## 3. Navegación y Experiencia de Usuario

- **`Topbar`:**
  - Sesiones exclusivamente externas con rol `POSTULANTE` ven únicamente: **Convocatorias** (`/convocatorias-abiertas`), **Mis Postulaciones** (`/mis-postulaciones`) y **Mi Perfil** (`/mi-perfil`), con el logo apuntando a `/convocatorias-abiertas`.
  - Sesiones del equipo interno mantienen su navegación intacta (pudiendo además visitar el portal si navegan manualmente para pruebas).
- **`src/app/page.tsx`:** Server Component que lee `auth()` y redirige a `/convocatorias-abiertas` si la sesión es exclusivamente `POSTULANTE`, o a `/programas` para el equipo interno.
- **`/mi-perfil`:** auto-guardado local en `localStorage` (`ascenso:borrador:perfil-postulante:v1` y `ascenso:borrador:perfil-socioeconomico:v1`) con banner discreto *"Se restauró tu borrador guardado automáticamente."* + botón **Descartar borrador**.
- **`/mis-postulaciones/[id]`:** resuelve primero borrador (cuando la URL trae `?origen=borrador` o si no existe como postulación enviada) o postulación enviada, evitando duplicar rutas complejas para el estudiante. Al enviar un borrador exitosamente, redirige a `/mis-postulaciones/${postulacion.id}` para mostrar inmediatamente el comprobante y el resultado de elegibilidad.
- **Lenguaje ubicuo:** cero menciones a `Keycloak`, `TOTP`, `RabbitMQ`, `PostgreSQL`, `UUID`, `HTTP 422` o códigos `SNAKE_CASE` visibles. Estados en prosa escritos en formato título (*Recibida*, *En verificación*, *En evaluación*, *No elegible*, *Otorgada*, *Retirada*, *En progreso*).

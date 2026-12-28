# Roadmap por Microservicios (Arquitectura DDD)

## ⚙️ MS-PLT (Plataforma y Base)

*Gestión transversal de usuarios, identidad, calendario y comunicaciones.*

- [x] **RF-29**: Notificaciones automáticas de hitos clave (HU-29A, `rf29-rf30-int5-msplt`, 2026-12-27)
- [x] **RF-30**: Recordatorios preventivos antes de un vencimiento (HU-30A, `rf29-rf30-int5-msplt`, 2026-12-27)
- [x] **RF-31**: Comunicación al comité evaluador (HU 31.1 y HU 31.2, `rf31-int2-msplt`, 2026-12-17)
- [x] **RF-32**: Mensajería de postulantes hacia la Fundación (`rf32-1-int1-msplt` + `rf32-2-int1-msplt`, 2026-12-18)
  - [x] HU 32.1: Creación de consultas y mensajería en tiempo real lado postulante/becario (`rf32-1-int1-msplt`, 2026-12-18)
  - [x] HU 32.2: Bandeja de seguimiento, respuesta en tiempo real y cierre de consultas lado Fundación (`rf32-2-int1-msplt`, 2026-12-18)
- [x] **RF-37**: Gestión de usuarios internos y permisos RBAC (`rf37-1-int1-msplt` + `rf37-2-int1-msplt`, 2026-12-15)
  - [x] HU 37.1: Gestión dinámica de roles y permisos granulares RBAC (`rf37-1-int1-msplt`, 2026-12-15)
  - [x] HU 37.2: Alta, asignación de alcance, 2FA obligatorio y desactivación de usuarios internos (`rf37-2-int1-msplt`, 2026-12-15)
- [x] **RF-38**: Gestión del calendario académico institucional (`rf38-1-int1-msplt` + `rf38-2-int1-msplt`, 2026-12-20)
  - [x] HU 38.1: Gestión de periodos académicos, secuencia, mutabilidad y contratos internos (`rf38-1-int1-msplt`, 2026-12-20)
  - [x] HU 38.2: Activación manual del periodo actual (`C7`) y continuidad de trámites en curso (`rf38-2-int1-msplt`, 2026-12-20)

## 📝 MS-POS (Postulaciones y Evaluación)

*Postulación, elegibilidad, comité y selección. MS-POS consume el contrato interno de lectura de convocatorias publicado por MS-PRG; no crea ni duplica el agregado.*

- [x] **RF-01**: Registro de postulantes y perfil socioeconómico
  - [x] HU 1.1: Registro de datos personales y académicos base (2026-11-15)
  - [x] HU 1.2: Registro del perfil socioeconómico y grupo familiar (2026-11-19)
- [x] **RF-02**: Consumo interno de convocatorias, consultas públicas e inicio/retomado de borrador de postulación
  - [x] HU 2.1: Consumo interno de convocatorias y consultas públicas (`rf2-1-int1-mspos`, 2026-12-02)
  - [x] HU 2.2: Visualización de convocatorias vigentes e inicio/retomado de borrador de postulación (`rf2-2-int1-mspos`, 2026-12-02)
- [x] **RF-03**: Carga de documentos de soporte, envío formal y revisión/subsanación documental (`rf3-2`, `rf3-3`, `rf3-4`, 2026-12-15)
  - [x] HU 3.2: Carga y gestión de documentos de soporte en borrador (`rf3-2-int1-mspos`, 2026-12-05)
  - [x] HU 3.3: Envío formal de postulación y congelamiento de documentos (`rf3-3-int1-mspos`, 2026-12-07)
  - [x] HU 3.4: Revisión documental, subsanación versionada y reapertura excepcional (`rf3-4-int1-mspos`, 2026-12-15)
- [x] **RF-04**: Verificación automática de elegibilidad básica
- [x] **RF-05**: Retiro voluntario de postulación (`rf5-int1-mspos`, 2026-12-15)
- [x] **RF-06**: Conformación de comités evaluadores
  - [x] HU 6.1: Conformación del comité evaluador por programa y convocatoria (2026-11-22)
  - [x] HU 6.2: Asignación de postulaciones a evaluadores del comité (2026-11-24)
  - [x] HU 6.3: Autorización de excepción de evaluador único por el coordinador (2026-11-24)
- [x] **RF-07**: Configuración de rúbricas de evaluación
  - [x] HU 7.1: Gestión de criterios, pesos porcentuales y publicación de rúbricas (2026-11-21)
  - [x] HU 7.2: Bloqueo de rúbricas publicadas al iniciar evaluación o primera calificación (2026-11-22)
  - [x] HU 7.3: Duplicación y plantillas de rúbricas para futuros ciclos (2026-11-29)
- [x] **RF-08**: Registro de puntuaciones y comentarios
  - [x] HU 8.1: Registro de puntuaciones y comentarios de evaluadores sobre postulaciones asignadas (2026-11-25)
  - [x] HU 8.2: Visibilidad post-cierre entre coevaluadores y validación del cierre del periodo de revisión (2026-11-25)
- [x] **RF-09**: Consolidación y ranking de postulantes
  - [x] HU 9.1: Consolidación automática de puntuaciones definitivas, alertas de discrepancia y excepción de evaluador único (2026-11-26)
  - [x] HU 9.2: Ranking de postulantes, línea de corte por cupo/presupuesto y confirmación final (2026-11-26)
- [x] **RF-10**: Resolución de empates y casos límite / Lista de espera
  - [x] HU 10.1: Resolución de empates y casos límite con justificación obligatoria (2026-11-26)
  - [x] HU 10.2: Gestión de lista de espera y reasignación por vacante (2026-11-27)
- [x] **RF-39**: Registro de conflictos de interés
  - [x] HU 39.1: Declaración de conflicto de interés por parte del evaluador (2026-11-29)
  - [x] HU 39.2: Declaración de conflicto de interés por parte del coordinador de programa (2026-11-29)

## 💼 MS-PRG (Programas y Presupuesto)

*Programas, fondos, donantes, convenios, control presupuestario y convocatorias.*

- [x] **RF-02**: Creación, configuración y publicación de convocatorias (HU 2.1; contrato de lectura consumido por MS-POS)
- [x] **RF-03**: Configuración de documentos requeridos por convocatoria (HU 3.1 implementada, `rf3-1-int1-msprg`, 2026-12-05)
- [x] **RF-11**: Registro y configuración de programas de becas
- [x] **RF-12**: Gestión de presupuesto y disponibilidad de cupos
- [x] **RF-13**: Alta y gestión de donantes / aportes
- [x] **RF-14**: Convenios con universidades aliadas y aranceles
- [x] **Contratos internos `/internal/v1/...`** (`contratos-internos-int3-msprg`, 2026-12-15): `ProgramasInternosController` (`condiciones`, `disponibilidad`, `reservas`, `confirmar`, `activar`, `liberar` con `Idempotency-Key` real y `C2`) y `UniversidadesInternasController` (`activas`, `validar`) con PBAC (`programas:*`, `universidades:leer`), desbloqueando el consumo síncrono desde `MS-BEC` y `MS-POS`.

## 🎓 MS-BEC (Becas y Seguimiento)

*Otorgamiento, ciclo de vida de la beca, desembolsos y seguimiento académico.*

- [x] **RF-15**: Emisión de carta de otorgamiento / Oferta (`cerrar-otorgamiento-rf15-rf16-int3-msbec`, 2026-12-23)
- [x] **RF-16**: Aceptación o rechazo formal de la beca (`cerrar-otorgamiento-rf15-rf16-int3-msbec`, 2026-12-23)
- [x] **RF-17**: Firma de compromiso del becario (HU-17.1 y HU-17.2 cubiertas con pruebas de dominio, aplicación y API)
- [x] **RF-19**: Programación de calendarios de desembolsos ([cierre del 2026-12-28](../../docs/contratos/ms-bec/evidencia-rf.md#cierre-rf-19))
- [x] **RF-20**: Registro y confirmación de pagos con OTP ([evidencia del 2026-12-28](../../docs/contratos/ms-bec/evidencia-rf.md#destino-rf20))
- [x] **RF-21**: Suspensión temporal de desembolsos ([evidencia del 2026-12-28](../../docs/contratos/ms-bec/evidencia-rf.md#suspension-rf21))
- [x] **RF-22**: Revocación definitiva de una beca
- [x] **RF-24**: Registro de reportes académicos periódicos ([aceptación RF-24](../../docs/contratos/ms-bec/evidencia-rf24.md#aceptación-funcional-de-rf-24))
- [x] **RF-25**: Evaluación de cumplimiento de condiciones de permanencia ([aceptación RF-25](../../docs/contratos/ms-bec/evidencia-rf25.md#aceptación-funcional-de-rf-25))
- [x] **RF-26**: Solicitud y evaluación de renovación / Cadena de becas ([aceptación RF-26](../../docs/contratos/ms-bec/evidencia-rf26.md#aceptación-funcional-de-rf-26))
- [x] **RF-27**: Solicitud de pausa o aplazamiento ([aceptación RF-27](../../docs/contratos/ms-bec/evidencia-rf27.md))

**Revisión de cierre MS-BEC** — RF-15, RF-16 y RF-17 están cerrados con integraciones de otorgamiento verificadas (`cerrar-otorgamiento-rf15-rf16-int3-msbec`, 2026-12-23, 995/995 pruebas en verde). RF-19 se cerró con el plan de MS-PRG, el periodo de MS-PLT y la verificación del límite de la oferta. Se verificaron los [movimientos y la conciliación OTP de 2.1 y 2.2](../../docs/contratos/ms-bec/evidencia-rf.md#conciliacion-rf20). Las contribuciones de MS-BEC a RF-18 y RF-28 se validan con MS-AUD en la fase de cierre de RF-18.

## 📊 MS-AUD (Auditoría y Reportería CQRS)

*Auditoría inmutable, historial unificado y reportería institucional.*

- [x] **RF-18**: Historial de becas por persona (E2E real `MS-BEC → RabbitMQ → MS-AUD` verificado, `cerrar-rf18-historial-persona-int3`, 2026-12-23)
- [x] **RF-23**: Reporte de estado financiero por programa ([evidencia RF-23](../../docs/contratos/ms-aud/evidencia-rf23.md))
- [x] **RF-28**: Historial completo y consolidado del becario
  - [x] HU-28A: Consulta personal del historial de beca (2026-12-20)
  - [x] HU-28B: Auditoría del historial integral por la Fundación (2026-12-21)
- [x] **RF-33**: Reporte de impacto anonimizado para donantes
  - [x] HU-33A: Reporte de impacto anonimizado para donantes (2026-12-21)
  - [x] HU-33B: Exportación del reporte de impacto con sello institucional (2026-12-21)
- [x] **RF-34**: Reporte consolidado institucional
  - [x] HU-34A: Visualización del cuadro de mando consolidado institucional (2026-12-21)
  - [x] HU-34B: Procesamiento de reportes en segundo plano (2026-12-21)
- [x] **RF-35**: Trazabilidad inmutable y auditoría de decisiones
  - [x] HU-35A: Registro automático e inmutable de bitácora de decisiones (2026-12-02)
  - [x] HU-35B: Búsqueda y auditoría de la bitácora por la Dirección (2026-12-20)
- [x] **RF-36**: Exportación de paquetes para auditorías externas
  - [x] HU-36A: Parámetros de exportación para auditorías externas (2026-12-21)
  - [x] HU-36B: Paquete descargable para auditorías externas con sumas verificadas (2026-12-21)
- [x] **RF-40**: Panel de indicadores para dirección en tiempo real (Backend `rf40-int2-msaud` + Frontend `fe-rf40-indicadores-direccion` completados el 2026-12-25)

## 🖥️ Frontend (Portal Web Next.js)

*Interfaz web institucional construida con Next.js (App Router), React 19, TypeScript y Tailwind CSS.*

- [x] **Bootstrap base frontend** (`bootstrap-frontend-nextjs`, 2026-12-19): migración a Next.js (App Router) + React 19 + TypeScript + Tailwind CSS, autenticación OIDC BFF con Keycloak (`ascenso-web`), proxy BFF multi-microservicio con parseo de `ProblemDetails`, adaptador encapsulado de Firebase Storage y shell base con rutas placeholder para FR-11 a FR-14.
- [x] **RF-07 y RF-06 en Frontend — Rúbricas de Evaluación y Comités Evaluadores** (`pantallas-rf07-rf06-int2-frontend`, 2026-12-20): pantallas operativas `/rubricas` (HU 7.1–7.3) y `/comites` (HU 6.1–6.3) conectadas 1:1 a `ms-postulaciones` vía proxy BFF `"postulaciones"`, con `RoleGate` RBAC (`COORDINADOR_PROGRAMA`, `DIRECCION`, `MIEMBRO_COMITE`), sub-navegación compartida `EvaluacionSubnav` y entrada aditiva `Evaluación y Comité` en `Topbar`.

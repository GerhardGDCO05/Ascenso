# Roadmap y Asignación de RFs

## 👤 Integrante 1 (Admisión, Registro y Convocatorias)

- [x] **RF-01**: Registro de postulantes y perfil socioeconómico (Microservicio POS)
  - [x] HU 1.1: Registro de datos personales y académicos base (2026-11-15)
  - [x] HU 1.2: Registro del perfil socioeconómico y grupo familiar (2026-11-19)
- [x] **RF-02**: Publicación de convocatorias (HU 2.1 implementada en MS-PRG; MS-POS solo consume el contrato)
  - [x] HU 2.1: Creación, configuración y publicación de convocatorias (change `rf2-1-int1-msprg`)
- [ ] **RF-03**: Carga de documentos de soporte (Microservicio POS)
- [ ] **RF-04**: Verificación automática de elegibilidad básica (Microservicio POS)
- [ ] **RF-05**: Retiro voluntario de postulación (Microservicio POS)
- [ ] **RF-32**: Mensajería de postulantes hacia la Fundación (Microservicio PLT)
- [ ] **RF-37**: Gestión de usuarios internos y permisos RBAC (Microservicio PLT)
- [ ] **RF-38**: Gestión del calendario académico institucional (Microservicio PLT)

---

## 👥 Integrante 2 (Evaluación, Comités y Selección de Mérito)

- [x] **RF-06**: Conformación de comités evaluadores (Microservicio POS)
  - [x] HU 6.1: Conformación del comité evaluador por programa y convocatoria (2026-11-22)
  - [x] HU 6.2: Asignación de postulaciones a evaluadores del comité (2026-11-24)
  - [x] HU 6.3: Autorización de excepción de evaluador único por el coordinador (2026-11-24)
- [x] **RF-07**: Configuración de rúbricas de evaluación (Microservicio POS)
  - [x] HU 7.1: Gestión de criterios, pesos porcentuales y publicación de rúbricas (2026-11-21)
  - [x] HU 7.2: Bloqueo de rúbricas publicadas al iniciar evaluación o primera calificación (2026-11-22)
  - [x] HU 7.3: Duplicación y plantillas de rúbricas para futuros ciclos (2026-11-29)
- [x] **RF-08**: Registro de puntuaciones y comentarios (Microservicio POS)
  - [x] HU 8.1: Registro de puntuaciones y comentarios de evaluadores sobre postulaciones asignadas (2026-11-25)
  - [x] HU 8.2: Visibilidad post-cierre entre coevaluadores y validación del cierre del periodo de revisión (2026-11-25)
- [x] **RF-09**: Consolidación y ranking de postulantes (Microservicio POS)
  - [x] HU 9.1: Consolidación automática de puntuaciones definitivas, alertas de discrepancia y excepción de evaluador único (2026-11-26)
  - [x] HU 9.2: Ranking de postulantes, línea de corte por cupo/presupuesto y confirmación final (2026-11-26)
- [x] **RF-10**: Resolución de empates y casos límite / Lista de espera (Microservicio POS)
  - [x] HU 10.1: Resolución de empates y casos límite con justificación obligatoria (2026-11-26)
  - [x] HU 10.2: Gestión de lista de espera y reasignación por vacante (2026-11-27)
- [ ] **RF-31**: Comunicación al comité evaluador (Microservicio PLT)
- [x] **RF-39**: Registro de conflictos de interés (Microservicio POS)
  - [x] HU 39.1: Declaración de conflicto de interés por parte del evaluador (2026-11-29)
  - [x] HU 39.2: Declaración de conflicto de interés por parte del coordinador de programa (2026-11-29)
- [ ] **RF-40**: Panel de indicadores para dirección en tiempo real (Microservicio AUD)

---

## 👥 Integrante 3 (Programas, Fondos, Donantes y Otorgamiento)

- [x] **RF-11**: Registro y configuración de programas de becas (Microservicio PRG)
- [x] **RF-12**: Gestión de presupuesto y disponibilidad de cupos (Microservicio PRG)
- [x] **RF-13**: Alta y gestión de donantes / aportes (Microservicio PRG)
- [x] **RF-14**: Convenios con universidades aliadas y aranceles (Microservicio PRG)
- [ ] **RF-15**: Emisión de carta de otorgamiento / Oferta (Microservicio BEC; flujo base implementado, integraciones pendientes)
- [ ] **RF-16**: Aceptación o rechazo formal de la beca (Microservicio BEC; flujo base implementado, cierre de reserva pendiente)
- [x] **RF-17**: Firma de compromiso del becario (Microservicio BEC)
- [ ] **RF-18**: Historial de becas por persona (Microservicio AUD / BEC)

---

## 👥 Integrante 4 (Desembolsos, Pagos y Seguimiento Académico)

- [ ] **RF-19**: Programación de calendarios de desembolsos (Microservicio BEC)
- [ ] **RF-20**: Registro y confirmación de pagos con OTP (Microservicio BEC)
- [ ] **RF-21**: Suspensión temporal de desembolsos (Microservicio BEC)
- [ ] **RF-22**: Revocación definitiva de una beca (Microservicio BEC)
- [ ] **RF-23**: Reporte de estado financiero por programa (Microservicio PRG / AUD)
- [ ] **RF-24**: Registro de reportes académicos periódicos (Microservicio BEC)
- [ ] **RF-25**: Evaluación de cumplimiento de condiciones de permanencia (Microservicio BEC)
- [ ] **RF-26**: Solicitud y evaluación de renovación / Cadena de becas (Microservicio BEC)

---

## 👥 Integrante 5 (Pausas, Auditoría, Reportería y Comunicaciones)

- [ ] **RF-27**: Solicitud de pausa o aplazamiento (Microservicio BEC)
- [ ] **RF-28**: Historial completo y consolidado del becario (Microservicio AUD)
- [ ] **RF-29**: Notificaciones automáticas de hitos clave (Microservicio PLT)
- [ ] **RF-30**: Recordatorios preventivos antes de un vencimiento (Microservicio PLT)
- [ ] **RF-33**: Reporte de impacto anonimizado para donantes (Microservicio AUD)
- [ ] **RF-34**: Reporte consolidado institucional (Microservicio AUD)
- [ ] **RF-35**: Trazabilidad inmutable y auditoría de decisiones (Microservicio AUD)
  - [x] HU-35A: Registro automático e inmutable de bitácora de decisiones (2026-12-02)
- [ ] **RF-36**: Exportación de paquetes para auditorías externas (Microservicio AUD)

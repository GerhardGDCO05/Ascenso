"use client";

import { textoVisible } from "@/lib/presentacion";

import { useState } from "react";
import Link from "next/link";
import { signIn } from "next-auth/react";
import { ApiProblemError } from "@/lib/api/problem-details";
import {
  consultarDesembolsos, programarCalendarioDesembolso, registrarEjecucionDesembolso,
  registrarIncidenciaDesembolso, resolverIncidenciaDesembolso, reintentarDesembolso,
} from "@/lib/api/ms-becas/desembolsos.service";

const becaId = "01a2baff-2511-7000-8000-000000000025";
const calendario = "01a2babb-dad0-7164-99ea-f4bdc3e706da";
const cuenta = "01a2baff-2514-7000-8000-000000000025";
const periodo = "44444444-4444-4444-8444-444444444444";
const clave = (paso: string) => ({ idempotencyKey: calendario + "-" + paso });

export default function PruebaLocal() {
  const [pasos, setPasos] = useState<string[]>([]);
  const [ocupado, setOcupado] = useState(false);
  if (process.env.NODE_ENV !== "development") return null;
  async function ejecutar() {
    if (ocupado || location.origin !== "http://localhost:3000" || window.top !== window) return;
    setOcupado(true);
    setPasos([]);
    const anotar = (s: string) => setPasos(prev => [...prev, s]);
    try {
      for (let paso = 0; paso < 12; paso++) {
        const { items } = await consultarDesembolsos({ becaId, tamanoPagina: 50 });
        const filas = items.filter(x => x.becaId === becaId && x.calendarioId === calendario && x.numeroCuota === 1);
        const vigentes = filas.filter(x => x.esVigente);
        const actual = vigentes[0];
        if (!actual || vigentes.length !== 1 || actual.codigoBeca !== "BECA-E2E-2026-25" ||
          actual.montoProgramado !== 1000 || actual.periodoAcademicoId !== periodo)
          throw Error("No se pudo verificar la cuota local de prueba.");
        anotar(actual.estado + " · Cuota " + actual.numeroCuota);
        if (actual.estado === "PAGADO_CONFIRMADO") return;
        if (paso === 0) {
          const fecha = "2026-02-15";
          try {
            await programarCalendarioDesembolso(becaId, { periodoAcademicoId: periodo,
              frecuencia: "MENSUAL", destinatario: "BECARIO", montoMaximoAprobadoPeriodo: 1001,
              fechaInicio: fecha, fechaFin: fecha, cuotas: [{ numeroCuota: 1, fechaProgramada: fecha, monto: 1001 }]
            }, clave("exceso"));
            throw Error("El servidor aceptó un importe excesivo. Prueba detenida.");
          } catch (e) {
            if (!(e instanceof ApiProblemError && e.status === 422 && e.codigo === "EXCEDE_OFERTA")) throw e;
            anotar("422 EXCEDE_OFERTA verificado");
          }
        }
        const anterior = filas.find(x => x.id === actual.desembolsoOrigenReintentoId);
        const fase = !actual.desembolsoOrigenReintentoId ? "FALLO" :
          anterior?.estado === "FALLIDO" ? "DEVOLUCION" : anterior?.estado === "DEVUELTO" ? "CONFIRMACION" : null;
        if (!fase) throw Error("No se pudo comprobar el intento anterior.");
        const ref = "REF-" + fase + "-025";
        if (actual.estado === "PROGRAMADO") {
          await registrarEjecucionDesembolso(calendario, 1, {
            monto: 1000, fechaEjecucion: new Date().toISOString().slice(0, 10), destinatario: "BECARIO",
            metodoPago: "TRANSFERENCIA_BANCARIA", datosPagoBecarioId: cuenta,
            cuentaDestinoCifrada: "", referenciaBancaria: ref,
          }, clave("ejecutar-" + actual.id));
        } else if (actual.referenciaBancaria !== ref || actual.montoEjecutado !== 1000) {
          throw Error("Referencia o importe distintos de la prueba.");
        } else if (actual.estado === "EN_PROCESO") {
          if (fase === "CONFIRMACION") {
            anotar("Listo para confirmar con OTP en Desembolsos. Busca " + actual.codigoBeca + ".");
            return;
          }
          await registrarIncidenciaDesembolso(calendario, 1, {
            estado: fase === "FALLO" ? "FALLIDO" : "DEVUELTO",
            motivo: "Prueba local de " + fase, observacionBanco: "Incidencia bancaria de prueba RF19",
          }, clave("incidencia-" + actual.id));
        } else if (actual.estado === "FALLIDO" || actual.estado === "DEVUELTO") {
          if (actual.incidenciaAbiertaId)
            await resolverIncidenciaDesembolso(calendario, 1, actual.incidenciaAbiertaId, clave("resolver-" + actual.id));
          else await reintentarDesembolso(calendario, 1, clave("reintento-" + actual.id));
        } else throw Error("Estado fuera del recorrido de prueba.");
      }
      throw Error("Límite de pasos alcanzado.");
    } catch (e) {
      anotar(e instanceof ApiProblemError ? textoVisible([e.status, e.codigo, e.message].join(" ")) : textoVisible(String(e), "Error de prueba"));
    } finally { setOcupado(false); }
  }
  return <main className="mx-auto max-w-3xl space-y-5 p-8">
    <h1 className="text-2xl font-bold">Prueba local · BECA-E2E-2026-25</h1>
    <p>Comprueba el límite de la oferta, registra un fallo y una devolución de prueba, resuelve ambas incidencias y prepara el tercer intento por 1.000 USD. La confirmación requiere tu OTP en Desembolsos.</p>
    <button disabled={ocupado} className="block text-blue-800 underline"
      onClick={() => void signIn("keycloak", { redirectTo: "/prueba-rf19-local" }, { prompt: "login", max_age: "0" })}>
      Volver a entrar con Keycloak y TOTP
    </button>
    <button disabled={ocupado} onClick={ejecutar} className="rounded-lg bg-orange-700 px-4 py-3 text-white">
      {ocupado ? "Ejecutando…" : "Ejecutar prueba local"}
    </button>
    <ol>{pasos.map((p,i) => <li key={i}>{p}</li>)}</ol>
    <Link className="underline" href="/becas/desembolsos">Ir a Desembolsos</Link>
  </main>;
}

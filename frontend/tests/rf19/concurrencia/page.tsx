"use client";

import { textoVisible } from "@/lib/presentacion";

import { useState, type FormEvent } from "react";
import { consultarDesembolsos, registrarEjecucionDesembolso, confirmarDesembolso } from "@/lib/api/ms-becas/desembolsos.service";
import { revocarBeca } from "@/lib/api/ms-becas/becas.service";
import { calcularHuellaConfirmacionDesembolso, calcularHuellaRevocacionBeca, solicitarAutorizacionOtp } from "@/lib/api/ms-plt/otp.service";
import { ApiProblemError } from "@/lib/api/problem-details";

const becaId = "01a2baff-2511-7000-8000-000000000026";
const calendario = "01a2bac0-6b83-77f4-9766-7b7b4254d4fa";
const cuota = "01a2bac0-6b83-7eaf-880f-2c284f52d8e2";
const referencia = "REF-CONCURRENCIA-026";
const justificacion = "Prueba local RF19 de concurrencia entre revocación y confirmación de pago";
const local = () => location.origin === "http://localhost:3000" && window.top === window;
const error = (e: unknown) => e instanceof ApiProblemError ? textoVisible([e.status, e.codigo, e.message].join(" ")) : "Error de prueba";

async function leer() {
  const { items } = await consultarDesembolsos({ becaId });
  const d = items.find(x => x.id === cuota && x.calendarioId === calendario && x.becaId === becaId &&
    x.codigoBeca === "BECA-E2E-2026-26" && x.esVigente && x.numeroCuota === 1 && x.montoProgramado === 1000);
  if (!d) throw Error("Cuota no verificada");
  return d;
}

export default function Concurrencia() {
  const [ids, guardar] = useState<{ pago: string; revocacion: string }>();
  const [mensaje, informar] = useState("");
  const [ocupado, bloquear] = useState(false);
  if (process.env.NODE_ENV !== "development") return null;
  async function preparar() {
    if (!local() || ocupado) return;
    bloquear(true);
    try {
      if ((await leer()).estado === "PROGRAMADO") {
        await registrarEjecucionDesembolso(calendario, 1, {
          monto: 1000, fechaEjecucion: new Date().toISOString().slice(0,10), destinatario: "BECARIO",
          metodoPago: "TRANSFERENCIA_BANCARIA", datosPagoBecarioId: "01a2baff-2514-7000-8000-000000000026",
          cuentaDestinoCifrada: "", referenciaBancaria: referencia,
        }, { idempotencyKey: calendario + "-ejecucion" });
      }
      const d = await leer();
      if (d.estado !== "EN_PROCESO" || d.referenciaBancaria !== referencia || d.montoEjecutado !== 1000) {
        informar("No se solicitaron códigos. Estado actual " + d.estado);
        return;
      }
      const pago = await solicitarAutorizacionOtp({ operacion: "CONFIRMAR_DESEMBOLSO", recursoTipo: "DESEMBOLSO",
        recursoId: cuota, huellaPayload: await calcularHuellaConfirmacionDesembolso(cuota,1000,referencia) });
      const revocacion = await solicitarAutorizacionOtp({ operacion: "REVOCAR_BECA", recursoTipo: "BECA",
        recursoId: becaId, huellaPayload: await calcularHuellaRevocacionBeca(becaId,justificacion) });
      guardar({ pago: pago.autorizacionOtpId, revocacion: revocacion.autorizacionOtpId });
      informar("Consulta los dos correos más recientes en Mailpit.");
    } catch (e) { informar(error(e)); } finally { bloquear(false); }
  }
  async function enviar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!local() || ocupado || !ids) return;
    const datos = new FormData(event.currentTarget);
    event.currentTarget.reset();
    bloquear(true);
    guardar(undefined);
    const resultados = await Promise.allSettled([
      revocarBeca(becaId, { justificacion, codigoOtp: String(datos.get("revocacion")) },
        { autorizacionOtpId: ids.revocacion, idempotencyKey: calendario + "-revocar" }),
      confirmarDesembolso(calendario, 1, { codigoOtp: String(datos.get("pago")) },
        { autorizacionOtpId: ids.pago, idempotencyKey: calendario + "-confirmar" }),
    ]);
    informar(resultados.map((r,i) => (i ? "Pago " : "Revocación ") +
      (r.status === "fulfilled" ? "aceptado" : error(r.reason))).join(" · "));
  }
  return <main className="mx-auto max-w-2xl space-y-5 p-8">
    <h1 className="text-2xl font-bold">Concurrencia · BECA-E2E-2026-26</h1>
    <p>Solo datos de prueba. Se registrará una ejecución de 1.000 USD y se solicitarán dos códigos. Al enviarlos se intentará revocar esta beca y confirmar su cuota a la vez.</p>
    <button className="rounded bg-orange-700 p-3 text-white" disabled={ocupado || !!ids} onClick={preparar}>Preparar prueba y solicitar códigos</button>
    <p role="status">{mensaje}</p>
    {ids && <form onSubmit={enviar} className="space-y-4">
      <a href="http://localhost:8025" target="_blank" rel="noreferrer" className="underline">Abrir Mailpit</a>
      {["pago","revocacion"].map(nombre => <label key={nombre} className="block">
        {nombre === "pago" ? "CONFIRMAR_DESEMBOLSO" : "REVOCAR_BECA"}
        <input className="block border p-2" name={nombre} type="password" autoComplete="off" inputMode="numeric" required pattern="[0-9]{6}" maxLength={6}/>
      </label>)}
      <button className="rounded bg-orange-700 p-3 text-white" disabled={ocupado}>Enviar ambas operaciones de prueba</button>
    </form>}
  </main>;
}

import { HeartHandshake } from "lucide-react";

export default function DonantesPage() {
  return (
    <section className="mx-auto max-w-5xl space-y-6">
      <div className="flex items-start gap-3">
        <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-teal-50 text-teal-700">
          <HeartHandshake className="h-5 w-5" />
        </div>
        <div>
          <span className="inline-block rounded bg-teal-100 px-2 py-0.5 text-xs font-semibold text-teal-800">
            FR-13 · MS-PRG
          </span>
          <h1 className="mt-1 text-2xl font-semibold text-slate-900">Donantes y Aportes</h1>
          <p className="mt-1 text-sm text-slate-600">
            Gestión del catálogo de donantes, registro de aportes financieros y carga de comprobantes
            inmutables en Firebase Storage.
          </p>
        </div>
      </div>

      <div className="rounded-lg border border-dashed border-slate-300 bg-white p-8 text-center">
        <p className="text-sm font-medium text-slate-800">
          Vista base lista para integrar las pantallas de Google Stitch
        </p>
        <p className="mt-1 text-xs text-slate-500">
          Endpoint preparado vía proxy BFF: <code>/api/proxy/prg/api/v1/donantes</code> · Storage:{" "}
          <code>donantes/:donanteId/aportes/:uuid.:ext</code>
        </p>
      </div>
    </section>
  );
}

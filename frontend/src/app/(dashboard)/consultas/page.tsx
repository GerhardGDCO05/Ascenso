"use client";

import { idDeRuta } from "@/lib/referencia-ruta";
import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { useSession } from "next-auth/react";
import { ShieldAlert } from "lucide-react";
import { ConsultasView } from "@/components/consultas/consultas-view";
import { Skeleton } from "@/components/ui/skeleton";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";
import type { TipoReferenciaConsultaCodigo } from "@/lib/api/ms-plt/types";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

const PERMISOS_ATENCION_EQUIPO = [
  "mensajeria:atender_postulaciones",
  "mensajeria:atender_becas",
] as const;

function ConsultasPageContent() {
  const { data: session, status } = useSession();
  const searchParams = useSearchParams();

  if (status === "loading") {
    return (
      <div className="mx-auto max-w-[1380px] space-y-5">
        <Skeleton className="h-12 w-72" />
        <Skeleton className="h-[600px] rounded-xl" />
      </div>
    );
  }

  const roles = session?.user?.roles ?? [];
  const permissions = session?.user?.permissions ?? [];
  const rolesFuncionales = obtenerRolesFuncionales(roles);

  const puedeAtenderEquipo = tieneAlgunPermiso(permissions, PERMISOS_ATENCION_EQUIPO);
  const esRolExterno = rolesFuncionales.some((rol) => {
    const r = rol.trim().toUpperCase();
    return r === "POSTULANTE" || r === "BECARIO";
  });
  const puedeUsarSolicitante =
    esRolExterno || tienePermiso(permissions, "postulaciones:leer_propias");

  if (!puedeAtenderEquipo && !puedeUsarSolicitante) {
    return (
      <div className="mx-auto max-w-2xl rounded-xl border border-[#E2E8F0] bg-white p-8 text-center shadow-xs">
        <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[#FFF7ED] text-[#EA580C]">
          <ShieldAlert className="h-6 w-6" />
        </span>
        <h1 className="mt-4 font-display text-xl font-semibold text-[#0F172A]">
          Acceso restringido
        </h1>
        <p className="mt-2 text-sm text-[#475569]">
          Tu cuenta no tiene habilitada la atención de consultas ni un perfil de postulante o
          becario activo. Si necesitas acceso, solicita la actualización de tus funciones al
          administrador de la plataforma.
        </p>
      </div>
    );
  }

  const abrirModalNuevaInicial = searchParams.get("nueva") === "1";
  const tipoParam = searchParams.get("tipo")?.toUpperCase();
  const tipoInicial: TipoReferenciaConsultaCodigo =
    tipoParam === "BECA" ? "BECA" : "POSTULACION";
  const referenciaIdInicial = idDeRuta(searchParams.get("referenciaId"));

  return (
    <ConsultasView
      modo={puedeAtenderEquipo ? "equipo" : "solicitante"}
      usuarioActualId={session?.user?.id}
      abrirModalNuevaInicial={abrirModalNuevaInicial}
      tipoInicial={tipoInicial}
      referenciaIdInicial={referenciaIdInicial}
    />
  );
}

export default function ConsultasPage() {
  return (
    <Suspense
      fallback={
        <div className="mx-auto max-w-[1380px] space-y-5">
          <Skeleton className="h-12 w-72" />
          <Skeleton className="h-[600px] rounded-xl" />
        </div>
      }
    >
      <ConsultasPageContent />
    </Suspense>
  );
}

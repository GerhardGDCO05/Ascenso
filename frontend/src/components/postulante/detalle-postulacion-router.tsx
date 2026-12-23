"use client";

import { useEffect, useState } from "react";
import Link from "next/link";
import { ArrowLeft } from "lucide-react";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerMiBorrador } from "@/lib/api/ms-pos/borradores.service";
import { obtenerMiPostulacion } from "@/lib/api/ms-pos/postulaciones-propias.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import { BorradorPostulacionView } from "@/components/postulante/borrador-postulacion-view";
import { ExpedientePostulacionView } from "@/components/postulante/expediente-postulacion-view";

interface DetallePostulacionRouterProps {
  id: string;
  origen?: string;
}

type ModoDetalle = "cargando" | "borrador" | "expediente" | "error";

export function DetallePostulacionRouter({ id, origen }: DetallePostulacionRouterProps) {
  const [modo, setModo] = useState<ModoDetalle>(
    origen === "borrador" ? "borrador" : "cargando",
  );
  const [errorVista, setErrorVista] = useState<unknown>(null);

  useEffect(() => {
    if (origen === "borrador") {
      setModo("borrador");
      return;
    }

    let cancelado = false;

    async function resolverModo() {
      setModo("cargando");
      setErrorVista(null);

      try {
        await obtenerMiPostulacion(id);
        if (!cancelado) setModo("expediente");
        return;
      } catch (errorPost) {
        const es404 = errorPost instanceof ApiProblemError && errorPost.status === 404;
        if (!es404) {
          if (!cancelado) {
            setErrorVista(errorPost);
            setModo("error");
          }
          return;
        }
      }

      try {
        await obtenerMiBorrador(id);
        if (!cancelado) setModo("borrador");
      } catch (errorBorrador) {
        if (!cancelado) {
          setErrorVista(errorBorrador);
          setModo("error");
        }
      }
    }

    void resolverModo();
    return () => {
      cancelado = true;
    };
  }, [id, origen]);

  if (modo === "borrador") {
    return <BorradorPostulacionView borradorId={id} />;
  }

  if (modo === "expediente") {
    return <ExpedientePostulacionView postulacionId={id} />;
  }

  if (modo === "error") {
    return (
      <div className="mx-auto max-w-[1140px] space-y-5">
        <Link
          href="/mis-postulaciones"
          className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#64748B] hover:text-[#0F172A]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          <span>Volver a Mis Postulaciones</span>
        </Link>
        <ProblemAlert
          error={humanizarErrorServidor(errorVista, new Map())}
          ocultarMetadatosTecnicos
        />
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <Skeleton className="h-5 w-48" />
      <Skeleton className="h-14 w-96" />
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
        <Skeleton className="h-80 rounded-xl" />
        <Skeleton className="h-72 rounded-xl" />
      </div>
    </div>
  );
}

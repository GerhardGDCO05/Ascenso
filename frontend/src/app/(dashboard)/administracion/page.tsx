import { redirect } from "next/navigation";
import { auth } from "@/auth";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

export default async function AdministracionIndexPage() {
  const session = await auth();
  const permisos = session?.user?.permissions ?? [];

  if (tieneAlgunPermiso(permisos, ["calendario:gestionar", "calendario:activar_periodo"])) {
    redirect("/administracion/calendario");
  }
  if (tienePermiso(permisos, "roles:gestionar")) {
    redirect("/administracion/roles");
  }
  if (tienePermiso(permisos, "usuarios:asignar_roles")) {
    redirect("/administracion/usuarios");
  }
  if (tienePermiso(permisos, "mensajeria:atender_postulaciones")) {
    redirect("/administracion/recordatorios");
  }

  redirect("/donantes");
}

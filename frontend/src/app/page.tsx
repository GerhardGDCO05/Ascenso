import { redirect } from "next/navigation";
import { auth } from "@/auth";
import {
  esSesionExclusivamenteExterna,
  resolverRutaInicioExterna,
} from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

export default async function HomePage() {
  const session = await auth();
  const rolesFuncionales = obtenerRolesFuncionales(session?.user?.roles ?? []);
  const permissions = session?.user?.permissions ?? [];

  if (esSesionExclusivamenteExterna(rolesFuncionales, permissions)) {
    redirect(resolverRutaInicioExterna(rolesFuncionales));
  }

  redirect("/programas");
}

import { Suspense } from "react";
import { MisBecasView } from "@/components/becas/mis-becas-view";
import { Skeleton } from "@/components/ui/skeleton";

export default function MisBecasPage() {
  return (
    <Suspense
      fallback={
        <div className="space-y-6">
          <Skeleton className="h-16 w-72 rounded-xl" />
          <Skeleton className="h-64 w-full rounded-2xl" />
          <Skeleton className="h-44 w-full rounded-2xl" />
        </div>
      }
    >
      <MisBecasView />
    </Suspense>
  );
}

import type { ReactNode } from "react";
import Workspace from "@/components/campus/Workspace";

export default function DashboardLayout({ children }: { children: ReactNode }) {
  return <Workspace>{children}</Workspace>;
}

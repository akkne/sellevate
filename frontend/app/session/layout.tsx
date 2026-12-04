import type { ReactNode } from "react";

export default function SessionLayout({ children }: { children: ReactNode }) {
    return <div className="screen-scale">{children}</div>;
}

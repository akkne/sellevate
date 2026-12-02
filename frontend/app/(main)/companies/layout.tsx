import type { ReactNode } from "react";

export default function CompaniesLayout({ children }: { children: ReactNode }) {
    return (
        <div className="pt-5 [&_.animate-pulse]:max-w-full [zoom:1.18] md:pt-7 md:[zoom:1.3]">
            {children}
        </div>
    );
}

"use client";

import Link from "next/link";
import type { ComponentProps } from "react";

type QueryLinkProps = Omit<ComponentProps<typeof Link>, "href" | "onNavigate"> & { href: string };

export function QueryLink({ href, ...props }: QueryLinkProps) {
    return <Link {...props} href={href} onNavigate={event => {
        const url = new URL(href, window.location.href);
        if (url.pathname === window.location.pathname && url.search !== window.location.search) {
            event.preventDefault();
            window.history.pushState(null, "", href);
        }
    }} />;
}

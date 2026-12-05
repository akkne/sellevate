"use client";

import Image from "next/image";
import Link from "next/link";
import { useContext } from "react";
import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { Icon } from "@/shared/components/icon";
import { PageHeader, type PageHeaderProps } from "@/shared/components/page-header";
import { ManagementPresentation } from "../hooks/management-presentation";
import { printColors } from "../lib/management-sections";

export function WorkspacePageHeader(props: PageHeaderProps) {
    const print = useContext(ManagementPresentation);
    const text = useInterfaceText();
    if (!print) return <PageHeader {...props} />;

    const { title, subtitle, action, backHref, backLabel, className = "" } = props;
    return (
        <header className={`mb-5 overflow-hidden rounded-[18px] border border-studio-rule bg-surface sm:rounded-[22px] ${className}`}>
            <div className={`studio-print relative isolate flex min-h-29 items-end sm:min-h-37 lg:min-h-42 ${printColors[print]}`}>
                <div className="studio-cut pointer-events-none absolute inset-y-0 right-0 -z-10 w-[28%] sm:w-[34%]">
                    <Image src={`/team/prints/${print}.webp`} alt="" fill sizes="(max-width: 767px) 28vw, 430px" loading="eager" className="object-cover object-center" />
                </div>
                <div className="w-[75%] min-w-0 px-4 py-5 sm:w-[67%] sm:px-7 sm:py-6 lg:px-8">
                    {backHref && <Link href={backHref} className="mb-2 inline-flex min-h-8 max-w-full items-center gap-2 rounded-md text-xs font-bold underline-offset-4 hover:underline focus-visible:outline-current!">
                        <Icon name="arrow-left" size={15} className="shrink-0" />
                        <span className="[overflow-wrap:anywhere]">{backLabel ?? text("Назад", "Back")}</span>
                    </Link>}
                    <h1 className="text-[clamp(1.85rem,4vw,3.85rem)] leading-[.98] font-extrabold tracking-[-.045em] text-balance [overflow-wrap:anywhere]">{title}</h1>
                </div>
            </div>
            {(subtitle || action) && <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 px-4 py-3.5 sm:px-7 lg:px-8">
                {subtitle && <p className="min-w-0 max-w-[72ch] flex-[1_1_22rem] text-sm leading-relaxed text-ink-secondary [overflow-wrap:anywhere]">{subtitle}</p>}
                {action && <div className="flex max-w-full flex-wrap items-center gap-2">{action}</div>}
            </div>}
        </header>
    );
}

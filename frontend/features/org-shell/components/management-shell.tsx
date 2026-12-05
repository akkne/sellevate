"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { InterfaceLanguage } from "@/shared/hooks/use-interface-text";
import { Icon } from "@/shared/components/icon";
import { useTeamCopy } from "@/features/team/hooks/use-team-copy";
import { ORGANIZATION_NAVIGATION_ITEMS, type OrganizationNavigationItem } from "../constants/navigation";
import { ManagementPresentation } from "../hooks/management-presentation";
import { managementHref, managementPrint, managementSection } from "../lib/management-sections";

function SectionMenu({ active, english }: { active: OrganizationNavigationItem; english: boolean }) {
    const [open, setOpen] = useState(false);
    const menu = useRef<HTMLDivElement>(null);
    const trigger = useRef<HTMLButtonElement>(null);
    const label = english ? "Management sections" : "Разделы управления";

    useEffect(() => {
        if (!open) return;
        function dismiss(event: PointerEvent) {
            if (event.target instanceof Node && !menu.current?.contains(event.target)) setOpen(false);
        }
        function escape(event: KeyboardEvent) {
            if (event.key === "Escape") {
                setOpen(false);
                trigger.current?.focus();
            }
        }
        document.addEventListener("pointerdown", dismiss);
        document.addEventListener("keydown", escape);
        return () => {
            document.removeEventListener("pointerdown", dismiss);
            document.removeEventListener("keydown", escape);
        };
    }, [open]);

    return <div ref={menu} onBlur={event => {
        if (event.relatedTarget instanceof Node && !event.currentTarget.contains(event.relatedTarget)) setOpen(false);
    }}>
        <button ref={trigger} type="button" aria-expanded={open} aria-controls="team-management-sections"
            onClick={() => setOpen(!open)}
            className="inline-flex min-h-10 cursor-pointer items-center gap-2 rounded-full bg-ink px-3.5 text-xs font-bold text-surface focus-visible:outline-team-ink! sm:text-sm">
            <Icon name="grid" size={15} />{label}<Icon name={open ? "chevron-up" : "chevron-down"} size={14} />
        </button>
        <nav id="team-management-sections" aria-label={label} hidden={!open}
            className="absolute inset-x-0 top-full z-30 mt-1 rounded-2xl border border-studio-rule bg-surface p-2 shadow-[var(--sh-3)] sm:left-auto sm:w-[32rem]">
            <div className="grid gap-1 min-[400px]:grid-cols-2 sm:grid-cols-3">
                {ORGANIZATION_NAVIGATION_ITEMS.map(item => (
                    <Link key={item.href} href={managementHref(item.href)} aria-current={active === item ? "location" : undefined}
                        onClick={() => setOpen(false)}
                        className={`flex min-h-10 items-center gap-2 rounded-lg px-3 py-2 text-sm leading-tight font-bold focus-visible:outline-team-ink! ${active === item ? "bg-studio-lime text-studio-ink" : "text-ink hover:bg-team-wash"}`}>
                        <Icon name={item.icon} size={16} className="shrink-0" />{english ? item.englishLabel : item.label}
                    </Link>
                ))}
            </div>
        </nav>
    </div>;
}

export function ManagementShell({ children }: { children: ReactNode }) {
    const pathname = usePathname();
    const t = useTeamCopy();
    const active = managementSection(pathname);
    const english = t.locale.startsWith("en");

    return <ManagementPresentation.Provider value={managementPrint(pathname, active.print)}>
        <InterfaceLanguage.Provider value={english ? "en" : "ru"}>
            <div lang={t.locale} className="mx-auto max-w-[76rem] px-3.5 pt-3 pb-7 text-ink sm:px-6 sm:pt-4 xl:px-9">
                <div className="relative z-10 mb-3 flex items-center justify-between gap-2">
                    <Link href="/team" className="inline-flex min-h-10 min-w-0 items-center gap-2 rounded-lg text-sm font-bold text-ink-secondary hover:text-team-ink focus-visible:outline-team-ink!">
                        <Icon name="arrow-left" size={16} className="shrink-0" />{t.myTeam}
                    </Link>
                    <SectionMenu key={pathname} active={active} english={english} />
                </div>
                <div className="studio-body min-w-0">{children}</div>
            </div>
        </InterfaceLanguage.Provider>
    </ManagementPresentation.Provider>;
}

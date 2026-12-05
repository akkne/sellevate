import Link from "next/link";
import { Icon, type IconName } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";

export function TeamQueryState({ loading, failed, retry }: { loading: boolean; failed: boolean; retry: () => void }) {
    const t = useTeamCopy();
    if (failed) return (
        <div role="alert" className="mt-3 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-ink-2">
            <span className="inline-flex items-center gap-2"><Icon name="warning" size={16} className="text-heart" />{t.error}</span>
            <button type="button" onClick={retry} className="min-h-10 cursor-pointer font-bold text-team-ink underline underline-offset-4 focus-visible:outline-team-ink!">{t.retry}</button>
        </div>
    );
    if (loading) return <p role="status" className="py-4 text-sm text-ink-3">{t.loading}</p>;
    return null;
}

export function TeamLink({ href, icon, children }: { href: string; icon: IconName; children: React.ReactNode }) {
    return (
        <Link href={href} className="group flex min-h-12 items-center gap-3 rounded-xl px-2 py-2 text-sm font-bold text-ink hover:bg-team-wash focus-visible:outline-team-ink!">
            <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-team-wash text-team-ink">
                <Icon name={icon} size={17} />
            </span>
            <span className="min-w-0 flex-1 [overflow-wrap:anywhere]">{children}</span>
            <Icon name="chevron-right" size={15} className="shrink-0 text-ink-3 group-hover:text-team-ink" />
        </Link>
    );
}

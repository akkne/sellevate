import Link from "next/link";
import { Icon, type IconName } from "@/shared/components/icon";
import { useTeamCopy } from "../hooks/use-team-copy";

export function TeamQueryState({ loading, failed, retry }: { loading: boolean; failed: boolean; retry: () => void }) {
    const t = useTeamCopy();
    if (failed) return <p role="alert" className="py-3 text-sm text-bad">{t.error} <button type="button" onClick={retry} className="ml-1 cursor-pointer underline">{t.retry}</button></p>;
    if (loading) return <p role="status" className="py-3 text-sm text-ink-3">{t.loading}</p>;
    return null;
}

export function TeamLink({ href, icon, children }: { href: string; icon: IconName; children: React.ReactNode }) {
    return (
        <Link href={href} className="group flex min-h-12 items-center gap-3 rounded-xl px-2 font-semibold text-ink hover:bg-surface-3 focus-visible:outline-primary">
            <Icon name={icon} size={19} className="text-ink-3" />
            <span className="flex-1">{children}</span>
            <Icon name="chevron-right" size={16} className="text-ink-3 group-hover:text-primary-ink" />
        </Link>
    );
}

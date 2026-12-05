"use client";

import Link from "next/link";
import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import Image from "next/image";
import { useContext } from "react";
import { Icon } from "@/shared/components/icon";
import { ManagementPresentation } from "@/features/org-shell/hooks/management-presentation";
import type { ManagementPrint } from "@/features/org-shell/constants/navigation";
import { Card } from "@/shared/components/card";
import { Skeleton } from "@/shared/components/skeleton";
import type { QueueCardCopy } from "@/features/org-content-generation/utils/queue-copy";

interface ContentQueueCardProps {
    print: ManagementPrint;
    title: string;
    copy: QueueCardCopy;
    actionLabel: string;
    actionHref: string;
    isLoading: boolean;
    /** True when this queue's own count could not be read — the card stays, the numbers go. */
    hasCountFailure: boolean;
}

const COUNT_UNAVAILABLE_LABEL = "Не удалось прочитать очередь — цифры сейчас неизвестны.";

/**
 * One of O9's three queues.
 *
 * An empty queue explains the section instead of printing a zero: «0 ждёт проверки» tells a РОП
 * opening this page for the first time nothing at all, and the sentence about what would appear
 * there is the entire value of the card. A queue whose count failed to load says exactly that,
 * rather than showing a zero it did not measure.
 */
export function ContentQueueCard({
    print,
    title,
    copy,
    actionLabel,
    actionHref,
    isLoading,
    hasCountFailure,
}: ContentQueueCardProps) {
    const text = useInterfaceText();
    const presentation = useContext(ManagementPresentation);
    return (
        <Card padding={20} className="flex flex-col">
            {presentation && <div className="relative -mx-5 -mt-5 mb-4 h-20 overflow-hidden rounded-t-[calc(var(--r-lg)-1px)] sm:h-24">
                <Image src={`/team/prints/${print}.webp`} alt="" fill sizes="(max-width: 767px) 90vw, 350px" className="object-cover" />
            </div>}
            <h2 className="text-xs font-medium uppercase tracking-wide text-ink-3">{title}</h2>

            <div className="mt-3 flex-1">
                {isLoading && <Skeleton height={44} rounded={10} />}

                {!isLoading && hasCountFailure && (
                    <p className="text-sm text-ink-3">{text(COUNT_UNAVAILABLE_LABEL, "Couldn’t load the queue count.")}</p>
                )}

                {!isLoading && !hasCountFailure && copy.lines.length > 0 && (
                    <ul className="flex flex-col gap-1">
                        {copy.lines.map((line) => (
                            <li key={line} className="mono text-sm text-ink">
                                {line}
                            </li>
                        ))}
                    </ul>
                )}

                {!isLoading && !hasCountFailure && copy.lines.length === 0 && (
                    <p className="text-sm text-ink-3">{copy.emptyDescription}</p>
                )}
            </div>

            <div className="mt-5">
                <Link href={actionHref} className="inline-flex min-h-10 items-center gap-2 rounded-sm text-sm font-bold text-team-ink hover:underline">
                    {actionLabel}<Icon name="chevron-right" size={15} className="shrink-0" />
                </Link>
            </div>
        </Card>
    );
}

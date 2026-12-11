"use client";

import Link from "next/link";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import { FeedbackTextPreview } from "@/shared/components/feedback-html";
import type { DialogSessionSummary } from "@/features/org-dialogs/hooks/use-dialog-sessions";
import { formatDialogMoment, formatDialogMomentInFull } from "@/features/org-dialogs/lib/format-dialog-moment";
import { formatPanelScore, resolvePanelScoreTone, toPanelScore } from "@/features/org-dialogs/lib/dialog-score";
import { resolveMemberLabel } from "@/features/org-dialogs/lib/team-member-labels";

interface DialogSessionListProps {
    sessions: DialogSessionSummary[];
    memberNamesByUserId: Map<string, string>;
}

const scoreStyles = {
    bad: "bg-bad-soft text-bad",
    warn: "bg-warn-soft text-ink",
    good: "bg-good-soft text-good",
    neutral: "bg-bg-2 text-ink-3",
};

export function DialogSessionList({ sessions, memberNamesByUserId }: DialogSessionListProps) {
    const workspace = useOrganizationWorkspace();
    return (
        <div className="overflow-hidden rounded-2xl border border-line bg-surface">
            <table className="w-full table-fixed text-left text-sm">
                <caption className="sr-only">Практики команды, сначала новые</caption>
                <thead className="border-b border-line bg-bg-2 text-xs text-ink-3">
                    <tr>
                        <th scope="col" className="px-4 py-3 font-medium">Практика</th>
                        <th scope="col" className="hidden w-[21%] px-3 font-medium md:table-cell">Менеджер</th>
                        <th scope="col" className="w-20 px-2 text-center font-medium sm:w-24">Оценка</th>
                        <th scope="col" className="hidden w-28 px-3 font-medium sm:table-cell">Дата</th>
                    </tr>
                </thead>
                <tbody className="divide-y divide-line">
                    {sessions.map((session) => {
                        const score = toPanelScore(session.score);
                        const manager = resolveMemberLabel(session.userId, memberNamesByUserId);
                        const title = session.modeTitle ?? "Сценарий недоступен";
                        const date = formatDialogMoment(session.createdAt);
                        return (
                            <tr key={session.id} className="relative hover:bg-bg-2 focus-within:bg-bg-2">
                                <td className="px-4 py-3.5">
                                    <Link
                                        href={`${workspace}/dialogs/${encodeURIComponent(session.id)}`}
                                        className="font-semibold text-ink after:absolute after:inset-0 focus-visible:after:outline-2 focus-visible:after:-outline-offset-2 focus-visible:after:outline-primary"
                                        aria-label={`Открыть разговор «${title}», ${manager}, ${formatDialogMomentInFull(session.createdAt)}`}
                                    >{title}</Link>
                                    {session.feedbackSummary && (
                                        <p className="mt-1 line-clamp-2 text-xs leading-relaxed text-ink-3 empty:hidden">
                                            <FeedbackTextPreview html={session.feedbackSummary} />
                                        </p>
                                    )}
                                    <div className="mt-1.5 flex flex-wrap items-baseline gap-x-3 gap-y-1 text-xs text-ink-3">
                                        <span className="font-medium md:hidden">{manager}</span>
                                        <time dateTime={session.createdAt} className="sm:hidden">{date}</time>
                                        <span>Реплик: {session.messageCount}</span>
                                        {session.assignmentId && (
                                            <Link href={`${workspace}/assignments/${session.assignmentId}`} className="relative text-primary-ink underline underline-offset-2">
                                                По заданию
                                            </Link>
                                        )}
                                    </div>
                                </td>
                                <td className="hidden break-words px-3 text-ink-2 md:table-cell">{manager}</td>
                                <td className="px-2 text-center">
                                    <span className={`inline-flex min-w-10 justify-center rounded-lg px-2 py-1 font-bold tabular-nums ${scoreStyles[resolvePanelScoreTone(score)]}`}>
                                        {formatPanelScore(score)}
                                    </span>
                                </td>
                                <td className="hidden px-3 text-xs text-ink-3 sm:table-cell">
                                    <time dateTime={session.createdAt} title={formatDialogMomentInFull(session.createdAt)}>{date}</time>
                                </td>
                            </tr>
                        );
                    })}
                </tbody>
            </table>
        </div>
    );
}

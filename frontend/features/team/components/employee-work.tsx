import { Icon } from "@/shared/components/icon";
import { describeCompletionRule, useActiveAssignments } from "@/features/assignments/hooks/use-assignments";
import { assignmentItemHref } from "@/features/assignments/utils/item-link";
import { useTeamCopy } from "../hooks/use-team-copy";
import { TeamLink, TeamQueryState } from "./team-section";

export function EmployeeWork() {
    const t = useTeamCopy();
    const work = useActiveAssignments();
    return (
        <div className="min-w-0 space-y-8">
            <section>
                <h2 className="mb-4 text-2xl font-bold tracking-tight">{t.homework}</h2>
                <TeamQueryState loading={work.isPending} failed={work.isError} retry={() => void work.refetch()} />
                {work.data?.length === 0 && (
                    <div className="rounded-2xl bg-primary-soft p-6 text-primary-ink">
                        <Icon name="check" size={24} /><h3 className="mt-4 text-xl font-bold">{t.noHomework}</h3>
                        <p className="mt-1 text-sm">{t.noHomeworkHint}</p>
                    </div>
                )}
                <div className="space-y-4">
                    {work.data?.map(assignment => (
                        <article key={assignment.id} className="overflow-hidden rounded-2xl border border-line bg-surface">
                            <div className="bg-primary-soft p-5 text-primary-ink sm:p-6">
                                <div className="flex flex-wrap items-center justify-between gap-2 text-sm font-semibold">
                                    <span className="flex items-center gap-2"><Icon name="book" size={16} />
                                        {assignment.status === "failed_threshold" ? t.threshold : assignment.status === "in_progress" ? t.started : t.assigned}
                                    </span>
                                    <span>{assignment.deadline ? `${Date.parse(assignment.deadline) < work.dataUpdatedAt ? t.late : t.due} · ${new Date(assignment.deadline).toLocaleDateString(t.locale, { month: "short", day: "numeric" })}` : t.noDeadline}</span>
                                </div>
                                <h3 className="mt-5 break-words text-2xl font-bold tracking-tight sm:text-3xl">{assignment.title}</h3>
                                {assignment.goal && <p className="mt-2 text-sm leading-relaxed">{assignment.goal}</p>}
                            </div>
                            {describeCompletionRule(assignment.completionRule, t.locale) && <p className="flex items-start gap-2 px-5 pt-4 text-sm text-ink-2 sm:px-6">
                                <Icon name="target" size={16} className="mt-0.5 shrink-0" />
                                {describeCompletionRule(assignment.completionRule, t.locale)}
                            </p>}
                            <ul className="divide-y divide-line px-5 sm:px-6">
                                {assignment.content.map(item => {
                                    const href = assignmentItemHref(item);
                                    const label = item.title || t.content[item.kind];
                                    return <li key={`${item.kind}-${item.reference}`}>{href
                                        ? <TeamLink href={href} icon="arrow-right">{label}</TeamLink>
                                        : <span className="block py-3 text-ink-3">{label}</span>}</li>;
                                })}
                            </ul>
                            {assignment.attemptCount > 0 && <p className="border-t border-line px-5 py-3 text-sm text-ink-3">
                                {t.attempts} · {assignment.attemptCount}{assignment.bestScore !== null && ` · ${t.best} ${assignment.bestScore}`}
                            </p>}
                        </article>
                    ))}
                </div>
            </section>
            <section>
                <h2 className="mb-2 text-xl font-bold tracking-tight">{t.training}</h2>
                <TeamLink href="/tree" icon="compass">{t.course}</TeamLink>
                <TeamLink href="/dialog-reviews" icon="message">{t.reviews}</TeamLink>
            </section>
        </div>
    );
}

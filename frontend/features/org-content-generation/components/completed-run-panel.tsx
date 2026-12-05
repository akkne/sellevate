"use client";

import { useInterfaceText } from "@/shared/hooks/use-interface-text";
import { useOrganizationWorkspace } from "@/features/org-shell/hooks/use-organization-workspace";
import Link from "next/link";
import { Button } from "@/shared/components/button";
import { Card } from "@/shared/components/card";
import { Icon } from "@/shared/components/icon";
import { describeExerciseCount } from "@/features/org-content-generation/utils/queue-copy";

interface CompletedRunPanelProps {
    jobId: string;
    title: string;
    producedLessonId: string | null;
    producedExerciseCount: number;
    onShowToTeam: () => void;
    isShowToTeamPending: boolean;
    /** True once the un-archive succeeded in this sitting — the list route cannot tell us otherwise. */
    wasShownToTeam: boolean;
    showToTeamErrorMessage: string | null;
}

/**
 * O11 layout (г) — the run produced a lesson.
 *
 * It offers three doors and builds none of them itself. «Открыть урок» goes to the ordinary lesson
 * editor because a generated lesson **is** an ordinary lesson — that is the entire point of
 * docs/product/generation.md §5, and a private viewer here would be a second rendering path for the
 * same rows. There is deliberately no per-exercise accept/reject: judging what came out is a
 * different queue (O13) with a different life.
 */
export function CompletedRunPanel({
    jobId,
    title,
    producedLessonId,
    producedExerciseCount,
    onShowToTeam,
    isShowToTeamPending,
    wasShownToTeam,
    showToTeamErrorMessage,
}: CompletedRunPanelProps) {
    const text = useInterfaceText();
    const workspace = useOrganizationWorkspace();
    return (
        <Card padding={24}>
            <div className="flex items-start gap-3">
                <Icon name="check" size="md" style={{ color: "var(--good)" }} />
                <div className="min-w-0 flex-1">
                    <h2 className="text-base font-bold text-ink">{text("Урок готов: «", "Lesson ready: “")}{title}{text("»", "”")}{" "}
                        <span className="mono font-normal text-ink-3">
                            · {describeExerciseCount(producedExerciseCount, text)}
                        </span>
                    </h2>

                    <p className="mt-1 text-sm text-ink-3">
                        {wasShownToTeam
                            ? text("Урок показан команде.", "The lesson is visible to the team.")
                            : text("Урок скрыт от команды, пока вы его не проверите.", "Review the lesson before showing it to the team.")}
                    </p>

                    {producedExerciseCount === 0 && (
                        <p className="mt-2 text-sm" style={{ color: "var(--bad)" }} role="alert">{text("Ни одно упражнение не прошло проверку. Показывать такой урок команде нечего — начните новый прогон с более подробным материалом.", "No exercises passed review. Start a new run with more detailed source material.")}</p>
                    )}

                    <div className="mt-4 flex flex-wrap items-center gap-2">
                        {producedLessonId && (
                            <Link href={`${workspace}/content/lessons/${producedLessonId}`}>
                                <Button variant="outline" size="md">{text("Открыть урок", "Open lesson")}</Button>
                            </Link>
                        )}

                        {producedLessonId && !wasShownToTeam && producedExerciseCount > 0 && (
                            <Button
                                variant="outline"
                                size="md"
                                loading={isShowToTeamPending}
                                onClick={onShowToTeam}
                            >{text("Показать команде", "Show to team")}</Button>
                        )}

                        <Link href={`${workspace}/assignments/new?contentGenerationJobId=${jobId}`}>
                            <Button variant="ghost" size="md">{text("Создать задание по этому уроку", "Create an assignment from this lesson")}</Button>
                        </Link>
                    </div>

                    {showToTeamErrorMessage && (
                        <p className="mt-3 text-xs" style={{ color: "var(--bad)" }} role="alert">
                            {showToTeamErrorMessage}
                        </p>
                    )}
                </div>
            </div>
        </Card>
    );
}

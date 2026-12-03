import Link from "next/link";
import { useExercisesForLesson, useLessonsForSkill } from "@/features/exercise/hooks/use-lesson";
import type { GuidebookCopy } from "@/features/skills/constants/guidebook-copy";
import type { TechniqueDetail } from "@/features/skills/hooks/use-techniques";
import { ApiError } from "@/shared/api/api-client";
import { ErrorState } from "@/shared/components/error-state";

// The course importer ends each article with its source lesson. If the lesson was not
// installed yet, the same footer contains just its title.
const lessonLink = /^\[[^\]\n]+\]\(\/session\/([\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12})\)$/i;
const lessonTitle = /^Урок «(.+)»$/;

export function TechniquePracticeLink({ detail, copy }: { detail: TechniqueDetail; copy: GuidebookCopy }) {
    const footer = detail.body.trimEnd().split(/\r?\n|\\n/).at(-1)?.trim() ?? "";
    const linkedId = lessonLink.exec(footer)?.[1];
    const title = lessonTitle.exec(footer)?.[1];
    const lessons = useLessonsForSkill(title ? detail.card.primarySkillIconicName ?? undefined : undefined);
    const namedLessons = title ? lessons.data?.filter((item) => item.title === title) : undefined;
    const lessonId = linkedId ?? (namedLessons?.length === 1 ? namedLessons[0].lessonId : undefined);
    const practice = useExercisesForLesson(lessonId, true);
    const failed = lessons.isLoadingError ? lessons : practice.isLoadingError ? practice : null;

    if (failed && !(failed.error instanceof ApiError && [403, 404].includes(failed.error.status))) {
        return <ErrorState compact title={copy.practiceError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => failed.refetch()} />;
    }
    if (!lessonId || !practice.data?.length) return null;

    const query = new URLSearchParams({ technique: detail.card.slug });
    return <Link className="ref-practice-btn" href={`/session/${lessonId}?${query}`}>{copy.practice} →</Link>;
}

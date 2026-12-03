"use client";

import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { useQueries } from "@tanstack/react-query";
import { ActiveAssignmentCard } from "@/features/assignments/components/active-assignment-card";
import { useLessonsForSkill, type LessonSummary } from "@/features/exercise/hooks/use-lesson";
import { SkillLessons } from "@/features/skills/components/skill-lessons";
import { pathCopy } from "@/features/skills/constants/path-copy";
import { useSkills, useSkillTopics } from "@/features/skills/hooks/use-skill-tree";
import { getPathBlocks, selectPathBlock } from "@/features/skills/path-blocks";
import { apiClient } from "@/shared/api/api-client";
import { ErrorState } from "@/shared/components/error-state";
import { useHydrated } from "@/shared/hooks/use-hydrated";

export default function SkillTreePage() {
    return <Suspense fallback={null}><LearningPath /></Suspense>;
}

function LearningPath() {
    const search = useSearchParams();
    const lang = useHydrated() && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const copy = pathCopy[lang];
    const skills = useSkills();
    const course = skills.data?.find(skill => skill.slug === "sales-basics");
    const topics = useSkillTopics(course?.skillId);
    const lessons = useLessonsForSkill(course?.slug);
    const blocks = getPathBlocks(course?.title ?? "", topics.data ?? [], lessons.data);

    // Older courses can give two topics the same order. Only those need an exact topic lookup.
    const ambiguous = lessons.data ? blocks.filter(block => !block.lessons) : [];
    const exact = useQueries({ queries: ambiguous.map(block => ({
        queryKey: ["lessons", "topic", block.topicId],
        queryFn: () => apiClient.get<LessonSummary[]>(`/topics/${block.topicId}/lessons`),
    })) });
    ambiguous.forEach((block, index) => { block.lessons = exact[index].data; });
    const requested = search.get("skill");
    const block = selectPathBlock(blocks, !requested || requested === course?.slug ? search.get("block") : null);
    const failed = [skills, topics, lessons, ...exact].find(query => query.isLoadingError);
    const loading = [skills, topics, lessons, ...exact].some(query => query.isLoading);

    return (
        <main lang={lang} className="path-canvas min-h-full bg-path-canvas pb-24 text-ink md:pb-12">
            <ActiveAssignmentCard />
            <div className="mx-auto max-w-[1200px] px-5 pt-5 sm:px-6 md:px-8 md:pt-9 xl:px-12">
                <header className="mb-5 border-b border-line-strong pb-5 md:mb-8 md:pb-7">
                    <h1 className="text-[clamp(2rem,3.2vw,3.25rem)] leading-none font-bold tracking-[-.045em] text-ink-heading">{copy.path}</h1>
                </header>
                {failed ? <ErrorState title={copy.treeError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => failed.refetch()} />
                    : loading ? <p role="status">{copy.loading}</p>
                    : course ? <SkillLessons key={block?.topicId ?? course.skillId} skill={course} stage={copy.path}
                        blocks={blocks} block={block} copy={copy} data={block?.lessons ?? lessons.data}
                        isLoading={false} isLoadingError={false} refetch={() => lessons.refetch()} />
                    : <p>{copy.noSkills}</p>}
            </div>
        </main>
    );
}

"use client";

import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { ActiveAssignmentCard } from "@/features/assignments/components/active-assignment-card";
import { SkillLessons } from "@/features/skills/components/skill-lessons";
import { pathCopy } from "@/features/skills/constants/path-copy";
import { useCoursePath } from "@/features/skills/hooks/use-course-path";
import { selectPathBlock } from "@/features/skills/path-blocks";
import { ErrorState } from "@/shared/components/error-state";
import { useHydrated } from "@/shared/hooks/use-hydrated";

export default function SkillTreePage() {
    return <Suspense fallback={null}><LearningPath /></Suspense>;
}

function LearningPath() {
    const search = useSearchParams();
    const lang = useHydrated() && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const copy = pathCopy[lang];
    const { course, blocks, lessons, failed, loading } = useCoursePath();
    const requested = search.get("skill");
    const block = selectPathBlock(blocks, !requested || requested === course?.slug ? search.get("block") : null);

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

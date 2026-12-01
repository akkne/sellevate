"use client";

import Link from "next/link";
import { Suspense, useEffect } from "react";
import { useSearchParams } from "next/navigation";
import { useSkillTree, useSkills, useSkillStages, useSkillTopics } from "@/features/skills/hooks/use-skill-tree";
import { useLessonsForSkill, useLessonsForTopic } from "@/features/exercise/hooks/use-lesson";
import { getPathBlocks } from "@/features/skills/path-blocks";
import { pathCopy, pathStageLabel, type PathCopy } from "@/features/skills/constants/path-copy";
import { SkillLessons } from "@/features/skills/components/skill-lessons";
import { ActiveAssignmentCard } from "@/features/assignments/components/active-assignment-card";
import { useSelectedSkillStore } from "@/shared/stores/selected-skill-store";
import { useOnboardingSkillSelectionStore } from "@/shared/stores/onboarding-skill-selection-store";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { Icon } from "@/shared/components/icon";
import { ErrorState } from "@/shared/components/error-state";

function UnsavedSkillSelectionBanner({ copy }: { copy: PathCopy }) {
    const { isSkillSelectionUnsaved, hydrateFromStorage, clearSkillSelectionUnsaved } = useOnboardingSkillSelectionStore();
    useEffect(() => { hydrateFromStorage(); }, [hydrateFromStorage]);
    if (!isSkillSelectionUnsaved) return null;
    return (
        <div className="path-notice" role="status">
            <Icon name="warning" size="sm" />
            <span className="path-notice-text">{copy.unsaved} <Link href="/profile" className="path-notice-link">{copy.selectInProfile}</Link></span>
            <button type="button" className="path-notice-dismiss" onClick={clearSkillSelectionUnsaved} aria-label={copy.dismiss}><Icon name="close" size="sm" /></button>
        </div>
    );
}

export default function SkillTreePage() {
    return <Suspense fallback={null}><LearningPath /></Suspense>;
}

function LearningPath() {
    const search = useSearchParams();
    const hydrated = useHydrated();
    const lang = hydrated && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const copy = pathCopy[lang];
    const tree = useSkillTree();
    const skills = useSkills();
    const { stages } = useSkillStages();
    const { selectedSkill, setSelectedSkill, clearSelectedSkill } = useSelectedSkillStore();
    const catalog = skills.data ?? tree.data?.skillNodes;
    const enrolled = catalog?.filter(skill => skill.status !== "locked") ?? [];
    const requestedSkill = search.get("skill");
    const current = enrolled.find(skill => skill.slug === requestedSkill)
        ?? enrolled.find(skill => skill.slug === selectedSkill?.slug)
        ?? enrolled.find(skill => skill.status === "in_progress") ?? enrolled[0];

    const topics = useSkillTopics(current?.skillId);
    const lessons = useLessonsForSkill(current?.slug);
    const blocks = getPathBlocks(current?.title ?? "", topics.data ?? [], lessons.data);
    const next = lessons.data?.find(lesson => lesson.status === "in_progress")
        ?? lessons.data?.find(lesson => lesson.status === "available");
    const selectedBlock = blocks.find(block => current?.slug === requestedSkill && block.topicId === search.get("block"))
        ?? blocks.find(block => block.orderInSkill === next?.topicOrder)
        ?? blocks[0];

    const exactTopicId = selectedBlock && !selectedBlock.lessons && (lessons.data || lessons.isLoadingError)
        ? selectedBlock.topicId : undefined;
    const topicLessons = useLessonsForTopic(exactTopicId);
    const visibleLessons = exactTopicId ? topicLessons : lessons;

    useEffect(() => {
        if (!catalog) return;
        if (!current) {
            if (selectedSkill) clearSelectedSkill();
            return;
        }
        if (selectedSkill?.slug !== current.slug || selectedSkill.title !== current.title || selectedSkill.iconName !== current.iconName) {
            setSelectedSkill({ slug: current.slug, title: current.title, iconName: current.iconName });
        }
    }, [catalog, current, selectedSkill, setSelectedSkill, clearSelectedSkill]);

    if (tree.isLoading) return <p role="status" className="grid min-h-[60vh] place-items-center text-ink-3">{copy.loading}</p>;
    if (tree.isLoadingError || !tree.data) return <ErrorState title={copy.treeError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => tree.refetch()} />;

    return (
        <div lang={lang} className="path-canvas relative isolate min-h-full bg-path-canvas pb-24 text-ink [--path-padding:1.25rem] sm:[--path-padding:1.5rem] md:pb-12 md:[--path-padding:2rem] xl:[--path-padding:3rem]">
            <UnsavedSkillSelectionBanner copy={copy} />
            <ActiveAssignmentCard />
            <div className="mx-auto max-w-[1200px] px-(--path-padding) pt-5 md:pt-9 xl:pt-11">
                <header className="path-enter mb-5 border-b border-line-strong pb-5 md:mb-8 md:pb-7">
                    <h1 className="text-[clamp(2rem,3.2vw,3.25rem)] leading-none font-bold tracking-[-.045em] text-ink-heading">{copy.path}</h1>
                </header>
                {skills.isLoadingError && <ErrorState compact title={copy.skillsError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => skills.refetch()} />}
                {current ? (
                    <div className="min-w-0">
                        {topics.isLoadingError && <ErrorState compact title={copy.blockError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => topics.refetch()} />}
                        <SkillLessons key={current.slug}
                            skill={current} stage={pathStageLabel(current.stage, stages, copy)} block={selectedBlock} blocks={blocks} copy={copy}
                            data={selectedBlock?.lessons ?? visibleLessons.data}
                            isLoading={topics.isLoading || visibleLessons.isLoading} isLoadingError={visibleLessons.isLoadingError}
                            refetch={() => visibleLessons.refetch()} />
                    </div>
                ) : !skills.isLoadingError && <div className="grid justify-items-center gap-4 rounded-3xl border border-line bg-surface py-14">
                    <Icon name="compass" size={32} className="text-ink-3" />
                    <h2 className="text-xl font-bold">{copy.noSkills}</h2>
                    <Link href="/profile" className="rounded-full bg-primary px-5 py-2.5 font-bold text-on-primary">{copy.add}</Link>
                </div>}
            </div>
        </div>
    );
}

"use client";

import Link from "next/link";
import { useEffect, useRef } from "react";
import { useSkillTree, useSkills, useSkillStages, type SkillTreeNode } from "@/features/skills/hooks/use-skill-tree";
import { getStageMeta, SKILL_STAGES, type SkillStageMeta } from "@/features/skills/constants/skill-stages";
import { pathCopy, type PathCopy } from "@/features/skills/constants/path-copy";
import { SkillLessons } from "@/features/skills/components/skill-lessons";
import { ActiveAssignmentCard } from "@/features/assignments/components/active-assignment-card";
import { useSelectedSkillStore } from "@/shared/stores/selected-skill-store";
import { useOnboardingSkillSelectionStore } from "@/shared/stores/onboarding-skill-selection-store";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { Icon, type IconName } from "@/shared/components/icon";
import { ErrorState } from "@/shared/components/error-state";

const stageIcons: Record<string, IconName> = {
    preparation: "compass", discovery: "search", engagement: "message", closing: "target", retention: "users",
};

function stageLabel(skill: SkillTreeNode, stages: readonly SkillStageMeta[], copy: PathCopy) {
    const stage = getStageMeta(skill.stage, stages);
    if (stages.includes(stage) && !SKILL_STAGES.includes(stage)) return stage.label;
    return copy.stages[stage.key as keyof PathCopy["stages"]] ?? copy.stages.general;
}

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
    const hydrated = useHydrated();
    const lang = hydrated && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const copy = pathCopy[lang];
    const tree = useSkillTree();
    const skills = useSkills();
    const { stages } = useSkillStages();
    const { selectedSkill, setSelectedSkill, clearSelectedSkill } = useSelectedSkillStore();
    const dialog = useRef<HTMLDialogElement>(null);
    const catalog = skills.data ?? tree.data?.skillNodes;
    const enrolled = catalog?.filter(skill => skill.status !== "locked") ?? [];
    const current = enrolled.find(skill => skill.slug === selectedSkill?.slug)
        ?? enrolled.find(skill => skill.status === "in_progress") ?? enrolled[0];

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

    const mastered = enrolled.filter(skill => skill.totalLessonCount > 0 && skill.completedLessonCount === skill.totalLessonCount).length;
    const skillList = (
        <ul className="m-0 grid list-none gap-1.5 p-0">
            {enrolled.map(skill => (
                <li key={skill.skillId}>
                    <button type="button" aria-pressed={skill.slug === current?.slug}
                        className="flex min-h-[70px] w-full items-center gap-3 rounded-2xl px-3 py-3 text-left transition-colors hover:bg-surface-3 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ink aria-pressed:bg-surface-3 motion-reduce:transition-none"
                        onClick={() => {
                            setSelectedSkill({ slug: skill.slug, title: skill.title, iconName: skill.iconName });
                            dialog.current?.close();
                        }}>
                        <span className={`grid size-9 shrink-0 place-items-center rounded-full border ${skill.slug === current?.slug ? "border-transparent bg-primary text-on-primary" : "border-line bg-surface text-ink-secondary"}`}>
                            <Icon name={skill.status === "completed" ? "check" : stageIcons[skill.stage] ?? "book"} size={18} />
                        </span>
                        <span className="min-w-0 flex-1">
                            <span className="block text-[15px] leading-tight font-semibold text-ink-heading [overflow-wrap:anywhere]">{skill.title}</span>
                            <span className="mt-1 block text-xs leading-snug text-ink-3">{stageLabel(skill, stages, copy)}</span>
                        </span>
                        <span className="shrink-0 text-xs text-ink-3 tabular-nums">{skill.completedLessonCount}/{skill.totalLessonCount}</span>
                    </button>
                </li>
            ))}
        </ul>
    );

    return (
        <div lang={lang} className="min-h-full bg-path-canvas pb-24 text-ink md:pb-12">
            <UnsavedSkillSelectionBanner copy={copy} />
            <ActiveAssignmentCard />
            <div className="mx-auto max-w-[1510px] px-4 pt-5 sm:px-6 md:px-8 md:pt-9 xl:px-12 xl:pt-11">
                <header className="path-enter mb-5 flex flex-wrap items-center justify-between gap-x-6 gap-y-3 border-b border-line-strong pb-5 md:mb-8 md:pb-7">
                    <h1 className="text-[clamp(2rem,3.2vw,3.25rem)] leading-none font-bold tracking-[-.045em] text-ink-heading">{copy.path}</h1>
                    {enrolled.length > 0 && <div className="flex items-center gap-2.5">
                        <span className="grid size-9 shrink-0 place-items-center rounded-full border border-line-strong bg-surface text-ink-secondary"><Icon name="trophy" size={17} /></span>
                        <div>
                            <div className="flex items-baseline gap-3 text-xs font-semibold text-ink-3">
                                {copy.mastered}<span className="text-sm text-ink-heading tabular-nums">{mastered} / {enrolled.length}</span>
                            </div>
                            <progress aria-label={copy.mastered} className="path-nav-progress mt-1 block h-1 w-full overflow-hidden rounded-full" value={mastered} max={enrolled.length} />
                        </div>
                    </div>}
                </header>
                {skills.isLoadingError && <ErrorState compact title={copy.skillsError} message={copy.retryHint} retryLabel={copy.retry} onRetry={() => skills.refetch()} />}
                {current ? (
                    <div className="grid items-start gap-4 md:grid-cols-[clamp(220px,22vw,288px)_minmax(0,1fr)] md:gap-6 xl:gap-9">
                        <aside className="path-enter path-left sticky top-6 hidden max-h-[calc(100dvh-3rem)] overflow-y-auto rounded-[24px] border border-line bg-surface p-2.5 md:block xl:p-3">
                            <h2 className="flex items-center justify-between gap-3 px-3 pt-3 pb-4 text-lg font-bold tracking-tight">
                                {copy.skills}<span className="text-sm font-medium text-ink-3 tabular-nums">{enrolled.length}</span>
                            </h2>
                            {skillList}
                        </aside>
                        <button type="button" onClick={() => dialog.current?.showModal()} aria-haspopup="dialog" aria-label={copy.choose}
                            className="path-enter path-mob-picker flex min-h-12 items-center gap-3 rounded-2xl border border-line bg-surface px-4 py-2 text-left md:hidden">
                            <Icon name="layers" size={18} /><span className="flex-1 font-bold">{copy.skills}</span>
                            <span className="text-sm text-ink-3">{enrolled.length}</span><Icon name="chevron-down" size={16} />
                        </button>
                        <dialog ref={dialog} aria-label={copy.choose} className="path-picker-sheet fixed inset-x-0 top-auto bottom-0 m-0 max-h-[80dvh] w-full max-w-none overflow-y-auto rounded-t-3xl bg-surface px-4 pt-3 pb-[max(1.25rem,env(safe-area-inset-bottom))] text-ink shadow-xl backdrop:bg-black/45"
                            onClick={event => { if (event.target === dialog.current && event.clientY < dialog.current.getBoundingClientRect().top) dialog.current.close(); }}>
                            <div className="mb-3 flex items-center justify-between gap-3 px-2 pt-2">
                                <h2 className="text-xl font-bold">{copy.skills}</h2>
                                <button type="button" aria-label={copy.close} className="grid size-10 place-items-center rounded-full bg-surface-3" onClick={() => dialog.current?.close()}>
                                    <Icon name="close" size={17} />
                                </button>
                            </div>
                            {skillList}
                        </dialog>
                        <SkillLessons key={current.slug} skill={current} stage={stageLabel(current, stages, copy)} copy={copy} />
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

import Link from "next/link";
import { useRef } from "react";
import { Icon, type IconName } from "@/shared/components/icon";
import { pathStageLabel, type PathCopy } from "../constants/path-copy";
import type { SkillStageMeta } from "../constants/skill-stages";
import type { SkillTreeNode } from "../hooks/use-skill-tree";
import { pathHref, type PathBlock } from "../path-blocks";

const stageIcons: Record<string, IconName> = {
    preparation: "compass", discovery: "search", engagement: "message", closing: "target", retention: "users",
};

interface PathNavigationProps {
    skills: SkillTreeNode[];
    current: SkillTreeNode;
    blocks: PathBlock[];
    selected?: PathBlock;
    stages: readonly SkillStageMeta[];
    copy: PathCopy;
}

export function PathNavigation({ skills, current, blocks, selected, stages, copy }: PathNavigationProps) {
    const dialog = useRef<HTMLDialogElement>(null);
    const close = () => dialog.current?.close();
    const intro = blocks.find(block => block.number === null);
    const numbered = blocks.filter(block => block.number !== null);
    const pickerLabel = blocks.length ? copy.chooseBlock : copy.choose;
    const menu = (
        <ul className="m-0 grid list-none gap-2 p-0">
            {skills.map(skill => {
                const currentSkill = skill.slug === current.slug;
                const skillIntro = currentSkill ? intro : undefined;
                const active = currentSkill && (!selected || selected === skillIntro);
                const introLessons = skillIntro?.lessons;
                const subtitle = skillIntro ? copy.intro : pathStageLabel(skill.stage, stages, copy);
                let progress = `${skill.completedLessonCount}/${skill.totalLessonCount}`;
                if (skillIntro) progress = introLessons ? `${introLessons.filter(lesson => lesson.status === "completed").length}/${introLessons.length}` : "";
                return <li key={skill.skillId}>
                    <Link href={pathHref(skill.slug, skillIntro)} aria-label={[skill.title, subtitle, progress].filter(Boolean).join(" · ")}
                        aria-current={active ? "page" : undefined} onClick={close}
                        className="group flex min-h-16 items-center gap-3 rounded-xl px-3 py-2.5 hover:bg-surface-3 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ink aria-[current=page]:bg-surface-3">
                        <span className={`grid size-9 shrink-0 place-items-center rounded-xl ${currentSkill ? "bg-primary text-on-primary" : "bg-surface-3 text-ink-2"}`}>
                            <Icon name={skill.status === "completed" ? "check" : stageIcons[skill.stage] ?? "book"} size={18} />
                        </span>
                        <span className="min-w-0 flex-1">
                            <span className="block text-[15px] leading-tight font-semibold text-ink-heading [overflow-wrap:anywhere]">{skill.title}</span>
                            <span className="mt-1 block text-xs text-ink-3">{subtitle}</span>
                        </span>
                        <span className="text-xs whitespace-nowrap text-ink-3 tabular-nums">
                            {progress}
                        </span>
                    </Link>
                    {currentSkill && numbered.length > 0 && <>
                        <div className="mx-3 mt-4 mb-1.5 flex items-baseline justify-between border-t border-line pt-4 text-xs font-semibold text-ink-3">
                            <span>{copy.blocks}</span><span className="tabular-nums">{numbered.length}</span>
                        </div>
                        <ol aria-label={`${copy.blocks} · ${skill.title}`} className="m-0 grid list-none gap-1 p-0">
                            {numbered.map(block => {
                                const chosen = block === selected;
                                const done = block.lessons?.filter(lesson => lesson.status === "completed").length;
                                const ordinal = String(block.number).padStart(2, "0");
                                const progress = block.lessons ? `${copy.complete} ${done} / ${block.lessons.length}` : "";
                                return <li key={block.topicId}>
                                    <Link href={pathHref(skill.slug, block)} aria-label={[`${copy.block} ${ordinal}`, block.title, progress].filter(Boolean).join(" · ")}
                                        aria-current={chosen ? "page" : undefined} onClick={close}
                                        className={`group grid min-h-16 grid-cols-[2.25rem_minmax(0,1fr)] items-center gap-3 rounded-xl px-3 py-3 focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-ink ${chosen ? "bg-path-forest text-white" : "text-ink-heading hover:bg-surface-3"}`}>
                                        <span className={`grid size-9 place-items-center rounded-[10px] border text-sm font-bold tabular-nums ${chosen ? "border-transparent bg-primary text-on-primary" : "border-line-strong bg-surface text-ink-2"}`}>
                                            {ordinal}
                                        </span>
                                        <span className="min-w-0">
                                            <span className="block text-sm leading-snug font-semibold [overflow-wrap:anywhere]">{block.title}</span>
                                            {progress && <span className={`mt-1 block text-xs tabular-nums ${chosen ? "text-white/75" : "text-ink-3"}`}>
                                                {progress}
                                            </span>}
                                        </span>
                                    </Link>
                                </li>;
                            })}
                        </ol>
                    </>}
                </li>;
            })}
        </ul>
    );

    return <>
        <aside className="path-enter sticky top-6 hidden max-h-[calc(100dvh-3rem)] overflow-y-auto rounded-[24px] border border-line bg-surface p-2.5 md:block xl:p-3">
            <h2 className="flex items-center justify-between gap-3 px-3 pt-3 pb-4 text-lg font-bold tracking-tight">
                {copy.skills}<span className="text-sm font-medium text-ink-3 tabular-nums">{skills.length}</span>
            </h2>
            <nav aria-label={copy.path}>{menu}</nav>
        </aside>
        <button type="button" onClick={() => dialog.current?.showModal()} aria-haspopup="dialog"
            className="path-enter flex min-h-12 items-center gap-3 rounded-2xl border border-line bg-surface px-4 py-3 text-left focus-visible:outline-2 focus-visible:outline-ink md:hidden">
            <Icon name="layers" size={18} /><span className="flex-1 text-sm font-semibold">{pickerLabel}</span>
            {selected?.number && <span className="text-xs text-ink-3">{copy.block} {String(selected.number).padStart(2, "0")}</span>}
            <Icon name="chevron-down" size={16} />
        </button>
        <dialog ref={dialog} aria-label={pickerLabel} className="path-picker-sheet fixed inset-x-0 top-auto bottom-0 m-0 max-h-[80dvh] w-full max-w-none overflow-y-auto rounded-t-3xl bg-surface px-4 pt-3 pb-[max(1.25rem,env(safe-area-inset-bottom))] text-ink shadow-xl backdrop:bg-black/45"
            onClick={event => { if (event.target === dialog.current && event.clientY < dialog.current.getBoundingClientRect().top) close(); }}>
            <div className="mb-3 flex items-center justify-between gap-3 px-2 pt-2">
                <h2 className="text-xl font-bold">{pickerLabel}</h2>
                <button type="button" aria-label={copy.close} onClick={close} className="grid size-11 place-items-center rounded-full bg-surface-3 focus-visible:outline-2 focus-visible:outline-ink">
                    <Icon name="close" size={17} />
                </button>
            </div>
            <nav aria-label={copy.path}>{menu}</nav>
        </dialog>
    </>;
}

import { render, screen, within } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import type { LessonSummary } from "@/features/exercise/hooks/use-lesson";
import type { SkillTreeNode } from "@/features/skills/hooks/use-skill-tree";
import { SKILL_STAGES } from "@/features/skills/constants/skill-stages";
import { pathCopy } from "@/features/skills/constants/path-copy";
import { getPathBlocks } from "@/features/skills/path-blocks";
import { PathNavigation } from "@/features/skills/components/path-navigation";
import { SkillLessons } from "@/features/skills/components/skill-lessons";

const skill: SkillTreeNode = {
    skillId: "sales", slug: "sales-basics", title: "Первый разговор", iconName: "phone", sortOrder: 1,
    status: "in_progress", completedLessonCount: 1, totalLessonCount: 3, isLocked: false, stage: "preparation", lastActivityAt: null,
};
const topics = [
    { topicId: "next", title: "Договориться о следующем шаге", orderInSkill: 4 },
    { topicId: "intro", title: skill.title, orderInSkill: 1 },
    { topicId: "needs", title: "Выяснить потребность", orderInSkill: 2 },
];

const lessons: LessonSummary[] = topics.map((topic, i) => ({
    lessonId: "lesson-" + topic.topicId, title: "Урок " + topic.title, topicOrder: topic.orderInSkill, orderInTopic: 1,
    status: i === 1 ? "completed" : "available", bestScore: i === 1 ? 100 : 0, kind: "practice",
}));
afterEach(() => vi.unstubAllGlobals());

it.each(["ru", "en"] as const)("shows numbered blocks alongside the introduction and links a lesson back to its own block (%s)", lang => {
    vi.stubGlobal("IntersectionObserver", class { observe() {} disconnect() {} });
    const copy = pathCopy[lang];
    const blocks = getPathBlocks(skill.title, topics, lessons);
    const selected = blocks[2];
    render(<>
        <PathNavigation skills={[skill]} current={skill} blocks={blocks} selected={selected} stages={SKILL_STAGES} copy={copy} />
        <SkillLessons skill={skill} stage="" block={selected} data={selected.lessons} copy={copy}
            isLoading={false} isLoadingError={false} refetch={vi.fn()} />
    </>);

    const nav = within(screen.getByRole("complementary"));
    const menu = within(nav.getByRole("list", { name: copy.blocks + " · " + skill.title }));
    const links = menu.getAllByRole("link");
    expect(links).toHaveLength(2);
    expect(links[0]).toHaveAccessibleName(new RegExp(copy.block + " 01.*Выяснить потребность"));
    expect(links[1]).toHaveAttribute("aria-current", "page");
    expect(links[1]).toHaveAttribute("href", "/tree?skill=sales-basics&block=next");
    expect(nav.getByRole("link", { name: new RegExp(skill.title) })).toHaveAttribute("href", "/tree?skill=sales-basics&block=intro");
    expect(screen.getByRole("heading", { name: selected.title })).toBeVisible();
    const list = within(screen.getByRole("list", { name: selected.title }));
    expect(list.getAllByRole("listitem")).toHaveLength(1);
    const lessonLink = new URL(list.getByRole("link").getAttribute("href")!, "http://localhost");
    expect(lessonLink.pathname).toBe("/session/lesson-next");
    expect(lessonLink.searchParams.get("exit")).toBe(links[1].getAttribute("href"));
    expect(screen.queryByRole("heading", { name: lessons[2].title })).toBeNull();
});

it("keeps ambiguous topic orders selectable by ID and does not merge their lessons", () => {
    const blocks = getPathBlocks(skill.title, [
        ...topics,
        { topicId: "other-needs", title: "Второй диалог", orderInSkill: 2 },
    ], lessons);
    expect(blocks.filter(block => block.orderInSkill === 2).map(block => [block.topicId, block.lessons]))
        .toEqual([["needs", undefined], ["other-needs", undefined]]);
    expect(blocks.find(block => block.topicId === "intro")?.lessons).toEqual([lessons[1]]);
    expect(getPathBlocks(skill.title, [topics[1]], lessons)).toEqual([]);
});

import { render, screen, within } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";
import type { LessonSummary } from "@/features/exercise/hooks/use-lesson";
import { pathCopy } from "@/features/skills/constants/path-copy";
import { getPathBlocks, selectPathBlock } from "@/features/skills/path-blocks";
import { SkillLessons } from "@/features/skills/components/skill-lessons";

const topics = [
    "Вести разговор по телефону", "Понять, что важно клиенту",
    "Предложить подходящее решение", "Завершить звонок и выполнить обещанное",
].map((title, index) => ({ topicId: `topic-${index + 1}`, title, orderInSkill: index + 1 }));
const lessons: LessonSummary[] = topics.flatMap(topic => Array.from({ length: 5 }, (_, index) => ({
    lessonId: `${topic.topicId}-${index + 1}`, title: `Урок ${index + 1}`, topicOrder: topic.orderInSkill,
    orderInTopic: index + 1, status: "available", bestScore: 0, kind: "practice",
})));

afterEach(() => vi.unstubAllGlobals());

it.each(["ru", "en"] as const)("links four blocks and shows only the selected five lessons (%s)", lang => {
    vi.stubGlobal("IntersectionObserver", class { observe() {} disconnect() {} });
    const copy = pathCopy[lang];
    const blocks = getPathBlocks([...topics].reverse(), lessons);
    const selected = blocks[2];
    render(<SkillLessons skillSlug="sales-basics" block={selected} blocks={blocks} copy={copy} />);
    const links = within(screen.getByRole("navigation", { name: copy.blocks })).getAllByRole("link");
    expect(links).toHaveLength(4);
    expect(links[2]).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("heading", { name: selected.title })).toBeVisible();
    const list = within(screen.getByRole("list", { name: selected.title }));
    expect(list.getAllByRole("listitem")).toHaveLength(5);
    const first = new URL(list.getAllByRole("link")[0].getAttribute("href")!, "http://localhost");
    expect(first.pathname).toBe("/session/topic-3-1");
    expect(first.searchParams.get("exit")).toBe(links[2].getAttribute("href"));
});

it("resolves obsolete block links to the current block and advances through all four", () => {
    const initial = getPathBlocks(topics, lessons);
    expect(selectPathBlock(initial, "old-intro")?.number).toBe(1);
    const advanced = getPathBlocks(topics, lessons.map(lesson =>
        lesson.topicOrder < 3 ? { ...lesson, status: "completed" } : lesson));
    expect(selectPathBlock(advanced, null)?.number).toBe(3);
    expect(selectPathBlock(advanced, "topic-1")?.number).toBe(1);
    const complete = getPathBlocks(topics, lessons.map(lesson => ({ ...lesson, status: "completed" })));
    expect(selectPathBlock(complete, null)?.number).toBe(4);
});

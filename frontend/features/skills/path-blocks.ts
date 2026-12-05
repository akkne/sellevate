import type { LessonSummary } from "@/features/exercise/hooks/use-lesson";
import type { SkillTopic } from "./hooks/use-skill-tree";

export interface PathBlock extends SkillTopic {
    number: number;
    lessons?: LessonSummary[];
}

export function getPathBlocks(topics: SkillTopic[], lessons?: LessonSummary[]): PathBlock[] {
    const sorted = [...topics].sort((a, b) => a.orderInSkill - b.orderInSkill || a.topicId.localeCompare(b.topicId));
    return sorted.map((topic, index) => {
        // The skill-wide API identifies a lesson's topic by its order. When orders coincide, the
        // selection must load by topic ID so two topics never show each other's lessons.
        const distinctOrder = sorted[index - 1]?.orderInSkill !== topic.orderInSkill
            && sorted[index + 1]?.orderInSkill !== topic.orderInSkill;
        return {
            ...topic,
            number: index + 1,
            lessons: distinctOrder ? lessons?.filter(lesson => lesson.topicOrder === topic.orderInSkill) : undefined,
        };
    });
}

export function pathHref(skillSlug: string, block?: PathBlock): string {
    const query = new URLSearchParams({ skill: skillSlug });
    if (block) query.set("block", block.topicId);
    return `/tree?${query}`;
}

export function selectPathBlock(blocks: PathBlock[], requestedId: string | null): PathBlock | undefined {
    return blocks.find(block => block.topicId === requestedId)
        ?? blocks.find(block => block.lessons?.some(lesson => lesson.status !== "completed"))
        ?? blocks.filter(block => block.lessons?.length).at(-1)
        ?? blocks[0];
}

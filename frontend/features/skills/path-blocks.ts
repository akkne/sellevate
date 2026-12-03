import type { LessonSummary } from "@/features/exercise/hooks/use-lesson";
import type { SkillTopic } from "./hooks/use-skill-tree";

export interface PathBlock extends SkillTopic {
    number: number | null;
    lessons?: LessonSummary[];
}

export function getPathBlocks(skillTitle: string, topics: SkillTopic[], lessons?: LessonSummary[]): PathBlock[] {
    if (topics.length < 2) return [];

    const sorted = [...topics].sort((a, b) => a.orderInSkill - b.orderInSkill || a.topicId.localeCompare(b.topicId));
    // The original introductory topic repeats the skill name and precedes the numbered blocks.
    const hasIntro = sorted[0].title === skillTitle;
    return sorted.map((topic, index) => {
        // The skill-wide API identifies a lesson's topic by its order. When orders coincide, the
        // selection must load by topic ID so two topics never show each other's lessons.
        const distinctOrder = sorted[index - 1]?.orderInSkill !== topic.orderInSkill
            && sorted[index + 1]?.orderInSkill !== topic.orderInSkill;
        return {
            ...topic,
            number: hasIntro && index === 0 ? null : index + (hasIntro ? 0 : 1),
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
    const numbered = blocks.filter(block => block.number !== null);
    return blocks.find(block => block.topicId === requestedId)
        ?? numbered.find(block => block.lessons?.some(lesson => lesson.status !== "completed"))
        ?? numbered.filter(block => block.lessons?.length).at(-1)
        ?? numbered[0];
}

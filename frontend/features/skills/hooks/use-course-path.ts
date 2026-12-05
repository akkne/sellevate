import { useQueries } from "@tanstack/react-query";
import { useLessonsForSkill, type LessonSummary } from "@/features/exercise/hooks/use-lesson";
import { apiClient } from "@/shared/api/api-client";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { courseBlockTitle, courseSlug } from "../constants/course";
import { getPathBlocks } from "../path-blocks";
import { useSkills, useSkillTopics } from "./use-skill-tree";

export function useCoursePath() {
    const english = useHydrated() && navigator.language.toLowerCase().startsWith("en");
    const skills = useSkills();
    const course = skills.data?.find(skill => skill.slug === courseSlug);
    const topics = useSkillTopics(course?.skillId);
    const lessons = useLessonsForSkill(course?.slug);
    const blocks = getPathBlocks(topics.data ?? [], lessons.data).map(block => ({
        ...block, title: courseBlockTitle(block.title, english),
    }));

    // Older courses can give two topics the same order. Only those need an exact topic lookup.
    const ambiguous = lessons.data ? blocks.filter(block => !block.lessons) : [];
    const exact = useQueries({ queries: ambiguous.map(block => ({
        queryKey: ["lessons", "topic", block.topicId],
        queryFn: () => apiClient.get<LessonSummary[]>(`/topics/${block.topicId}/lessons`),
    })) });
    ambiguous.forEach((block, index) => { block.lessons = exact[index].data; });
    const failed = [skills, topics, lessons, ...exact].find(query => query.isLoadingError);
    const loading = [skills, topics, lessons, ...exact].some(query => query.isLoading);
    return { course, blocks, lessons, failed, loading };
}

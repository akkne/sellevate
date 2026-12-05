import Link from "next/link";
import { courseName } from "@/features/skills/constants/course";
import type { useCoursePath } from "@/features/skills/hooks/use-course-path";
import { pathHref } from "@/features/skills/path-blocks";
import { Icon } from "@/shared/components/icon";

export function ProfileCourse({ language, path }: { language: "ru" | "en"; path: ReturnType<typeof useCoursePath> }) {
    const { course, blocks, failed, loading } = path;
    const english = language === "en";
    return (
        <section aria-labelledby="profile-course" className="min-w-0">
            <div className="mb-4 flex flex-wrap items-center justify-between gap-x-4">
                <h2 id="profile-course" className="text-2xl font-bold tracking-tight">
                    <Link href="/tree" className="rounded-sm hover:underline focus-visible:outline-2">{courseName[language]}</Link>
                </h2>
                <Link href="/tree" className="inline-flex min-h-11 items-center gap-2 rounded-md text-sm font-bold hover:underline focus-visible:outline-2">
                    {english ? "Open course" : "Открыть курс"}<Icon name="arrow-right" size={16} />
                </Link>
            </div>
            {blocks.length > 0 && course && <ol className="divide-y divide-line border-y border-line-strong">
                {blocks.map(block => {
                    const done = block.lessons?.filter(lesson => lesson.status === "completed").length;
                    return <li key={block.topicId}>
                        <Link href={pathHref(course.slug, block)} className="group flex min-h-16 items-center gap-3 rounded-sm py-3 hover:bg-surface-3 focus-visible:outline-2 sm:gap-4">
                            <span aria-hidden="true" className="grid size-9 shrink-0 place-items-center rounded-lg bg-surface-3 font-mono text-sm font-semibold text-ink-2 group-hover:bg-primary group-hover:text-on-primary">
                                {String(block.number).padStart(2, "0")}
                            </span>
                            <span className="flex-1 text-[15px] leading-snug font-semibold"><span className="sr-only">{english ? "Block" : "Блок"} {block.number}. </span>{block.title}</span>
                            {block.lessons && <span className="whitespace-nowrap text-sm tabular-nums text-ink-3">
                                <span className="sr-only">{english ? "Lessons completed" : "Пройдено уроков"} </span>{done} / {block.lessons.length}
                            </span>}
                            <Icon name="chevron-right" size={16} className="mr-1 shrink-0 text-ink-3" />
                        </Link>
                    </li>;
                })}
            </ol>}
            {failed ? <p role="alert" className="mt-3 text-sm text-ink-2">
                {english ? "Couldn’t load course progress." : "Не удалось загрузить прогресс по курсу."}{" "}
                <button type="button" className="cursor-pointer font-semibold underline" onClick={() => failed.refetch()}>{english ? "Try again" : "Повторить"}</button>
            </p> : loading ? <p role="status" className="mt-3 text-sm text-ink-3">{english ? "Loading lessons…" : "Загружаем уроки…"}</p> :
                blocks.length === 0 && <p className="text-sm text-ink-3">{english ? "No course blocks available yet." : "Блоки курса пока недоступны."}</p>}
        </section>
    );
}

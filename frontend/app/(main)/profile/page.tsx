"use client";

import { useCoursePath } from "@/features/skills/hooks/use-course-path";
import { ProfileCourse } from "@/features/profile/components/profile-course";
import { useState, type CSSProperties, type ReactNode } from "react";
import { EditProfileModal } from "@/features/profile/components/edit-profile-modal";
import { ProfileAvatar } from "@/features/profile/components/profile-avatar";
import { ProfileVoice } from "@/features/profile/components/profile-voice";
import { useProfile } from "@/features/profile/hooks/use-profile";
import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { useHydrated } from "@/shared/hooks/use-hydrated";

const copy = {
    ru: {
        title: "Профиль", edit: "Редактировать профиль", accuracy: "Точность",
        lessons: "Пройдено уроков", founder: "Основатель", other: "Другое",
        loading: "Загрузка профиля", error: "Не удалось загрузить профиль",
        hint: "Проверь подключение и попробуй ещё раз.", retry: "Повторить",
        progressError: "Не удалось обновить точность.",
        changeAvatar: "Сменить аватар",
    },
    en: {
        title: "Profile", edit: "Edit profile", accuracy: "Accuracy",
        lessons: "Lessons completed", founder: "Founder", other: "Other",
        loading: "Loading profile", error: "Couldn’t load your profile",
        hint: "Check your connection and try again.", retry: "Try again",
        progressError: "Couldn’t update your accuracy.",
        changeAvatar: "Change avatar",
    },
};

function initials(name: string): string {
    const parts = name.trim().split(/\s+/);
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}

function ProfileMetric({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div className="flex min-w-0 flex-col-reverse items-start gap-1">
            <dt className="text-sm leading-tight font-medium text-white/75">{label}</dt>
            <dd className="text-3xl leading-none font-bold tracking-tight tabular-nums">{children}</dd>
        </div>
    );
}

export default function ProfilePage() {
    const hydrated = useHydrated();
    const language = hydrated && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const t = copy[language];
    const profile = useProfile();
    const path = useCoursePath();
    const summary = useProgressSummary();
    const [editOpen, setEditOpen] = useState(false);
    const person = profile.data;
    const personaLabels: Record<string, string> = {
        sdr: "SDR", account_executive: "Account Executive", account_manager: "Account Manager",
        founder: t.founder, other: t.other,
    };
    const avatarSrc = profile.avatarSrc;
    const totalLessons = path.course?.completedLessonCount;

    return (
        <div lang={language} className="min-h-full bg-surface-2 text-ink">
            <div className="mx-auto max-w-[1328px] px-4 pt-5 pb-10 sm:px-7 md:pt-8 xl:px-12 xl:pt-11">
                <div className="mb-5 flex flex-wrap items-center justify-between gap-x-3 gap-y-1 sm:mb-6">
                    <h1 className="screen-title">{t.title}</h1>
                </div>
                {profile.isLoading ? (
                    <div role="status" className="h-72 rounded-[24px] bg-surface-3 motion-safe:animate-pulse">
                        <span className="sr-only">{t.loading}</span>
                    </div>
                ) : !person ? (
                    <ErrorState title={t.error} message={t.hint} retryLabel={t.retry} onRetry={() => profile.refetch()} />
                ) : (
                    <>
                        <section aria-labelledby="profile-name" className="relative isolate overflow-hidden rounded-3xl bg-path-forest text-white">
                            <div aria-hidden="true" className="pointer-events-none absolute inset-y-0 right-0 -z-1 w-[28%] overflow-hidden [mask-image:linear-gradient(to_right,transparent,black_15%)] sm:w-[34%]">
                                <div className="absolute top-1/2 -right-4 flex h-32 w-32 -translate-y-1/2 -rotate-[28deg] items-center sm:right-[8%] sm:h-72 sm:w-80">
                                    {Array.from({ length: 32 }, (_, i) => (
                                        <span key={i} style={{ "--wave-height": `${34 + 59 * Math.sin(i / 6) ** 2}%` } as CSSProperties}
                                            className="h-(--wave-height) w-[28%] shrink-0 -mr-[25.4%] rounded-[50%] border-2 border-primary sm:border-[3px]" />
                                    ))}
                                </div>
                            </div>
                            <div className="relative w-[72%] px-5 pt-6 pb-5 sm:w-2/3 sm:px-8 sm:py-7">
                                <div className="flex flex-wrap items-center gap-4">
                                    <button type="button" title={t.changeAvatar} aria-label={t.changeAvatar} onClick={() => setEditOpen(true)}
                                        className="relative cursor-pointer rounded-2xl focus-visible:outline-2 focus-visible:outline-offset-4">
                                        <ProfileAvatar src={avatarSrc} initials={initials(person.displayName)} className="size-14 rounded-2xl text-2xl sm:size-16" />
                                        <span className="absolute -right-1 -bottom-1 grid size-5 place-items-center rounded-full bg-primary text-on-primary">
                                            <Icon name="edit" size={12} />
                                        </span>
                                    </button>
                                    {person.persona && <span className="text-sm font-semibold text-primary">{personaLabels[person.persona] ?? person.persona}</span>}
                                </div>
                                <h2 id="profile-name" className="mt-5 text-[clamp(2rem,4.4vw,4rem)] leading-none font-bold tracking-[-.04em] [overflow-wrap:anywhere]">{person.displayName}</h2>
                                <p className="mt-2 text-sm text-white/80 [overflow-wrap:anywhere]">{person.email}</p>
                            </div>
                            <div className="flex flex-wrap items-center justify-between gap-5 border-t border-white/15 bg-path-forest px-5 py-5 sm:px-8">
                                <dl className="flex flex-wrap gap-x-8 gap-y-3 sm:gap-x-14">
                                    <ProfileMetric label={t.accuracy}>{summary.data?.averageExerciseScore == null ? "—" : `${summary.data.averageExerciseScore}%`}</ProfileMetric>
                                    <ProfileMetric label={t.lessons}>{totalLessons ?? "—"}</ProfileMetric>
                                </dl>
                                <button type="button" aria-label={t.edit} title={t.edit} onClick={() => setEditOpen(true)}
                                    className="inline-flex min-h-11 cursor-pointer items-center min-w-11 justify-center gap-2 rounded-full border border-white/35 px-3 sm:px-4 text-sm font-semibold hover:bg-white/10 focus-visible:outline-2 focus-visible:outline-offset-2">
                                    <Icon name="edit" size={16} /><span className="hidden sm:inline">{t.edit}</span>
                                </button>
                            </div>
                        </section>
                        {summary.isError && <p role="alert" className="mt-3 text-sm text-ink-2">{t.progressError}{" "}
                            <button type="button" className="cursor-pointer font-semibold underline underline-offset-2" onClick={() => summary.refetch()}>{t.retry}</button>
                        </p>}
                        <div className="mt-7 grid items-start gap-7 md:mt-9 lg:grid-cols-[minmax(0,1.65fr)_minmax(0,1fr)] xl:gap-10">
                            <ProfileCourse language={language} path={path} />
                            <ProfileVoice language={language} />
                        </div>
                        {editOpen && <EditProfileModal initialName={person.displayName} initialPersona={person.persona}
                            avatarSrc={avatarSrc} avatarInitials={initials(person.displayName)}
                            onClose={() => setEditOpen(false)} />}
                    </>
                )}
            </div>
        </div>
    );
}

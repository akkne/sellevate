"use client";

import { useState, type ReactNode } from "react";
import { EditProfileModal } from "@/features/profile/components/edit-profile-modal";
import { ProfileAvatar } from "@/features/profile/components/profile-avatar";
import { ProfileSkills } from "@/features/profile/components/profile-skills";
import { ProfileVoice } from "@/features/profile/components/profile-voice";
import { useAvatarUpload } from "@/features/profile/hooks/use-avatar-upload";
import { useProfile } from "@/features/profile/hooks/use-profile";
import { useUpdateProfile } from "@/features/profile/hooks/use-update-profile";
import { ManageSkillsModal } from "@/features/skills/components/manage-skills-modal";
import { useProgressSummary } from "@/features/skills/hooks/use-progress-summary";
import { useSkills, useUpdateEnrolledSkills } from "@/features/skills/hooks/use-skill-tree";
import { ErrorState } from "@/shared/components/error-state";
import { Icon } from "@/shared/components/icon";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { resolveAvatarUrl } from "@/shared/utils/resolve-avatar-url";

const copy = {
    ru: {
        title: "Профиль", edit: "Редактировать профиль", accuracy: "Точность",
        skills: "Освоено навыков", lessons: "Пройдено уроков", founder: "Основатель", other: "Другое",
        loading: "Загрузка профиля", error: "Не удалось загрузить профиль",
        hint: "Проверь подключение и попробуй ещё раз.", retry: "Повторить",
        progressError: "Не удалось обновить точность и количество освоенных навыков.",
        photoError: "Не удалось загрузить фото.",
    },
    en: {
        title: "Profile", edit: "Edit profile", accuracy: "Accuracy",
        skills: "Skills mastered", lessons: "Lessons completed", founder: "Founder", other: "Other",
        loading: "Loading profile", error: "Couldn’t load your profile",
        hint: "Check your connection and try again.", retry: "Try again",
        progressError: "Couldn’t update your accuracy and mastered skill count.",
        photoError: "Couldn’t upload your photo.",
    },
};

function initials(name: string): string {
    const parts = name.trim().split(/\s+/);
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
}

function ProfileMetric({ label, children }: { label: string; children: ReactNode }) {
    return (
        <div className="flex min-w-0 flex-col gap-1 px-3 first:pl-0 last:pr-0 sm:px-6 lg:px-4 xl:px-6">
            <dt className="order-2 text-xs leading-tight font-medium text-ink-3 sm:text-sm">{label}</dt>
            <dd className="text-3xl leading-none font-semibold tracking-[-.045em] tabular-nums sm:text-[2.5rem]">{children}</dd>
        </div>
    );
}

export default function ProfilePage() {
    const hydrated = useHydrated();
    const language = hydrated && navigator.language.toLowerCase().startsWith("en") ? "en" : "ru";
    const t = copy[language];
    const profile = useProfile();
    const catalog = useSkills();
    const summary = useProgressSummary();
    const enrollment = useUpdateEnrolledSkills();
    const updateProfile = useUpdateProfile();
    const photo = useAvatarUpload();
    const [manageOpen, setManageOpen] = useState(false);
    const [editOpen, setEditOpen] = useState(false);
    const person = profile.data;
    const skills = catalog.data ?? [];
    const enrolled = skills.filter(skill => skill.status !== "locked");
    const displaySkills = enrolled.sort((a, b) => {
        const recentA = a.lastActivityAt ? Date.parse(a.lastActivityAt) : -Infinity;
        const recentB = b.lastActivityAt ? Date.parse(b.lastActivityAt) : -Infinity;
        return recentA === recentB ? a.sortOrder - b.sortOrder : recentB - recentA;
    }).slice(0, 6);

    function toggleEnrollment(slug: string) {
        if (slug === "sales-basics") return;
        const next = new Set(enrolled.map(skill => skill.slug));
        if (next.has(slug)) next.delete(slug);
        else next.add(slug);
        enrollment.mutate([...next]);
    }

    const personaLabels: Record<string, string> = {
        sdr: "SDR", account_executive: "Account Executive", account_manager: "Account Manager",
        founder: t.founder, other: t.other,
    };
    const avatar = person?.avatarUrl ? resolveAvatarUrl(person.avatarUrl) : undefined;
    const avatarSrc = avatar && photo.version ? `${avatar}${avatar.includes("?") ? "&" : "?"}v=${photo.version}` : avatar;
    const totalLessons = catalog.data?.reduce((sum, skill) => sum + skill.completedLessonCount, 0);

    return (
        <div lang={language} className="min-h-full bg-surface-2 text-ink">
            <div className="mx-auto max-w-[1328px] px-4 pt-5 pb-10 sm:px-7 md:pt-8 xl:px-12 xl:pt-11">
                <div className="mb-5 flex flex-wrap items-center justify-between gap-x-3 gap-y-1 sm:mb-6">
                    <h1 className="text-[1.75rem] leading-tight font-bold tracking-[-.045em] sm:text-4xl">{t.title}</h1>
                    {person && <button type="button" onClick={() => setEditOpen(true)}
                        className="inline-flex min-h-11 cursor-pointer items-center gap-2 rounded-full border border-line-2 bg-surface-3 px-4 text-sm font-semibold text-ink transition-colors hover:border-line-strong hover:bg-line-2 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink">
                        <Icon name="edit" size={16} />{t.edit}
                    </button>}
                </div>
                {profile.isLoading ? (
                    <div role="status" className="h-72 rounded-[24px] bg-surface-3 motion-safe:animate-pulse">
                        <span className="sr-only">{t.loading}</span>
                    </div>
                ) : !person ? (
                    <ErrorState title={t.error} message={t.hint} retryLabel={t.retry} onRetry={() => profile.refetch()} />
                ) : (
                    <>
                        <section aria-labelledby="profile-name" className="rounded-[24px] border border-line bg-surface text-ink sm:rounded-[30px]">
                            <div className="px-5 py-6 sm:px-8 sm:py-8 lg:grid lg:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)] lg:items-center lg:gap-8">
                                <div className="flex items-center gap-3 sm:gap-6">
                                    <ProfileAvatar src={avatarSrc} initials={initials(person.displayName)}
                                        className="size-14 rounded-[18px] text-xl sm:size-[78px] sm:rounded-[23px] sm:text-3xl" />
                                    <div className="min-w-0">
                                        <h2 id="profile-name" className="text-[clamp(2rem,3vw,2.75rem)] leading-[1.03] font-bold tracking-[-.045em] [overflow-wrap:anywhere]">{person.displayName}</h2>
                                        <div className="mt-2 flex flex-wrap items-center gap-x-3 gap-y-1 text-sm text-ink-3 sm:text-base">
                                            {person.persona && <span className="rounded-md bg-surface-3 px-2 py-0.5 text-xs font-semibold text-ink-2">{personaLabels[person.persona] ?? person.persona}</span>}
                                            <span className="min-w-0 [overflow-wrap:anywhere]">{person.email}</span>
                                        </div>
                                    </div>
                                </div>
                                <dl className="mt-6 grid grid-cols-3 divide-x divide-line-2 border-t border-line-2 pt-5 sm:mt-8 sm:pt-6 lg:mt-0 lg:border-t-0 lg:pt-0">
                                    <ProfileMetric label={t.accuracy}>
                                        {summary.data?.averageExerciseScore == null ? "—" : <>{summary.data.averageExerciseScore}<small className="ml-0.5 text-[.58em] text-ink-3">%</small></>}
                                    </ProfileMetric>
                                    <ProfileMetric label={t.skills}>
                                        {summary.data ? <>{summary.data.completedSkillCount}<small className="ml-1 text-[.58em] text-ink-3">/ {summary.data.totalSkillCount}</small></> : "—"}
                                    </ProfileMetric>
                                    <ProfileMetric label={t.lessons}>{totalLessons ?? "—"}</ProfileMetric>
                                </dl>
                            </div>
                        </section>
                        {photo.uploadError && !editOpen && <p role="alert" className="mt-3 text-sm text-ink-2">{t.photoError}</p>}
                        {summary.isError && <p role="alert" className="mt-3 text-sm text-ink-2">{t.progressError}{" "}
                            <button type="button" className="cursor-pointer font-semibold underline underline-offset-2" onClick={() => summary.refetch()}>{t.retry}</button>
                        </p>}
                        <div className="mt-4 grid items-start gap-4 sm:mt-6 sm:gap-5 lg:grid-cols-[minmax(0,1.65fr)_minmax(0,1fr)]">
                            <ProfileSkills language={language} skills={displaySkills} loading={catalog.isLoading} error={catalog.isLoadingError}
                                hasSkills={skills.length > 0} onRetry={() => catalog.refetch()} onManage={() => setManageOpen(true)} />
                            <ProfileVoice language={language} />
                        </div>
                        {manageOpen && <ManageSkillsModal language={language} skills={skills} onToggle={toggleEnrollment} isSaving={enrollment.isPending}
                            isError={enrollment.isError} onClose={() => setManageOpen(false)} />}
                        {editOpen && <EditProfileModal language={language} initialName={person.displayName} initialPersona={person.persona} avatarSrc={avatarSrc}
                            avatarInitials={initials(person.displayName)} uploading={photo.uploading} uploadError={photo.uploadError}
                            fileInputRef={photo.fileInputRef} onPickPhoto={photo.openFilePicker} onFileChange={photo.handleFileChange}
                            isSaving={updateProfile.isPending} isError={updateProfile.isError}
                            onSave={(displayName, persona) => updateProfile.mutate({ displayName, persona }, { onSuccess: () => setEditOpen(false) })}
                            onClose={() => setEditOpen(false)} />}
                    </>
                )}
            </div>
        </div>
    );
}

"use client";

import { useEffect, useRef, useState, type ChangeEvent, type FormEvent } from "react";
import { Button } from "@/shared/components/button";
import { Modal } from "@/shared/components/modal";
import { ProfileAvatar } from "./profile-avatar";
import { useUpdateProfile } from "../hooks/use-update-profile";
import { useHydrated } from "@/shared/hooks/use-hydrated";

const copy = {
    ru: {
        title: "Редактировать профиль", close: "Закрыть", changePhoto: "Изменить фото",
        photoHint: "PNG, JPG или WebP до 5 МБ",
        invalidFile: "Выбери PNG, JPG или WebP размером до 5 МБ.",
        name: "Имя", namePlaceholder: "Твоё имя", position: "Должность", unspecified: "Не указано",
        founder: "Основатель", other: "Другое", cancel: "Отмена", save: "Сохранить",
        saving: "Сохранение…", saveFailed: "Не удалось сохранить профиль. Попробуй ещё раз.",
    },
    en: {
        title: "Edit profile", close: "Close", changePhoto: "Change photo",
        photoHint: "PNG, JPG or WebP up to 5 MB",
        invalidFile: "Choose a PNG, JPG or WebP file up to 5 MB.",
        name: "Name", namePlaceholder: "Your name", position: "Job title", unspecified: "Not specified",
        founder: "Founder", other: "Other", cancel: "Cancel", save: "Save",
        saving: "Saving…", saveFailed: "Couldn’t save your profile. Try again.",
    },
};

const fieldStyle = "mt-1.5 block min-h-11 w-full rounded-xl border border-line-strong bg-surface-2 px-3 text-base font-normal text-ink placeholder:text-ink-3 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink";

const avatarNames = [
    ["Кудри", "Curls"], ["Каре", "Bob cut"], ["В шапке", "Beanie"],
    ["Кот", "Cat"], ["Лиса", "Fox"], ["Панда", "Panda"], ["Такса", "Dachshund"],
];

interface EditProfileModalProps {
    initialName: string;
    initialPersona: string | null;
    avatarSrc?: string | null;
    avatarInitials: string;
    onClose: () => void;
}

export function EditProfileModal({
    initialName, initialPersona, avatarSrc, avatarInitials, onClose,
}: EditProfileModalProps) {
    const english = useHydrated() && navigator.language.toLowerCase().startsWith("en");
    const t = english ? copy.en : copy.ru;
    const save = useUpdateProfile();
    const isSaving = save.isPending;
    const fileInputRef = useRef<HTMLInputElement>(null);
    const [avatar, setAvatar] = useState<File | string | null>(null);
    const [preview, setPreview] = useState<string | null>(null);
    const [invalidFile, setInvalidFile] = useState(false);
    useEffect(() => {
        if (preview?.startsWith("blob:")) return () => URL.revokeObjectURL(preview);
    }, [preview]);

    function pickFile(event: ChangeEvent<HTMLInputElement>) {
        const file = event.target.files?.[0];
        event.target.value = "";
        if (!file) return;
        const invalid = !["image/png", "image/jpeg", "image/webp"].includes(file.type)
            || file.size === 0 || file.size > 5 * 1024 * 1024;
        setInvalidFile(invalid);
        if (invalid) return;
        setAvatar(file);
        setPreview(URL.createObjectURL(file));
    }

    function pickPreset(src: string) {
        setInvalidFile(false);
        setAvatar(src);
        setPreview(src);
    }

    const [name, setName] = useState(initialName);
    const [persona, setPersona] = useState(initialPersona ?? "");
    const trimmedName = name.trim();
    const canSave = trimmedName.length > 0 && trimmedName.length <= 100 && !isSaving && !invalidFile;
    const personaLabels: Record<string, string> = {
        sdr: "SDR", account_executive: "Account Executive", account_manager: "Account Manager",
        founder: t.founder, other: t.other,
    };

    function handleSubmit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (!canSave) return;
        const details = trimmedName !== initialName || persona !== (initialPersona ?? "")
            ? { displayName: trimmedName, persona: persona || null }
            : undefined;
        save.mutate({ details, avatar }, { onSuccess: onClose });
    }

    return (
        <Modal open title={t.title} closeLabel={t.close} onClose={() => { if (!isSaving) onClose(); }}>
            <form onSubmit={handleSubmit} className="grid gap-4">
                <div className="flex flex-wrap items-center gap-4 rounded-2xl bg-surface-3 p-4">
                    <ProfileAvatar src={preview ?? avatarSrc} initials={avatarInitials} className="size-20 shrink-0 rounded-[18px] text-xl" />
                    <div className="min-w-0">
                        <Button type="button" variant="outline" size="sm" disabled={isSaving} onClick={() => fileInputRef.current?.click()}>
                            {t.changePhoto}
                        </Button>
                        <p className="mt-1.5 text-xs text-ink-3">{t.photoHint}</p>
                    </div>
                    <input ref={fileInputRef} type="file" accept="image/png,image/jpeg,image/webp"
                        aria-label={t.changePhoto} className="hidden" onChange={pickFile} />
                    {invalidFile && <p role="alert" className="w-full text-sm text-ink">{t.invalidFile}</p>}
                </div>
                <fieldset disabled={isSaving} className="min-w-0">
                    <legend className="mb-2 text-sm font-semibold">
                        {english ? "Choose an avatar" : "Выбрать аватар"}
                    </legend>
                    <div className="flex flex-wrap gap-3">
                        {avatarNames.map(([ru, en], index) => {
                            const label = english ? en : ru;
                            const src = `/stock-avatars/avatar-0${index}.png`;
                            return (
                                <button key={src} type="button" title={label} aria-label={label}
                                    aria-pressed={avatar === src} onClick={() => pickPreset(src)}
                                    className="size-16 cursor-pointer overflow-hidden rounded-2xl aria-pressed:ring-2 aria-pressed:ring-primary aria-pressed:ring-offset-2 sm:size-20 focus-visible:outline-2 focus-visible:outline-primary hover:ring-2 hover:ring-primary disabled:opacity-60"
                                >
                                    {/* eslint-disable-next-line @next/next/no-img-element */}
                                    <img src={src} alt="" width={80} height={80} className="size-full object-cover" />
                                </button>
                            );
                        })}
                    </div>
                    <p className="mt-2 text-xs text-ink-3">
                        {english ? "Choose an avatar, then click Save." : "Выбери аватар и нажми «Сохранить»."}
                    </p>
                </fieldset>

                <label className="block text-sm font-semibold text-ink">
                    {t.name}
                    <input className={fieldStyle} type="text" disabled={isSaving} value={name} required maxLength={100}
                        autoComplete="name" placeholder={t.namePlaceholder} onChange={event => setName(event.target.value)} />
                </label>
                <label className="block text-sm font-semibold text-ink">
                    {t.position}
                    <select className={fieldStyle} value={persona} disabled={isSaving} onChange={event => setPersona(event.target.value)}>
                        <option value="">{t.unspecified}</option>
                        {initialPersona && !Object.hasOwn(personaLabels, initialPersona) &&
                            <option value={initialPersona}>{initialPersona}</option>}
                        {Object.entries(personaLabels).map(([value, label]) =>
                            <option key={value} value={value}>{label}</option>
                        )}
                    </select>
                </label>
                {save.isError && <p role="alert" className="text-sm text-ink">{t.saveFailed}</p>}
                <div className="flex flex-wrap justify-end gap-2 border-t border-line pt-4">
                    <Button type="button" variant="ghost" disabled={isSaving} onClick={onClose}>{t.cancel}</Button>
                    <Button type="submit" disabled={!canSave}>{isSaving ? t.saving : t.save}</Button>
                </div>
            </form>
        </Modal>
    );
}

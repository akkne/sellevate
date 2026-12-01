"use client";

import { useState, type ChangeEvent, type FormEvent, type RefObject } from "react";
import { Button } from "@/shared/components/button";
import { Modal } from "@/shared/components/modal";
import { ProfileAvatar } from "./profile-avatar";

const copy = {
    ru: {
        title: "Редактировать профиль", close: "Закрыть", changePhoto: "Изменить фото",
        uploading: "Загрузка…", photoHint: "PNG, JPG или WebP до 5 МБ",
        uploadFailed: "Не удалось загрузить фото. Проверь файл и попробуй ещё раз.",
        name: "Имя", namePlaceholder: "Твоё имя", position: "Должность", unspecified: "Не указано",
        founder: "Основатель", other: "Другое", cancel: "Отмена", save: "Сохранить",
        saving: "Сохранение…", saveFailed: "Не удалось сохранить профиль. Попробуй ещё раз.",
    },
    en: {
        title: "Edit profile", close: "Close", changePhoto: "Change photo",
        uploading: "Uploading…", photoHint: "PNG, JPG or WebP up to 5 MB",
        uploadFailed: "Couldn’t upload your photo. Check the file and try again.",
        name: "Name", namePlaceholder: "Your name", position: "Job title", unspecified: "Not specified",
        founder: "Founder", other: "Other", cancel: "Cancel", save: "Save",
        saving: "Saving…", saveFailed: "Couldn’t save your profile. Try again.",
    },
};

const fieldStyle = "mt-1.5 block min-h-11 w-full rounded-xl border border-line-strong bg-surface-2 px-3 text-base font-normal text-ink placeholder:text-ink-3 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ink";

interface EditProfileModalProps {
    language?: keyof typeof copy;
    initialName: string;
    initialPersona: string | null;
    avatarSrc?: string | null;
    avatarInitials: string;
    uploading: boolean;
    uploadError: string | null;
    fileInputRef: RefObject<HTMLInputElement | null>;
    onPickPhoto: () => void;
    onFileChange: (event: ChangeEvent<HTMLInputElement>) => void;
    isSaving: boolean;
    isError: boolean;
    onSave: (displayName: string, persona: string | null) => void;
    onClose: () => void;
}

export function EditProfileModal({
    language = "ru", initialName, initialPersona, avatarSrc, avatarInitials, uploading, uploadError,
    fileInputRef, onPickPhoto, onFileChange, isSaving, isError, onSave, onClose,
}: EditProfileModalProps) {
    const t = copy[language];
    const [name, setName] = useState(initialName);
    const [persona, setPersona] = useState(initialPersona ?? "");
    const trimmedName = name.trim();
    const canSave = trimmedName.length > 0 && trimmedName.length <= 100 && !isSaving;
    const personaLabels: Record<string, string> = {
        sdr: "SDR", account_executive: "Account Executive", account_manager: "Account Manager",
        founder: t.founder, other: t.other,
    };

    function handleSubmit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        if (canSave) onSave(trimmedName, persona || null);
    }

    return (
        <Modal open title={t.title} closeLabel={t.close} onClose={onClose}>
            <form onSubmit={handleSubmit} className="grid gap-4">
                <div className="flex flex-wrap items-center gap-4 rounded-2xl bg-surface-3 p-4">
                    <ProfileAvatar src={avatarSrc} initials={avatarInitials} className="size-[60px] shrink-0 rounded-[18px] text-xl" />
                    <div className="min-w-0">
                        <Button type="button" variant="outline" size="sm" disabled={uploading} onClick={onPickPhoto}>
                            {uploading ? t.uploading : t.changePhoto}
                        </Button>
                        <p className="mt-1.5 text-xs text-ink-3">{t.photoHint}</p>
                    </div>
                    <input ref={fileInputRef} type="file" accept="image/png,image/jpeg,image/webp"
                        aria-label={t.changePhoto} className="hidden" onChange={onFileChange} />
                    {uploadError && <p role="alert" className="w-full text-sm text-ink">{t.uploadFailed}</p>}
                </div>
                <label className="block text-sm font-semibold text-ink">
                    {t.name}
                    <input className={fieldStyle} type="text" value={name} required maxLength={100}
                        autoComplete="name" placeholder={t.namePlaceholder} onChange={event => setName(event.target.value)} />
                </label>
                <label className="block text-sm font-semibold text-ink">
                    {t.position}
                    <select className={fieldStyle} value={persona} onChange={event => setPersona(event.target.value)}>
                        <option value="">{t.unspecified}</option>
                        {initialPersona && !Object.hasOwn(personaLabels, initialPersona) &&
                            <option value={initialPersona}>{initialPersona}</option>}
                        {Object.entries(personaLabels).map(([value, label]) =>
                            <option key={value} value={value}>{label}</option>
                        )}
                    </select>
                </label>
                {isError && <p role="alert" className="text-sm text-ink">{t.saveFailed}</p>}
                <div className="flex flex-wrap justify-end gap-2 border-t border-line pt-4">
                    <Button type="button" variant="ghost" onClick={onClose}>{t.cancel}</Button>
                    <Button type="submit" disabled={!canSave}>{isSaving ? t.saving : t.save}</Button>
                </div>
            </form>
        </Modal>
    );
}

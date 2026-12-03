"use client";

import { useEffect, useState } from "react";
import { useHydrated } from "@/shared/hooks/use-hydrated";
import { Icon } from "@/shared/components/icon";

/** Persona slug → human label, in dropdown order. Mirrors the backend allow-list. */
const PERSONA_OPTIONS: { value: string; label: string }[] = [
    { value: "sdr", label: "SDR" },
    { value: "account_executive", label: "Account Executive" },
    { value: "account_manager", label: "Account Manager" },
    { value: "founder", label: "Основатель" },
    { value: "other", label: "Другое" },
];

const avatarNames = [
    ["Кудри", "Curls"], ["Каре", "Bob cut"], ["В шапке", "Beanie"],
    ["Кот", "Cat"], ["Лиса", "Fox"], ["Панда", "Panda"], ["Такса", "Dachshund"],
];

interface EditProfileModalProps {
    initialName: string;
    initialPersona: string | null;
    /** Current avatar image URL (already cache-busted), or null to show initials. */
    avatarSrc?: string | null;
    avatarInitials: string;
    uploading: boolean;
    uploadError: string | null;
    fileInputRef: React.RefObject<HTMLInputElement | null>;
    onPickPhoto: () => void;
    onSelectPreset: (src: string) => void;
    onFileChange: (e: React.ChangeEvent<HTMLInputElement>) => void;
    isSaving: boolean;
    isError: boolean;
    onSave: (displayName: string, persona: string | null) => void;
    onClose: () => void;
}

export function EditProfileModal({
    initialName,
    initialPersona,
    avatarSrc,
    avatarInitials,
    uploading,
    uploadError,
    fileInputRef,
    onPickPhoto,
    onSelectPreset,
    onFileChange,
    isSaving,
    isError,
    onSave,
    onClose,
}: EditProfileModalProps) {
    const english = useHydrated() && navigator.language.toLowerCase().startsWith("en");
    const [name, setName] = useState(initialName);
    const [persona, setPersona] = useState(initialPersona ?? "");

    useEffect(() => {
        const handleKeyDown = (event: KeyboardEvent) => {
            if (event.key === "Escape") onClose();
        };
        document.addEventListener("keydown", handleKeyDown);
        return () => document.removeEventListener("keydown", handleKeyDown);
    }, [onClose]);

    const trimmedName = name.trim();
    const canSave = trimmedName.length > 0 && trimmedName.length <= 100 && !isSaving;

    function handleSubmit(event: React.FormEvent) {
        event.preventDefault();
        if (!canSave) return;
        onSave(trimmedName, persona === "" ? null : persona);
    }

    return (
        <div
            className="modal-overlay"
            onClick={onClose}
            role="dialog"
            aria-modal="true"
            aria-label="Редактировать профиль"
        >
            <form
                className="modal fade-up"
                style={{ maxWidth: 460 }}
                onClick={(e) => e.stopPropagation()}
                onSubmit={handleSubmit}
            >
                <div className="modal-head">
                    <h3 className="h3" style={{ margin: 0 }}>Редактировать профиль</h3>
                    <button
                        type="button"
                        className="icon-btn"
                        onClick={onClose}
                        aria-label="Закрыть"
                    >
                        <Icon name="close" size="md" />
                    </button>
                </div>

                <div className="modal-body" style={{ display: "flex", flexDirection: "column", gap: 18 }}>
                    {/* Photo */}
                    <div className="epm-photo-row">
                        <div className="pv2-avatar-ring epm-photo-avatar">
                            <div className="pv2-avatar-inner">
                                {avatarSrc ? (
                                    // eslint-disable-next-line @next/next/no-img-element
                                    <img src={avatarSrc} alt={initialName} />
                                ) : (
                                    avatarInitials
                                )}
                                {uploading && (
                                    <div className="pv2-avatar-overlay">
                                        <div className="pv2-spinner" />
                                    </div>
                                )}
                            </div>
                        </div>
                        <div style={{ display: "flex", flexDirection: "column", gap: 4 }}>
                            <button
                                type="button"
                                className="btn btn-outline btn-sm"
                                onClick={uploading ? undefined : onPickPhoto}
                                disabled={uploading}
                            >
                                {uploading ? "Загрузка…" : "Изменить фото"}
                            </button>
                            <span style={{ fontSize: 11.5, color: "var(--ink-4)" }}>
                                PNG, JPG или WebP · до 5 МБ
                            </span>
                            {uploadError && (
                                <span style={{ fontSize: 11.5, color: "var(--heart)" }}>
                                    {uploadError}
                                </span>
                            )}
                        </div>
                        <input
                            ref={fileInputRef}
                            type="file"
                            accept="image/png,image/jpeg,image/webp"
                            style={{ display: "none" }}
                            onChange={onFileChange}
                        />
                    </div>

                    <fieldset disabled={uploading || isSaving} className="min-w-0">
                        <legend className="mb-2 text-sm font-semibold">
                            {english ? "Choose an avatar" : "Выбрать аватар"}
                        </legend>
                        <div className="flex flex-wrap gap-2">
                            {avatarNames.map(([ru, en], index) => {
                                const label = english ? en : ru;
                                const src = `/stock-avatars/avatar-0${index}.png`;
                                return (
                                    <button key={src} type="button" title={label} aria-label={label}
                                        onClick={() => onSelectPreset(src)}
                                        className="size-11 overflow-hidden rounded-xl focus-visible:outline-2 focus-visible:outline-primary hover:ring-2 hover:ring-primary disabled:opacity-60"
                                    >
                                        {/* eslint-disable-next-line @next/next/no-img-element */}
                                        <img src={src} alt="" width={44} height={44} />
                                    </button>
                                );
                            })}
                        </div>
                        <p className="mt-2 text-xs text-ink-3" role="status">
                            {english ? "Your avatar changes immediately." : "Аватар меняется сразу после выбора."}
                        </p>
                    </fieldset>

                    {/* Name */}
                    <label className="epm-field-label">
                        Имя
                        <input
                            className="field"
                            type="text"
                            value={name}
                            maxLength={100}
                            placeholder="Твоё имя"
                            onChange={(e) => setName(e.target.value)}
                            autoFocus
                        />
                    </label>

                    {/* Position / persona */}
                    <label className="epm-field-label">
                        Должность
                        <select
                            className="field"
                            value={persona}
                            onChange={(e) => setPersona(e.target.value)}
                        >
                            <option value="">Не указано</option>
                            {PERSONA_OPTIONS.map((option) => (
                                <option key={option.value} value={option.value}>
                                    {option.label}
                                </option>
                            ))}
                        </select>
                    </label>

                    {isError && (
                        <p style={{ fontSize: 12, color: "var(--heart)", margin: 0, textAlign: "center" }}>
                            Не удалось сохранить. Попробуй ещё раз.
                        </p>
                    )}
                </div>

                <div className="modal-foot" style={{ display: "flex", justifyContent: "flex-end", gap: 10 }}>
                    <button type="button" className="btn btn-ghost" onClick={onClose}>
                        Отмена
                    </button>
                    <button type="submit" className="btn btn-primary" disabled={!canSave}>
                        {isSaving ? "Сохранение…" : "Сохранить"}
                    </button>
                </div>
            </form>
        </div>
    );
}

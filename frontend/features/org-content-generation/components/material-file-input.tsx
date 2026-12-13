"use client";

import { useState } from "react";

interface MaterialFileInputProps {
    disabled: boolean;
    onReading: (reading: boolean) => void;
    onImport: (text: string, fileName: string) => void;
}

export function MaterialFileInput({ disabled, onReading, onImport }: MaterialFileInputProps) {
    const [status, setStatus] = useState("");
    const [error, setError] = useState("");

    async function importFile(file: File) {
        onReading(true);
        setError("");
        setStatus(`Читаем «${file.name}»…`);
        try {
            const { readMaterialFile } = await import("../utils/material-file").catch(() => {
                throw new Error("Не удалось загрузить обработчик файлов. Обновите страницу и попробуйте ещё раз.");
            });
            const text = await readMaterialFile(file);
            onImport(text, file.name);
            setStatus(`Текст из «${file.name}» добавлен. Его можно отредактировать.`);
        } catch (reason) {
            setStatus("");
            setError(reason instanceof Error ? reason.message : "Не удалось открыть файл. Попробуйте ещё раз.");
        } finally {
            onReading(false);
        }
    }

    return (
        <div className="space-y-1.5">
            <label className="inline-flex min-h-10 cursor-pointer items-center rounded-xl border border-line bg-surface px-3 text-sm font-semibold text-ink hover:border-line-strong focus-within:outline-2 focus-within:outline-primary has-disabled:cursor-default has-disabled:opacity-60">
                Добавить PPTX или PDF
                <input type="file" className="sr-only" disabled={disabled}
                    accept=".pptx,.pdf,application/pdf,application/vnd.openxmlformats-officedocument.presentationml.presentation"
                    onChange={event => {
                        const file = event.currentTarget.files?.[0];
                        event.currentTarget.value = "";
                        if (file) void importFile(file);
                    }} />
            </label>
            <p className="text-xs text-ink-3">До 25 МБ. Для PDF нужен текстовый слой.</p>
            <p role="status" className="text-xs text-ink-2 empty:hidden">{status}</p>
            {error && <p role="alert" className="text-xs text-bad">{error}</p>}
        </div>
    );
}

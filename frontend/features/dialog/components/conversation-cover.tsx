"use client";

import { DialogueMark, VoiceSignal } from "./conversation-marks";

interface ConversationCoverProps {
    variant: "chat" | "voice";
    title?: string;
    description?: string | null;
    compact?: boolean;
}

export function ConversationCover({ variant, title, description, compact = false }: ConversationCoverProps) {
    const voice = variant === "voice";
    const label = voice ? ("Голосовой звонок") : ("Чат с ИИ");
    const displayTitle = title || ("Начни разговор");
    const detail = description || (!voice && ("Представься и расскажи клиенту, почему звонишь."));
    return (
        <header className={`conversation-cover conversation-cover--${variant}${compact ? " is-compact" : ""}`}>
            <div className="conversation-copy">
                <span className="conversation-medium">{label}</span>
                <h1 className="conversation-title">{displayTitle}</h1>
                {detail && !compact && <p className="conversation-detail">{detail}</p>}
            </div>
            {voice ? <VoiceSignal /> : <DialogueMark />}
        </header>
    );
}

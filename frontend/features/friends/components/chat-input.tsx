"use client";

import { useFriendCopy } from "../hooks/use-friend-copy";
import { useState, type KeyboardEvent } from "react";
import { Icon } from "@/shared/components/icon";

interface ChatInputProps {
    // Returns whether the send actually succeeded. The composer only clears the draft on
    // `true` — on `false` the typed text stays put so a rejected message is never presented
    // as sent (docs/AUDIT_SILENT_WRITES.md W-1).
    onSend: (content: string) => Promise<boolean>;
    disabled?: boolean;
}

/** V2 rail chat composer — token-based, matches design §3.4 composer spec. */
export function RailChatInput({ onSend, disabled }: ChatInputProps) {
    const t = useFriendCopy();
    const [value, setValue] = useState("");

    async function handleSend() {
        const trimmed = value.trim();
        if (disabled || !trimmed) return;
        const succeeded = await onSend(trimmed);
        if (succeeded) setValue("");
    }

    function handleKeyDown(e: KeyboardEvent<HTMLTextAreaElement>) {
        if (e.key === "Enter" && !e.shiftKey && !e.nativeEvent.isComposing) {
            e.preventDefault();
            handleSend();
        }
    }

    return (
        <div className="frd-composer">
            <textarea
                value={value}
                onChange={(e) => setValue(e.target.value)}
                onKeyDown={handleKeyDown}
                placeholder={t.compose}
                maxLength={4000}
                rows={1}
                disabled={disabled}
                className="frd-composer-input"
                aria-label={t.body}
            />
            <button
                onClick={handleSend}
                disabled={disabled || !value.trim()}
                className="frd-composer-send"
                aria-label={t.send}
            >
                <Icon name="send" size={16} />
            </button>
        </div>
    );
}

// Legacy alias for any existing import of ChatInput
export { RailChatInput as ChatInput };

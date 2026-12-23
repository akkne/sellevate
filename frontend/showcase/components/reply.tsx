import { useEffect, useLayoutEffect, useRef } from "react";
import { Icon } from "@/shared/components/icon";
import { useSession } from "../session";

export function Channels({ index, short = false }: { index: number; short?: boolean }) {
    const { go, actor, meeting } = useSession();
    const resume = Boolean(meeting.data.drafts[`${actor.id}/call/${index}`]);
    const enter = (voice: boolean) => go({ page: "practice", activity: { kind: "call", index }, voice });
    return <div className="channel-actions">
        <button className="demo-primary" onClick={() => enter(true)}>
            <Icon name="phone" size={17}/>{resume && !short ? "Продолжить звонок" : "Позвонить"}
        </button>
        <button className="demo-control" onClick={() => enter(false)}>
            <Icon name="message" size={17}/>{short ? "Чат" : resume ? "Продолжить чат" : "Начать чат"}
        </button>
    </div>;
}

export function AnswerField({ text, change, send, disabled, label, focus }: {
    text: string; change: (value: string) => void; send: (text: string) => void;
    disabled: boolean; label?: string; focus?: boolean;
}) {
    const field = useRef<HTMLTextAreaElement>(null);
    useEffect(() => {
        if (focus && !disabled && window.innerWidth >= 768) field.current?.focus({ preventScroll: true });
    }, [focus, disabled]);
    useLayoutEffect(() => {
        const input = field.current;
        if (!input) return;
        const fit = () => {
            input.style.height = "auto";
            input.style.height = `${input.scrollHeight}px`;
        };
        fit();
        let width = input.clientWidth;
        const observer = new ResizeObserver(() => {
            if (input.clientWidth === width) return;
            width = input.clientWidth;
            fit();
        });
        observer.observe(input);
        return () => observer.disconnect();
    }, [text]);
    return <form className="message-box" onSubmit={event => {
        event.preventDefault();
        if (!disabled && text.trim()) send(text.trim());
    }}>
        <textarea rows={1} ref={field} maxLength={1500} aria-label="Ваш ответ" placeholder="Напишите ответ…"
            value={text} onChange={event => change(event.currentTarget.value)}
            onKeyDown={event => {
                if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing && window.innerWidth >= 768) {
                    event.preventDefault();
                    event.currentTarget.form?.requestSubmit();
                }
            }}/>
        <button type="submit" disabled={disabled || !text.trim()} aria-label={label || "Отправить"} className="send-message">
            {label || <Icon name="send" size={18}/>}
        </button>
    </form>;
}

export function SoundWave({ scope }: { scope: AnalyserNode | null }) {
    const canvas = useRef<HTMLCanvasElement>(null);
    useEffect(() => {
        const element = canvas.current;
        const drawing = element?.getContext("2d");
        if (!element || !drawing) return;
        const values = new Uint8Array(scope?.fftSize ?? 0);
        const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
        let frame = 0;
        function draw() {
            if (!element || !drawing) return;
            scope?.getByteTimeDomainData(values);
            drawing.clearRect(0, 0, element.width, element.height);
            drawing.lineCap = "round";
            drawing.strokeStyle = scope ? "#cbf976" : "#b9cecc";
            drawing.lineWidth = 6;
            for (let i = 0; i < 47; i++) {
                let peak = 0;
                for (let j = 0; j < 10; j++) peak = Math.max(peak, Math.abs((values[i * 10 + j] ?? 128) - 128));
                const height = scope ? Math.min(42, peak * 1.4) * Math.sin((i + 1) * Math.PI / 48) : 0;
                drawing.beginPath();
                drawing.moveTo(6 + i * 12, 48 - height - 1);
                drawing.lineTo(6 + i * 12, 48 + height + 1);
                drawing.stroke();
            }
            if (scope && !reduced) frame = requestAnimationFrame(draw);
        }
        draw();
        return () => cancelAnimationFrame(frame);
    }, [scope]);
    return <canvas aria-hidden="true" ref={canvas} className="sound-wave" width={564} height={96}/>;
}

"use client";

import { useId, useState } from "react";
import { Icon } from "@/shared/components/icon";
import { Modal } from "@/shared/components/modal";
import { writeDateInput } from "../utils/schedule-input";

const monthFormat = new Intl.DateTimeFormat("ru-RU", { month: "long", year: "numeric" });
const dayFormat = new Intl.DateTimeFormat("ru-RU", { dateStyle: "long" });
const weekdays = ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"];

interface AssignmentDateFieldProps {
    label: string;
    value: string;
    onChange: (value: string) => void;
    withTime?: boolean;
    disabled: boolean;
    hint: string;
    error?: string | null;
}

export function AssignmentDateField({ label, value, onChange, withTime, disabled, hint, error }: AssignmentDateFieldProps) {
    const id = useId();
    const [open, setOpen] = useState(false);
    const [month, setMonth] = useState(() => new Date());
    const [selected, setSelected] = useState("");
    const [time, setTime] = useState("09:00");
    const [dateValue, timeValue] = value.split("T");
    const display = dateValue ? dayFormat.format(new Date(dateValue + "T12:00")) : "Выбрать дату";

    function openCalendar() {
        const initial = dateValue ? new Date(dateValue + "T12:00") : new Date();
        setMonth(new Date(initial.getFullYear(), initial.getMonth(), 1));
        setSelected(dateValue || writeDateInput(initial.toISOString()));
        setTime(timeValue || "09:00");
        setOpen(true);
    }

    function commit(next: string) {
        onChange(next);
        setOpen(false);
    }

    function moveMonth(offset: number) {
        setMonth(new Date(month.getFullYear(), month.getMonth() + offset, 1));
    }

    const days = new Date(month.getFullYear(), month.getMonth() + 1, 0).getDate();
    const offset = (new Date(month.getFullYear(), month.getMonth(), 1).getDay() + 6) % 7;

    return <div className="min-w-0">
        <label htmlFor={id} className="mb-1.5 block text-sm font-medium text-ink">{label}</label>
        <button id={id} type="button" disabled={disabled} onClick={openCalendar} aria-haspopup="dialog"
            aria-expanded={open} aria-describedby={id + "-hint"}
            className="assignment-date-trigger flex min-h-11 w-full items-center justify-between gap-2 rounded-xl border bg-surface px-3 text-left text-sm text-ink">
            <span>{display}{timeValue && `, ${timeValue}`}</span>
            <Icon name="chevron-down" size="sm" />
        </button>
        <p id={id + "-hint"} className={error ? "mt-1.5 text-xs text-bad" : "mt-1.5 text-xs text-ink-3"}>{error || hint}</p>
        <Modal open={open} onClose={() => setOpen(false)} title={label} size="sm" footer={<>
            {value && <button type="button" className="mr-auto text-sm text-ink-2 underline" onClick={() => commit("")}>Очистить</button>}
            <button type="button" className="assignment-confirm" disabled={withTime && !time}
                onClick={() => commit(withTime ? selected + "T" + time : selected)}>Готово</button>
        </>}>
            <div className="mb-3 flex items-center justify-between">
                <button type="button" aria-label="Предыдущий месяц" className="grid size-9 place-items-center rounded-lg hover:bg-surface-2" onClick={() => moveMonth(-1)}><Icon name="chevron-left" size="sm" /></button>
                <span aria-live="polite" className="font-semibold capitalize text-ink">{monthFormat.format(month)}</span>
                <button type="button" aria-label="Следующий месяц" className="grid size-9 place-items-center rounded-lg hover:bg-surface-2" onClick={() => moveMonth(1)}><Icon name="chevron-right" size="sm" /></button>
            </div>
            <div className="grid grid-cols-7 gap-1 text-center">
                {weekdays.map(day => <span key={day} aria-hidden="true" className="pb-1 text-xs text-ink-3">{day}</span>)}
                {Array.from({ length: days }, (_, index) => {
                    const day = new Date(month.getFullYear(), month.getMonth(), index + 1, 12);
                    const key = writeDateInput(day.toISOString());
                    return <button key={key} type="button" aria-label={dayFormat.format(day)} aria-pressed={selected === key}
                        style={index === 0 ? { gridColumnStart: offset + 1 } : undefined}
                        className="min-h-9 rounded-lg text-sm text-ink hover:bg-surface-2 aria-pressed:bg-info/15 aria-pressed:font-bold aria-pressed:text-info"
                        onClick={() => setSelected(key)}>{index + 1}</button>;
                })}
            </div>
            {withTime && <label className="mt-4 flex items-center justify-between gap-3 border-t border-line pt-3">
                Время открытия<input type="time" value={time} onChange={event => setTime(event.target.value)} className="rounded-lg border bg-surface px-3 py-2" />
            </label>}
        </Modal>
    </div>;
}

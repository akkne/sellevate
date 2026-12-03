interface PracticeCheckpoint {
    correctAnswerCount: number;
    startTime: number;
}

export function readPracticeCheckpoint(key: string, maximumCorrect: number): PracticeCheckpoint | null {
    try {
        const raw = sessionStorage.getItem(key);
        if (!raw) return null;
        const saved = JSON.parse(raw);
        if (!saved || !Number.isInteger(saved.correctAnswerCount) || saved.correctAnswerCount < 0 || saved.correctAnswerCount > maximumCorrect
            || !Number.isSafeInteger(saved.startTime) || saved.startTime <= 0 || saved.startTime > Date.now()) return null;
        return { correctAnswerCount: saved.correctAnswerCount, startTime: saved.startTime };
    } catch { return null; }
}

export function writePracticeCheckpoint(key: string, value: PracticeCheckpoint | null) {
    try {
        if (value) sessionStorage.setItem(key, JSON.stringify(value));
        else sessionStorage.removeItem(key);
    } catch { /* Browser storage can be unavailable; the active session continues in memory. */ }
}

import { execFile } from "node:child_process";
import { existsSync } from "node:fs";
import { join } from "node:path";

export const maxBytes = 44 + 32_000 * 31;

export function isRecording(audio) {
    return audio.length >= 44 + 3200 && audio.length <= maxBytes &&
        audio.toString("ascii", 0, 4) === "RIFF" && audio.readUInt32LE(4) === audio.length - 8 &&
        audio.toString("ascii", 8, 16) === "WAVEfmt " && audio.readUInt32LE(16) === 16 &&
        audio.readUInt16LE(20) === 1 && audio.readUInt16LE(22) === 1 && audio.readUInt32LE(24) === 16000 &&
        audio.readUInt32LE(28) === 32000 && audio.readUInt16LE(32) === 2 && audio.readUInt16LE(34) === 16 &&
        audio.toString("ascii", 36, 40) === "data" && audio.readUInt32LE(40) === audio.length - 44 &&
        audio.length % 2 === 0;
}

// Only fixed local paths and arguments. Audio is piped directly to whisper.cpp.
export function localVoice(directory) {
    const binary = join(directory, process.platform === "win32" ? "whisper-cli.exe" : "whisper-cli");
    const model = join(directory, "ggml-base.bin");
    if (!existsSync(binary) || !existsSync(model)) return null;

    return (audio, signal) => new Promise((resolve, reject) => {
        const child = execFile(binary, ["-m", model, "-t", "3", "-l", "ru", "-np", "-nt", "-ng", "-f", "-", "-otxt", "-of", "-"],
            { timeout: 25_000, maxBuffer: 65536, signal },
            (error, output) => error ? reject(error) : resolve(output.trim()));
        child.stdin.on("error", reject);
        child.stdin.end(audio);
    });
}

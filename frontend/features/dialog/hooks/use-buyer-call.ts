import { useVoiceConfig } from "@/features/voice/hooks/use-voice-config";
import { isWebSpeechSupported } from "@/features/voice/services/web-speech-client";

/** Check before creating a single-use session. The call page rechecks availability when it opens. */
export function useBuyerCall(modeEnabled?: boolean) {
    const { data } = useVoiceConfig();
    return !!(modeEnabled && data?.enabled && isWebSpeechSupported());
}

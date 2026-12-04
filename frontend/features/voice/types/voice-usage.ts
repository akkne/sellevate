export interface VoiceUsage {
    accountLimitSeconds: number;
    accountRemainingSeconds: number;
    dailyUsedSeconds: number;
    dailyLimitSeconds: number;
    monthlyUsedSeconds: number;
    monthlyLimitSeconds: number;
    dailyExceeded: boolean;
    monthlyExceeded: boolean;
}

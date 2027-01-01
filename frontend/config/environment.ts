export const EnvironmentConfiguration = {
    apiBaseUrl: process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5001",
    googleClientId: process.env.NEXT_PUBLIC_GOOGLE_CLIENT_ID ?? "",
} as const;

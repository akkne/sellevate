"use client";

import { createContext, useContext } from "react";

import { englishText, russianText, type InterfaceText } from "../utils/interface-text";

export const InterfaceLanguage = createContext<"ru" | "en">("ru");

export function useInterfaceText(): InterfaceText {
    return useContext(InterfaceLanguage) === "en" ? englishText : russianText;
}

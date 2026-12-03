"use client";

import { createContext, useContext } from "react";

export const OrganizationWorkspace = createContext("/org");

export function useOrganizationWorkspace() {
    return useContext(OrganizationWorkspace);
}

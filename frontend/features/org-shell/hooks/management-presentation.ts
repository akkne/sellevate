"use client";

import { createContext } from "react";
import type { ManagementPrint } from "../constants/navigation";

export const ManagementPresentation = createContext<ManagementPrint | null>(null);

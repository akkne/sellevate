"use client";

import type { ComponentProps } from "react";
import { ErrorState } from "@/shared/components/error-state";
import { useAdminText } from "../hooks/use-admin-text";

export function AdminErrorState(props: ComponentProps<typeof ErrorState>) {
    const tr = useAdminText();
    return <ErrorState
        title={tr("Something went wrong")}
        message={tr("Couldn’t load the data. Check your connection and try again.")}
        retryLabel={tr("Retry")}
        {...props}
    />;
}

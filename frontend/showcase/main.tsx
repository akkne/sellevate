import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import "@fontsource-variable/hanken-grotesk";
import "./showcase.css";
import { Showcase } from "./showcase";

createRoot(document.getElementById("showcase")!).render(
    <StrictMode><Showcase /></StrictMode>
);

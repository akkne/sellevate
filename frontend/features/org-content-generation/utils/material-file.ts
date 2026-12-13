import { strFromU8, unzipSync } from "fflate";

const MAX_FILE_BYTES = 25 * 1024 * 1024;
const MAX_SLIDE_XML_BYTES = 32 * 1024 * 1024;
const MAX_EXTRACTED_CHARACTERS = 600_000;

class MaterialFileError extends Error {}

function appendSection(sections: string[], label: string, text: string, length: number) {
    const content = text.trim();
    if (!content) return length;
    const section = `${label}\n${content}`;
    const nextLength = length + section.length + 2;
    if (nextLength > MAX_EXTRACTED_CHARACTERS) {
        throw new MaterialFileError("В документе слишком много текста. Выберите часть страниц или слайдов и сохраните их отдельным файлом.");
    }
    sections.push(section);
    return nextLength;
}

function readXml(data: Uint8Array | undefined) {
    if (!data) throw new Error("Missing presentation part");
    const xml = new DOMParser().parseFromString(strFromU8(data), "application/xml");
    if (xml.getElementsByTagName("parsererror").length) throw new Error("Invalid presentation XML");
    return xml;
}

function readPresentation(bytes: Uint8Array) {
    let expanded = 0;
    const files = unzipSync(bytes, {
        filter: (entry) => {
            if (!/^ppt\/(?:presentation\.xml|_rels\/presentation\.xml\.rels|slides\/[^/]+\.xml)$/i.test(entry.name)) return false;
            expanded += entry.originalSize;
            if (expanded > MAX_SLIDE_XML_BYTES) throw new MaterialFileError("Презентация слишком велика для чтения. Разделите её на части.");
            return true;
        },
    });
    const manifest = readXml(files["ppt/presentation.xml"]);
    const relationships = readXml(files["ppt/_rels/presentation.xml.rels"]);
    const slidePaths = new Map<string, string>();
    for (const rel of relationships.getElementsByTagNameNS("*", "Relationship")) {
        const target = rel.getAttribute("Target");
        const id = rel.getAttribute("Id");
        if (id && target && rel.getAttribute("Type")?.endsWith("/slide") && rel.getAttribute("TargetMode") !== "External") {
            const path = new URL(target, "https://presentation.invalid/ppt/presentation.xml").pathname.slice(1);
            slidePaths.set(id, decodeURIComponent(path));
        }
    }

    const sections: string[] = [];
    let length = 0;
    const slides = Array.from(manifest.getElementsByTagNameNS("*", "sldId"));
    for (const [index, slide] of slides.entries()) {
        const reference = Array.from(slide.attributes).find(attr => attr.localName === "id" && attr.namespaceURI?.endsWith("/relationships"));
        const path = slidePaths.get(reference?.value ?? "");
        const xml = readXml(path ? files[path] : undefined);
        const paragraphs = Array.from(xml.getElementsByTagNameNS("*", "p"), (paragraph) =>
            Array.from(paragraph.getElementsByTagNameNS("*", "*"), node => {
                if (node.localName === "t") return node.textContent;
                return node.localName === "br" ? "\n" : "";
            }).join("").trim()
        );
        length = appendSection(sections, `Слайд ${index + 1}`, paragraphs.filter(Boolean).join("\n"), length);
    }
    return sections.join("\n\n");
}

async function readPdf(bytes: Uint8Array) {
    const { getDocument, GlobalWorkerOptions } = await import("pdfjs-dist/legacy/build/pdf.mjs");
    GlobalWorkerOptions.workerSrc = new URL("pdfjs-dist/legacy/build/pdf.worker.min.mjs", import.meta.url).toString();
    const task = getDocument({ data: bytes, useWorkerFetch: false, useWasm: false });
    try {
        const pdf = await task.promise;
        const sections: string[] = [];
        let length = 0;
        for (let number = 1; number <= pdf.numPages; number++) {
            const page = await pdf.getPage(number);
            const { items } = await page.getTextContent();
            const text = items.map(item => "str" in item ? item.str + (item.hasEOL ? "\n" : " ") : "").join("");
            length = appendSection(sections, `Страница ${number}`, text, length);
            page.cleanup();
        }
        return sections.join("\n\n");
    } catch (error) {
        if (error instanceof Error && error.name === "PasswordException") {
            throw new MaterialFileError("PDF защищён паролем. Выберите копию без пароля.");
        }
        throw error;
    } finally {
        await task.destroy();
    }
}

export async function readMaterialFile(file: File): Promise<string> {
    const extension = file.name.split(".").pop()?.toLowerCase();
    if (extension !== "pptx" && extension !== "pdf") throw new MaterialFileError("Выберите файл PPTX или PDF.");
    if (file.size > MAX_FILE_BYTES) throw new MaterialFileError("Размер файла превышает 25 МБ. Разделите его на части.");
    try {
        const bytes = new Uint8Array(await file.arrayBuffer());
        const text = extension === "pptx" ? readPresentation(bytes) : await readPdf(bytes);
        if (!text) throw new MaterialFileError("В файле нет доступного текста. Для скана выберите PDF с распознанным текстом.");
        return text;
    } catch (error) {
        if (error instanceof MaterialFileError) throw error;
        throw new MaterialFileError("Не удалось прочитать документ. Проверьте, что файл открывается, и попробуйте ещё раз.");
    }
}

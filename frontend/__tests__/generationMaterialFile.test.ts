import { strToU8, zipSync } from "fflate";
import { describe, expect, it } from "vitest";
import { readMaterialFile } from "@/features/org-content-generation/utils/material-file";

function documentFile(name: string, bytes: Uint8Array) {
    const file = new File([], name);
    Object.defineProperty(file, "arrayBuffer", { value: async () => Uint8Array.from(bytes).buffer });
    return file;
}

describe("импорт учебного материала", () => {
    it("читает слайды в порядке показа и сохраняет слова, разбитые форматированием", async () => {
        const slide = (text: string) => strToU8(
            `<slide><p><r><t>Возра</t></r><r><t>жение</t></r></p><p><t>${text}</t></p></slide>`
        );
        const bytes = zipSync({
            "ppt/presentation.xml": strToU8(
                '<slides xmlns:r="urn:office/relationships"><sldId r:id="second"/><sldId r:id="first"/></slides>'
            ),
            "ppt/_rels/presentation.xml.rels": strToU8(
                '<Relationships><Relationship Id="first" Target="slides/slide1.xml" Type="urn:office/slide"/>' +
                '<Relationship Id="second" Target="slides/slide2.xml" Type="urn:office/slide"/></Relationships>'
            ),
            "ppt/slides/slide1.xml": slide("Нет времени"),
            "ppt/slides/slide2.xml": slide("Дорого"),
        });
        await expect(readMaterialFile(documentFile("Обучение.PPTX", bytes))).resolves.toBe(
            "Слайд 1\nВозражение\nДорого\n\nСлайд 2\nВозражение\nНет времени"
        );
    });

    it("объясняет ошибки формата и повреждённого файла", async () => {
        await expect(readMaterialFile(new File([], "заметки.docx"))).rejects.toThrow("Выберите файл PPTX или PDF");
        await expect(readMaterialFile(documentFile("занятие.pptx", strToU8("ошибка"))))
            .rejects.toThrow("Не удалось прочитать документ");
    });
});

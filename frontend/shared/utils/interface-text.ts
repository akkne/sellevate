export type InterfaceText = (russian: string, english: string) => string;

export const russianText: InterfaceText = russian => russian;
export const englishText: InterfaceText = (_russian, english) => english;

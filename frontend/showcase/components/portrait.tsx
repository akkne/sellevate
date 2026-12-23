import type { Industry, Person } from "../domain";

function Tile({ sheet, index, size }: { sheet: Industry | "contacts"; index: number; size: number }) {
    const [columns, rows] = sheet === "contacts" ? [4, 3] : [5, 5];
    const left = index % columns;
    const top = Math.floor(index / columns);
    return <span aria-hidden="true" className="demo-portrait" style={{ width: size, height: size }}>
        <span className={`faces-${sheet}`} style={{
            backgroundSize: `${columns * 100}% ${rows * 100}%`,
            backgroundPosition: `${left / (columns - 1) * 100}% ${top / (rows - 1) * 100}%`,
        }}/>
    </span>;
}

export function Portrait({ person, size = 40 }: { person: Person; size?: number }) {
    const [company, row] = person.id.split("-");
    return <Tile sheet={company as Industry} index={Number(row)} size={size}/>;
}

export function Contact({ company, index, size = 52 }: { company: Industry; index: number; size?: number }) {
    return <Tile sheet="contacts" index={{ freight: 0, homes: 4, software: 8 }[company] + index} size={size}/>;
}

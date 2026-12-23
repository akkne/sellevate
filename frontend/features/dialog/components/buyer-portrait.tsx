// Variations are decorative. The character is chosen by its stable catalog ID, independently of appearance.
const paper = ["#dceaff", "#f7e0bb", "#e4dcff", "#d4eee5", "#ffddd7", "#dff7b5"];
const fabric = ["#7771d7", "#273d47", "#66b496", "#e68668", "#6695e6", "#f7bc63"];
const skin = ["#ffdcba", "#f3bb91", "#d29674", "#ffe4c5", "#ce8e61"];
const ink = "#222229";
const hair = ["#423032", "#272637", "#b56339", "#362e37", "#786354", "#29282d"];

// A silhouette behind the face and the fringe drawn over it share the same coordinate system.
const cuts = [
    ["M17 50C10 38 6 9 31 8C54 6 56 33 49 51L32 60Z", "M14 30Q12 10 32 9C50 8 52 21 50 32Q39 25 36 17Q30 29 14 30Z"],
    ["M14 32Q7 17 20 13Q23 3 35 8Q46 4 47 15Q56 19 50 33Z", "M15 30L15 17L45 13L50 31L45 21Q32 26 21 20Z"],
    ["M12 56L14 25Q15 7 31 8Q50 6 50 28L53 55Z", "M15 32C11 4 50 1 49 28L43 21L42 25L21 23L20 20Z"],
    ["M14 33Q7 28 12 20Q8 11 19 12Q26 1 34 8Q43 2 47 14Q57 14 51 24L50 32Z", "M13 25L14 17L45 13Q52 21 48 29L44 20Q39 25 34 19Q28 24 24 20Q17 27 13 25Z"],
    ["M16 33Q9 15 24 11Q21 0 34 3Q44 3 41 13Q54 18 48 32Z", "M15 29Q13 11 31 11Q48 12 49 28Q33 25 29 17Q27 24 15 29Z"],
    ["M14 31Q8 20 16 15L13 9L25 11Q47 1 49 19L50 30Z", "M14 28L15 16Q34 7 47 15L49 29L44 19L22 24L21 20Z"],
    ["M15 50Q11 38 14 23C17 3 52 8 49 30Q58 41 49 52Z", "M15 31C10 16 28 6 39 13C48 16 51 19 49 31L40 19C34 26 26 25 20 22Z"],
];

export function BuyerPortrait({ index }: { index: number }) {
    const tone = skin[(index * 3 + Math.floor(index / 5)) % skin.length];
    const color = hair[(index + Math.floor(index / 7)) % hair.length];
    const [back, front] = cuts[index % cuts.length];
    const tilt = [-5, 0, 3, -2, 4][index % 5];
    const glasses = index % 4 === 1 || index % 9 === 2;
    const smile = [40, 37, 39, 42][index % 4];
    return (
        <svg viewBox="0 0 64 64" width="56" height="56" className="shrink-0 rounded-full" aria-hidden="true">
            <rect width="64" height="64" fill={paper[index % paper.length]} />
            <g stroke={ink} strokeWidth="1.7" strokeLinejoin="round" strokeLinecap="round">
                <path d={back} fill={color} />
                <path d="M5 68Q8 49 30 49Q56 48 59 68" fill={fabric[(index * 5 + Math.floor(index / 3)) % fabric.length]} />
                <path d="M26 42V51Q32 59 38 51V42Z" fill={tone} />
                <g transform={`rotate(${tilt} 32 30)`}>
                    <path d="M17 28C9 26 12 38 19 36M47 29C55 25 52 38 45 36" fill={tone} />
                    <path d="M16 26C17 6 47 7 48 25L46 35C43 51 22 51 18 36Z" fill={tone} />
                    <path d={front} fill={color} />
                    <path d="M31 30L29 35L32 35" fill="none" strokeWidth="1.3" />
                    <path d={`M28 38Q32 ${smile} 36 37`} fill="none" />
                    <circle cx="24" cy="31" r="1.4" fill={ink} stroke="none" />
                    <circle cx="40" cy="31" r="1.4" fill={ink} stroke="none" />
                    {glasses ? (
                        <g fill="none" strokeWidth="1.5">
                            <circle cx="24" cy="31" r="5.6" /><circle cx="40" cy="31" r="5.6" />
                            <path d="M30 30Q32 29 34 30M15 29L18 30M46 30L49 29" />
                        </g>
                    ) : (
                        <path d={index % 3 ? "M21 27Q24 25 27 27M37 27L42 26" : "M21 26L26 27M37 27Q40 25 42 27"} fill="none" />
                    )}
                </g>
            </g>
        </svg>
    );
}

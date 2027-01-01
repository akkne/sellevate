export interface Playbook {
    title: string;
    use: string;
    opener: string;
    discover: [string, string, string];
    branches: [condition: string, action: string, phrase: string][];
    close: string;
    crm: string;
    followUp: string;
    // Product, guide, communication rule, training case.
    related: [number, number, number, number];
}

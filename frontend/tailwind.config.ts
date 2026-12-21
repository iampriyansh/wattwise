import type { Config } from "tailwindcss";
export default { content: ["./app/**/*.{ts,tsx}", "./components/**/*.{ts,tsx}"], theme: { extend: { colors: { ink: "#102a28", mint: "#d7f5e7", forest: "#116c55", lime: "#d5f36b" }, boxShadow: { panel: "0 18px 50px rgba(16,42,40,.07)" } } }, plugins: [] } satisfies Config;

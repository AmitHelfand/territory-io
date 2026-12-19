// Builds the app into www/ (used by the Android app and the web version).
import { build } from "esbuild";
import { mkdirSync, copyFileSync } from "node:fs";
mkdirSync("www", { recursive: true });
await build({ entryPoints: ["src/app.js"], bundle: true, format: "esm", target: "es2020", outfile: "www/app.js", minify: true });
for (const f of ["index.html", "style.css", "icon.svg"]) copyFileSync("src/" + f, "www/" + f);
console.log("Built www/");

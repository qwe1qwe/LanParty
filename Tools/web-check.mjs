// Öffnet die Browserversion in Chrome, macht Bilder und sammelt Fehlermeldungen.
//   npm install --no-save puppeteer-core
//   node Tools/web-check.mjs http://localhost:8087 [Ausgabeordner]
// Exit 1, wenn das Spiel nicht startet oder Shader- bzw. Skriptfehler auftreten.
import fs from "node:fs";
import puppeteer from "puppeteer-core";

const url = process.argv[2], out = process.argv[3] || "web-check";
const chrome = process.env.CHROME || "/usr/bin/google-chrome";
fs.mkdirSync(out, { recursive: true });

const lines = [], bad = [];
const note = (kind, text) => {
  lines.push(`[${kind}] ${text}`);
  if (kind === "pageerror" || /shader.*(error|not supported|failed)|^exception|Exception:|RuntimeError/i.test(text)) bad.push(text.split("\n")[0]);
};
const wait = ms => new Promise(r => setTimeout(r, ms));

const browser = await puppeteer.launch({
  executablePath: chrome, headless: true, protocolTimeout: 600000,
  args: ["--no-sandbox", "--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist", "--mute-audio"]
});
let ok = false;
try {
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 720 });
  page.on("console", m => note(m.type(), m.text()));
  page.on("pageerror", e => note("pageerror", String(e)));

  // Ohne Grafikkarte rechnet alles der Prozessor, deshalb die langen Wartezeiten
  await page.goto(url + "/?name=Browsertest", { waitUntil: "load", timeout: 120000 });
  await page.waitForFunction(() => document.documentElement.dataset.state, { timeout: 420000 });
  ok = await page.evaluate(() => document.documentElement.dataset.state === "ready");
  await wait(15000);
  await page.screenshot({ path: `${out}/1-menue.png` });

  // Koordinaten bei 1280 × 720. Der Zeiger ruht vor dem Klick, damit ihn auch ein langsames Bild mitbekommt.
  const click = async (x, y, shot) => {
    await page.mouse.move(x, y);
    await wait(1500);
    await page.mouse.click(x, y, { delay: 600 });
    await wait(8000);
    await page.screenshot({ path: `${out}/${shot}.png` });
  };
  await click(220, 415, "2-beitreten");
  await click(90, 52, "3-zurueck");
  await click(220, 340, "4-hosten");
  await click(640, 570, "5-lobby");
} catch (e) {
  bad.push(String(e));
} finally {
  fs.writeFileSync(`${out}/konsole.txt`, lines.join("\n") + "\n");
  await browser.close();
}
if (!ok) bad.push("Das Spiel ist nicht gestartet.");
for (const b of [...new Set(bad)].slice(0, 20)) console.log("::warning::" + b);
console.log(bad.length ? "ES GIBT FEHLER" : "ALLES OK");
process.exit(bad.length ? 1 : 0);

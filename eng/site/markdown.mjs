// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// The guide and the pages of the controls and the samples as plain Markdown, for agents. Run it after lunet has built the site:
//
//   node eng/site/markdown.mjs [address]
//
// docs/lists/ is then also docs/lists.md, and llms.txt has all pages with the sentence that says what each is for.

import { mkdirSync, readFileSync, readdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const address = process.argv[2] ?? "https://xenoatom.github.io/ui";
const site = fileURLToPath(new URL("../../site/", import.meta.url));
const docs = join(site, "docs");
const output = join(site, ".lunet/build/www");

const read = (...path) => readFileSync(join(...path), "utf8").replaceAll("\r\n", "\n");

/** The text that a reader gets: without the front matter and the comments for the test of the code. */
function convert(text) {
  return text
    .replace(/^---\n.*?\n---\n+/s, "")
    .replace(/\{\{ include "([a-z-]+\.md)" \}\}/g, (_, name) => read(site, ".lunet/includes", name).trim())
    .replace(/<!--\s*(?:given|file|in|wrong):.*?-->\n*/gs, "");
}

/** The first paragraph after the title. Links stay out of it. */
const getSummary = text => text.split(/\n{2,}/)[1].replace(/\n/g, " ").replace(/\[([^\]]+)\]\([^)]*\)/g, "$1");

const lines = [
  "# XenoAtom.UI",
  "",
  "> A .NET framework for desktop apps on Windows, macOS and Linux. The interface is written in code and follows its data.",
  "",
  "The guide has one short page for each question, and each control has a page with an example, its properties and its keys. The samples are complete apps, with the parts of their code that are worth a look. Each page here is plain Markdown.",
  "",
  `The [API reference](${address}/api/) has every type and member of XenoAtom.UI and XenoAtom.Reactive with its namespace, as HTML. The types of XenoAtom.Drawing, such as \`Color\`, are in [its own reference](https://xenoatom.github.io/drawing/api/). Most examples leave out the \`using\` lines: [Your first app](${address}/docs/first-app.md) lists them.`,
];
const listed = new Set();
let part = "Getting started";
for (const line of read(docs, "menu.yml").split("\n")) {
  const title = line.match(/title: "([^"]+)"/)?.[1];
  const path = line.match(/path: ([a-z0-9-]+\.md)/)?.[1];
  if (path === undefined) {
    part = title ?? part;
    continue;
  }

  if (part !== "") {
    lines.push("", `## ${part}`, "");
    part = "";
  }

  const text = convert(read(docs, path));
  if (text.includes("{{")) {
    throw new Error(`${path} still has a part for lunet.`);
  }

  mkdirSync(join(output, "docs"), { recursive: true });
  writeFileSync(join(output, "docs", path), text);
  lines.push(`- [${title}](${address}/docs/${path}): ${getSummary(text)}`);
  listed.add(path);
}

const missing = readdirSync(docs).filter(name => name.endsWith(".md") && !listed.has(name));
if (missing.length > 0) {
  throw new Error(`Not in site/docs/menu.yml: ${missing.join(", ")}`);
}

/** The docs of a property are HTML for the page. */
const fromHtml = text => text.replace(/<\/?code>/g, "`").replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&quot;/g, "\"").replace(/&#39;/g, "'").replace(/&amp;/g, "&");

/** The page of a control. Its text comes from the list that eng/site/Shots writes, and from the file with what to use instead. */
function getControl(control) {
  const parts = [`# ${control.name}`, control.summary];
  const [, short, other] = convert(read(site, "controls", `${control.slug}.md`)).match(/^\s*(```csharp\n.*?\n```)?(.*)$/s);
  if (short) {
    parts.push(short);
  }

  if (control.code) {
    // A long sample comes after the short code, as on the page
    parts.push(...short ? ["## The code of the picture"] : [], "```csharp\n" + control.code + "\n```");
  }

  if (other.trim() !== "") {
    parts.push("## When to use something else", other.trim());
  }

  if (control.examples.length > 0) {
    parts.push("## Variants", control.examples.map(({ title, text }) => text ? `- **${title}:** ${text}` : `- **${title}**`).join("\n"));
  }

  if (control.properties.length > 0) {
    parts.push("## Properties", control.properties.map(({ name, text }) => `- \`${name}\`: ${fromHtml(text)}`).join("\n"));
  }

  if (control.keys.length > 0) {
    parts.push("## Keys", control.keys.map(({ keys, text }) => `- ${keys}: ${text}`).join("\n"));
  }

  if (control.tree) {
    parts.push("## For screen readers", "```text\n" + control.tree + "\n```");
  }

  return parts.join("\n\n") + "\n";
}

const controls = JSON.parse(read(site, ".lunet/data/controls.json"));
mkdirSync(join(output, "controls"), { recursive: true });
lines.push("", "## Controls", "");
for (const control of controls) {
  writeFileSync(join(output, "controls", `${control.slug}.md`), getControl(control));
  lines.push(`- [${control.name}](${address}/controls/${control.slug}.md): ${control.summary}`);
}

/** The page of a sample: what is in the list that eng/site/Shots writes, and then what is written by hand. */
const getSample = sample => [`# ${sample.name}`, sample.summary, "## Start it", "```sh\n" + sample.command + "\n```", `The code is in [\`${sample.source}\`](https://github.com/XenoAtom/XenoAtom.UI/tree/main/${sample.source}).`, convert(read(site, "samples", `${sample.slug}.md`)).trim()].join("\n\n") + "\n";

const samples = JSON.parse(read(site, ".lunet/data/samples.json"));
mkdirSync(join(output, "samples"), { recursive: true });
lines.push("", "## Samples", "");
for (const sample of samples) {
  writeFileSync(join(output, "samples", `${sample.slug}.md`), getSample(sample));
  lines.push(`- [${sample.name}](${address}/samples/${sample.slug}.md): ${sample.summary}`);
}

writeFileSync(join(output, "llms.txt"), lines.join("\n") + "\n");
console.log(`${listed.size} pages of the guide, ${controls.length} of controls, ${samples.length} of samples and llms.txt are in ${output}`);

// Copyright (c) Alexandre Mutel. All rights reserved.
// Licensed under the BSD-Clause 2 license.
// See license.txt file in the project root for full license information.

// Looks at the website that lunet has built: each picture and link of a page goes to a file, and a page shows each picture.
//
//   node eng/site/check.mjs
//
// The links to /api/ are only checked when the reference is built too. Its own pages are not read.

import { existsSync, readFileSync, readdirSync, statSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../../site/.lunet/build/www", import.meta.url));
const base = "/ui/";
const hasApi = existsSync(join(root, "api"));

/** The pages, without those of the reference. */
function* findPages(folder) {
  for (const entry of readdirSync(folder, { withFileTypes: true })) {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) {
      if (path !== join(root, "api")) yield* findPages(path);
    } else if (entry.name.endsWith(".html")) {
      yield path;
    }
  }
}

const problems = [];
const used = new Set();
const known = new Map();
const exists = address => {
  if (!known.has(address)) {
    const path = join(root, decodeURIComponent(address));
    known.set(address, existsSync(path) && (statSync(path).isFile() || existsSync(join(path, "index.html"))));
  }
  return known.get(address);
};

let pages = 0;
for (const page of findPages(root)) {
  pages++;
  const name = page.slice(root.length);
  const text = readFileSync(page, "utf8").replace(/<(script|pre)\b.*?<\/\1>/gs, "");
  const addresses = [...text.matchAll(/\s(src|href|srcset|data-moving)="([^"]*)"/g)]
    .flatMap(([, kind, value]) => kind === "srcset" ? value.split(",").map(part => part.trim().split(/\s+/)[0]) : [value.trim().split(/\s+/)[0]])
    .filter(address => address.startsWith(base))
    .map(address => address.slice(base.length).split(/[?#]/)[0]);
  for (const address of new Set(addresses)) {
    used.add(address);
    if ((hasApi || !address.startsWith("api/")) && !exists(address)) problems.push(`${name} has ${base}${address}, which is not there`);
  }

  const control = name.match(/^\/controls\/([^/]+)\/index\.html$/)?.[1];
  if (control && !text.includes(`/img/shots/control-${control}-light.webp`)) problems.push(`${name} does not show its control`);
}

for (const file of readdirSync(join(root, "img/shots"))) {
  if (!used.has(`img/shots/${file}`)) problems.push(`No page shows img/shots/${file}`);
}

console.log(problems.length > 0 ? problems.join("\n") : `${pages} pages, and ${used.size} addresses that are all there`);
process.exitCode = problems.length > 0 ? 1 : 0;

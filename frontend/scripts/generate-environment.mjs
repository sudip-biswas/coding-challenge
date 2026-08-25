// Bakes the repository-root .env into src/environments/environment.ts.
//
// The browser cannot read .env at runtime, so the values have to be compiled
// in. `npm start` and `npm run build` run this first via the pre* hooks; run
// `npm run env` by hand if you invoke `ng` directly.
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const FRONTEND_DIR = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const OUTPUT_PATH = join(FRONTEND_DIR, 'src', 'environments', 'environment.ts');
const MAX_LEVELS_UP = 8;

const DEFAULTS = {
  API_BASE_URL: 'http://localhost:5000/api',
};

/** Walks up from the frontend directory looking for .env. */
function findEnvFile() {
  let directory = FRONTEND_DIR;

  for (let level = 0; level < MAX_LEVELS_UP; level++) {
    const candidate = join(directory, '.env');
    if (existsSync(candidate)) {
      return candidate;
    }

    const parent = dirname(directory);
    if (parent === directory) {
      break;
    }
    directory = parent;
  }

  return null;
}

/** Same rules as the backend's EnvFile.cs: # comments, KEY=VALUE, optional quotes. */
function parseEnv(contents) {
  const values = {};

  for (const raw of contents.split(/\r?\n/)) {
    const line = raw.trim();
    if (line.length === 0 || line.startsWith('#')) {
      continue;
    }

    const separator = line.indexOf('=');
    if (separator <= 0) {
      continue;
    }

    const key = line.slice(0, separator).trim();
    let value = line.slice(separator + 1).trim();

    if (value.length >= 2 && ((value.startsWith('"') && value.endsWith('"')) ||
                              (value.startsWith("'") && value.endsWith("'")))) {
      value = value.slice(1, -1);
    }

    values[key] = value;
  }

  return values;
}

const envPath = findEnvFile();
const fromFile = envPath ? parseEnv(readFileSync(envPath, 'utf8')) : {};

// A real environment variable wins over the file, so CI can override without
// editing anything — the same precedence the backend loader uses.
const apiBaseUrl = process.env['API_BASE_URL'] ?? fromFile['API_BASE_URL'] ?? DEFAULTS.API_BASE_URL;

const contents = `// GENERATED FILE — do not edit.
// Produced by scripts/generate-environment.mjs from the repository-root .env.
// Regenerate with: npm run env
export const environment = {
  apiBaseUrl: ${JSON.stringify(apiBaseUrl)},
} as const;
`;

mkdirSync(dirname(OUTPUT_PATH), { recursive: true });
writeFileSync(OUTPUT_PATH, contents);

const source = envPath ? envPath : 'defaults (no .env found)';
console.log(`environment.ts: apiBaseUrl=${apiBaseUrl} (from ${source})`);

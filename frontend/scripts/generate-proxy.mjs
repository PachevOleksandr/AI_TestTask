import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { dirname, resolve } from 'node:path';

const frontendDirectory = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const settingsPath = resolve(frontendDirectory, 'local.settings.json');
let settings;

try {
  const contents = readFileSync(settingsPath, 'utf8').replace(/^\uFEFF/, '');
  settings = JSON.parse(contents);
} catch (error) {
  if (error.code === 'ENOENT') {
    throw new Error('Copy local.settings.json.example to local.settings.json and set Api.Endpoint.', { cause: error });
  }

  throw error;
}

const endpoint = settings.Api?.Endpoint?.trim();
let target;

try {
  target = new URL(endpoint);
} catch {
  throw new Error('Api.Endpoint must be an absolute HTTP or HTTPS URL in local.settings.json.');
}

if (!['http:', 'https:'].includes(target.protocol) || target.pathname !== '/' || target.search || target.hash) {
  throw new Error('Api.Endpoint must contain only the backend origin, without a path, query, or fragment.');
}

const proxy = Object.fromEntries(['/api', '/health'].map((path) => [path, {
  target: target.origin,
  secure: false,
  changeOrigin: true,
}]));

writeFileSync(resolve(frontendDirectory, 'proxy.generated.conf.json'), `${JSON.stringify(proxy, null, 2)}\n`);

// Downloads the OpenAPI document from the running Development API (docker compose up, or dotnet run on :8080)
// into the committed snapshot that nswag.json generates the client from.
import { writeFile } from 'node:fs/promises';

const url = 'http://localhost:8080/openapi/v1.json';
const response = await fetch(url).catch((error) => {
  throw new Error(`Cannot reach ${url}; start the API first (docker compose up).`, { cause: error });
});
if (!response.ok) {
  throw new Error(`GET ${url} returned ${response.status}.`);
}
const document = await response.json();
await writeFile(new URL('../openapi.json', import.meta.url), JSON.stringify(document, null, 2) + '\n');
console.log(`Saved ${url} to openapi.json`);

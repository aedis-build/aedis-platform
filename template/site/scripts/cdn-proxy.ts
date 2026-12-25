// Proxy local de mídia, só para desenvolvimento: repassa GET e HEAD ao CDN com o referer do site, para que
// `next dev` em localhost mostre a mídia de um CDN que só responde ao domínio do site. Nunca entra no build nem
// no deploy. Uma requisição que falha (CDN fora do ar, corpo cortado no meio) derruba só ela, nunca o proxy.
import { createServer, type IncomingMessage, type Server, type ServerResponse } from "node:http";
import { Readable } from "node:stream";
import { pipeline } from "node:stream/promises";
import type { ReadableStream } from "node:stream/web";
import { pathToFileURL } from "node:url";

const REQUEST_HEADERS = ["range", "if-none-match", "if-modified-since", "accept"];
// Cross-Origin-Resource-Policy fica de fora de propósito: é ele que impede o localhost de usar a mídia.
const RESPONSE_HEADERS = ["content-type", "content-length", "content-range", "accept-ranges", "etag", "last-modified", "cache-control"];

export function createCdnProxy({ target, referer }: { target: string; referer: string }): Server {
  const origin = new URL(target).origin;
  // Só a origem: um caminho seria descartado calado, e usuário e senha na URL não são usados.
  if (!/^https?:/.test(origin) || new URL(target).href !== `${origin}/`) {
    throw new Error("CDN_PROXY_TARGET precisa ser só a origem http(s) do CDN, sem caminho, query nem credencial");
  }

  async function forward(req: IncomingMessage, res: ServerResponse) {
    if (req.method !== "GET" && req.method !== "HEAD") {
      res.writeHead(405, { Allow: "GET, HEAD" }).end();
      return;
    }
    // Só a origem configurada: URL absoluta (ou `//host`) para outro lugar não passa, para não virar proxy aberto.
    const url = URL.parse(req.url ?? "/", origin);
    if (url?.origin !== origin) {
      res.writeHead(400).end();
      return;
    }

    // identity: sem isso o fetch descomprime o corpo e o Content-Length repassado deixa de valer.
    const headers: Record<string, string> = { referer, "accept-encoding": "identity" };
    for (const name of REQUEST_HEADERS) {
      const value = req.headers[name];
      if (typeof value === "string") headers[name] = value;
    }
    // O navegador desistiu (troca de página, seek de vídeo): a requisição ao CDN não fica aberta.
    const abort = new AbortController();
    res.on("close", () => abort.abort());
    // manual: um redirect do CDN não leva o proxy a outro host (o Location não está na lista de volta).
    const upstream = await fetch(url, { method: req.method, headers, redirect: "manual", signal: abort.signal });
    if (upstream.headers.has("location")) {
      console.error(`cdn-proxy: ${req.method} ${url.pathname}: o CDN redirecionou (${upstream.status}) e o proxy não segue`);
    }

    const back: Record<string, string> = {};
    for (const name of RESPONSE_HEADERS) {
      const value = upstream.headers.get(name);
      if (value !== null) back[name] = value;
    }
    // CDN que comprime mesmo com identity: o fetch já descomprimiu, então o tamanho anunciado não é o do corpo.
    if (upstream.headers.has("content-encoding")) delete back["content-length"];
    res.writeHead(upstream.status, back);
    if (req.method === "HEAD" || upstream.body === null) {
      await upstream.body?.cancel();
      res.end();
      return;
    }
    // pipeline, nunca .pipe(): o erro do stream do CDN vira rejeição daqui, não um 'error' sem ouvinte.
    await pipeline(Readable.fromWeb(upstream.body as ReadableStream), res);
  }

  return createServer((req, res) => {
    forward(req, res).catch((error: unknown) => {
      if (res.headersSent) res.destroy();
      else res.writeHead(502).end();
      // Cliente que desistiu não é falha do proxy; o caminho vai sem a query, que pode trazer URL assinada.
      const { name, code, message } = Object(error) as Partial<Error> & { code?: string };
      if (name === "AbortError" || code === "ERR_STREAM_PREMATURE_CLOSE") return;
      console.error(`cdn-proxy: ${req.method} ${req.url?.split("?")[0]}: ${message ?? String(error)}`);
    });
  });
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? "").href) {
  const { CDN_PROXY_TARGET: target, CDN_PROXY_REFERER: referer, CDN_PROXY_PORT: port = "4100" } = process.env;
  if (!target || !referer) {
    console.error(`cdn-proxy: defina ${target ? "CDN_PROXY_REFERER" : "CDN_PROXY_TARGET"} (veja o README)`);
    process.exit(1);
  }
  createCdnProxy({ target, referer }).listen(Number(port), "127.0.0.1", () => {
    console.log(`cdn-proxy: http://127.0.0.1:${port} -> ${new URL(target).origin} (referer ${referer})`);
  });
}

// @vitest-environment node
import { createServer, request, type IncomingHttpHeaders, type Server } from "node:http";
import type { AddressInfo } from "node:net";
import { gzipSync } from "node:zlib";
import { afterEach, describe, expect, it, vi } from "vitest";

import { createCdnProxy } from "@/scripts/cdn-proxy";

const referer = "https://site.example/";
const servers: Server[] = [];
type Seen = { method?: string; headers?: IncomingHttpHeaders; calls: number };

async function listen(server: Server): Promise<string> {
  servers.push(server);
  await new Promise<void>((resolve) => server.listen(0, "127.0.0.1", resolve));
  return `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
}

/**
 * CDN falso. `/cut` promete 1000 bytes e derruba a conexão depois de 3; `/gzip` comprime mesmo sem ser pedido;
 * `/moved` redireciona para `elsewhere`; `/hang` nunca responde; o resto responde 200 (206 com Range, 304 com
 * If-None-Match), sempre com cabeçalhos que não podem voltar ao navegador.
 */
function fakeCdn(seen: Seen = { calls: 0 }, elsewhere = "http://127.0.0.1:1/"): Server {
  return createServer((req, res) => {
    seen.calls += 1;
    seen.method = req.method;
    seen.headers = req.headers;
    const headers = { "Content-Type": "video/mp4", "Cross-Origin-Resource-Policy": "same-site", "Set-Cookie": "a=b" };
    if (req.url === "/hang") return;
    if (req.url?.startsWith("/cut")) {
      res.writeHead(200, { "Content-Length": "1000" });
      res.write("abc", () => res.socket?.destroy());
    } else if (req.url === "/gzip") {
      const body = gzipSync("x".repeat(5000));
      res.writeHead(200, { "Content-Type": "image/svg+xml", "Content-Encoding": "gzip", "Content-Length": body.length }).end(body);
    } else if (req.url === "/moved") res.writeHead(302, { Location: elsewhere }).end();
    else if (req.headers["if-none-match"]) res.writeHead(304, { ETag: '"v1"' }).end();
    else if (req.headers.range) res.writeHead(206, { ...headers, "Content-Range": "bytes 0-1/4" }).end("ok");
    else res.writeHead(200, headers).end("okok");
  });
}

const proxyTo = async (cdn: Server) => listen(createCdnProxy({ target: await listen(cdn), referer }));

/** Requisição crua: manda o alvo em forma absoluta e lê o corpo de um HEAD, o que o fetch não deixa. */
function raw(proxy: string, path: string, method = "GET"): Promise<{ status?: number; body: string }> {
  const { hostname, port } = new URL(proxy);
  return new Promise((resolve, reject) => {
    request({ hostname, port, path, method }, (res) => {
      let body = "";
      res.on("data", (chunk) => (body += chunk)).on("end", () => resolve({ status: res.statusCode, body }));
    }).on("error", reject).end();
  });
}

afterEach(async () => {
  vi.restoreAllMocks();
  await Promise.all(servers.splice(0).map((server) => new Promise((resolve) => (server.closeAllConnections(), server.close(resolve)))));
});

describe("cdn-proxy", () => {
  it("resposta cortada no meio derruba só aquela requisição: a seguinte volta 200", async () => {
    const log = vi.spyOn(console, "error").mockImplementation(() => {});
    const proxy = await proxyTo(fakeCdn());

    const cut = await fetch(`${proxy}/cut?token=segredo`);
    await expect(cut.arrayBuffer()).rejects.toThrow();

    const next = await fetch(`${proxy}/ok`);
    expect(next.status).toBe(200);
    expect(await next.text()).toBe("okok");
    expect(log).toHaveBeenCalledTimes(1);
    expect(log.mock.calls[0][0]).toMatch(/^cdn-proxy: GET \/cut: /);
    expect(log.mock.calls[0][0]).not.toContain("segredo");
  });

  it("CDN fora do ar: 502, e o proxy continua atendendo", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    const dead = createServer();
    const target = await listen(dead);
    await new Promise((resolve) => dead.close(resolve));
    const proxy = await listen(createCdnProxy({ target, referer }));

    expect((await fetch(`${proxy}/a.jpg`)).status).toBe(502);
    expect((await fetch(`${proxy}/b.jpg`)).status).toBe(502);
  });

  it("cliente que desiste antes da resposta: a requisição ao CDN é cancelada, sem log", async () => {
    const log = vi.spyOn(console, "error").mockImplementation(() => {});
    const cdn = fakeCdn();
    const closed = new Promise<void>((resolve) => cdn.on("connection", (socket) => socket.on("close", () => resolve())));
    const proxy = await proxyTo(cdn);

    const client = new AbortController();
    const pending = fetch(`${proxy}/hang`, { signal: client.signal });
    await new Promise((resolve) => cdn.once("request", resolve));
    client.abort();

    await expect(pending).rejects.toThrow();
    await closed;
    expect(log).not.toHaveBeenCalled();
    expect((await fetch(`${proxy}/ok`)).status).toBe(200);
  });

  it("repassa Range e o referer do site, devolve 206 com Content-Range e só os cabeçalhos da lista", async () => {
    const seen: Seen = { calls: 0 };
    const proxy = await proxyTo(fakeCdn(seen));

    const response = await fetch(`${proxy}/film.mp4`, {
      headers: { Range: "bytes=0-1", Referer: "http://localhost:3000/", Cookie: "s=1", Authorization: "Bearer x" },
    });

    expect(response.status).toBe(206);
    expect(response.headers.get("Content-Range")).toBe("bytes 0-1/4");
    expect(response.headers.get("Content-Type")).toBe("video/mp4");
    expect(await response.text()).toBe("ok");
    expect(seen.headers).toMatchObject({ referer, range: "bytes=0-1" });
    expect(seen.headers).not.toHaveProperty("cookie");
    expect(seen.headers).not.toHaveProperty("authorization");
    expect(response.headers.get("Cross-Origin-Resource-Policy")).toBeNull();
    expect(response.headers.get("Set-Cookie")).toBeNull();
  });

  it("repassa If-None-Match e devolve o 304", async () => {
    const seen: Seen = { calls: 0 };
    const proxy = await proxyTo(fakeCdn(seen));

    const response = await fetch(`${proxy}/a.jpg`, { headers: { "If-None-Match": '"v1"' } });

    expect(response.status).toBe(304);
    expect(response.headers.get("ETag")).toBe('"v1"');
    // Sem Range (em que o fetch do Node já pede identity sozinho): quem pede identity aqui é o proxy.
    expect(seen.headers).toMatchObject({ "if-none-match": '"v1"', "accept-encoding": "identity" });
  });

  it("CDN que comprime mesmo com identity: o corpo chega inteiro, sem o Content-Length do comprimido", async () => {
    const proxy = await proxyTo(fakeCdn());

    const response = await fetch(`${proxy}/gzip`);

    expect(response.headers.get("Content-Length")).toBeNull();
    expect(await response.text()).toBe("x".repeat(5000));
  });

  it("HEAD vai como HEAD ao CDN e volta sem corpo", async () => {
    const seen: Seen = { calls: 0 };
    const proxy = await proxyTo(fakeCdn(seen));

    const response = await raw(proxy, "/film.mp4", "HEAD");

    expect(response).toEqual({ status: 200, body: "" });
    expect(seen.method).toBe("HEAD");
  });

  it("não segue redirect do CDN: devolve o 3xx sem Location e avisa no log", async () => {
    const log = vi.spyOn(console, "error").mockImplementation(() => {});
    const other: Seen = { calls: 0 };
    const proxy = await proxyTo(fakeCdn(undefined, `${await listen(fakeCdn(other))}/x`));

    const response = await fetch(`${proxy}/moved`, { redirect: "manual" });

    expect(response.status).toBe(302);
    expect(response.headers.get("Location")).toBeNull();
    expect(other.calls).toBe(0);
    expect(log.mock.calls[0][0]).toMatch(/^cdn-proxy: GET \/moved: o CDN redirecionou \(302\)/);
  });

  it("só GET e HEAD, só para a origem configurada", async () => {
    const seen: Seen = { calls: 0 };
    const proxy = await proxyTo(fakeCdn(seen));

    const post = await fetch(`${proxy}/a.jpg`, { method: "POST", body: "x" });
    expect(post.status).toBe(405);
    expect(post.headers.get("Allow")).toBe("GET, HEAD");
    for (const path of ["http://other.example/a.jpg", "//other.example/a.jpg", "/\\other.example/a.jpg", "//"]) {
      expect((await raw(proxy, path)).status, path).toBe(400);
    }
    expect(seen.calls).toBe(0);
  });

  it("recusa alvo que não é só a origem http(s)", () => {
    for (const target of ["file:///etc", "https://cdn.example/media", "https://user:pass@cdn.example", "https://cdn.example/?a=1"]) {
      expect(() => createCdnProxy({ target, referer }), target).toThrow(/só a origem http\(s\)/);
    }
    expect(() => createCdnProxy({ target: "https://cdn.example", referer })).not.toThrow();
  });
});

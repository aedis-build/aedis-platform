# __AEDIS_NAME__

Site Next.js gerado por `aedis platform new-site --target cloudflare`, servido em https://__AEDIS_DOMAIN__ pela
borda da Cloudflare (Workers). Nasce com os componentes do [Aedis UI](https://github.com/aedis-build/aedis-ui)
disponíveis pelo registry `@aedis` e com os cabeçalhos de segurança do Aedis em toda página (CSP sem script inline
fora de nonce ou hash, HSTS, sem framing).

## Rodando

```bash
pnpm install
pnpm dev                      # http://localhost:3000 (sem CSP: o HMR precisa de eval e websocket)
pnpm test:coverage            # vitest + relatório Cobertura (gate 85 % linhas / 70 % branches)
pnpm start                    # wrangler dev em http://localhost:8080, o runtime da borda, depois do build
```

Componentes entram como código seu, pelo shadcn CLI:

```bash
pnpm dlx shadcn@latest add @aedis/button @aedis/input
```

## Mídia de um CDN travado por referer

Só em desenvolvimento. Se as fotos e os vídeos do site vêm de um CDN que só responde ao domínio do site (regra de
referer, `Cross-Origin-Resource-Policy: same-site`), o `next dev` em localhost fica sem mídia. O `pnpm dev:cdn`
(`scripts/cdn-proxy.ts`, Node 22.6 ou mais novo) sobe um proxy em `127.0.0.1` que repassa GET e HEAD ao CDN com o
referer do site:

```bash
CDN_PROXY_TARGET=https://cdn.exemplo.com CDN_PROXY_REFERER=https://www.exemplo.com/ pnpm dev:cdn
```

| Variável | O que é |
|---|---|
| `CDN_PROXY_TARGET` | Origem do CDN real, sem caminho (obrigatória). O proxy só fala com ela. |
| `CDN_PROXY_REFERER` | Referer que o CDN aceita, a origem do site (obrigatória). |
| `CDN_PROXY_PORT` | Porta local (padrão `4100`). |

O template não lê mídia sozinho: no código do site, monte as URLs no servidor a partir de `MEDIA__BASE_URL` (sem
`NEXT_PUBLIC_`, a variável não chega a componente de cliente), com `http://localhost:4100` em desenvolvimento e a
URL do CDN real no build e no deploy. O proxy nunca entra no build nem no deploy.

## Deploy

O `.github/workflows/deploy.yml` chama o `deploy-site.yml` do [Aedis Platform](https://github.com/aedis-build/aedis-platform)
em todo push na `main`: build isolado, SBOM, atestação (SLSA Build L3), publicação exatamente dos bytes atestados e
smoke test. O `wrangler.jsonc` declara o domínio próprio (`custom_domain: true`) e desliga `workers.dev` e as URLs
de versão. O domínio e os segredos do Worker são do wrangler; WAF, rate limit, TLS e o resto da zona ficam no
módulo Terraform [`aedis-build/aedis/cloudflare`](https://registry.terraform.io/modules/aedis-build/aedis/cloudflare), declarado em `infra/cloudflare/main.tf` com versão exata.

Uma vez, no GitHub: crie o environment `prd` (só `main`, aprovador obrigatório) com os segredos
`CLOUDFLARE_API_TOKEN` e `CLOUDFLARE_ACCOUNT_ID`. O `.github/workflows/aedis-ci.yml` roda o pipeline único
`aedis-ci` da plataforma com `language: node` (commits, cobertura, SAST, CodeQL, REUSE e DAST contra o site servido
pelo `wrangler dev`).

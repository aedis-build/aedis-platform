export type SecurityHeadersOptions = {
  /**
   * Hashes (`sha256-<base64>`) dos scripts inline das páginas exportadas, calculados no build: um site estático não
   * tem servidor para emitir nonce. A política fica `'self'` mais os hashes, sem `'strict-dynamic'`, sob o qual o
   * navegador ignoraria `'self'` e bloquearia os `<script src>` do próprio site.
   */
  hashes: string[];
  /** Extra origins the page may fetch or stream from, e.g. an API on another host. Same-origin is always allowed. */
  connectSrc?: string[];
  /** Extra origins for images, e.g. an avatar CDN. Same-origin and data: are always allowed. */
  imgSrc?: string[];
  /** Origins allowed to frame this page. Empty by default: nobody may frame it (clickjacking). */
  frameAncestors?: string[];
};

/**
 * HTTP response headers for an app built with Aedis UI: a strict CSP (no inline script beyond the hashed ones, no
 * eval, no plugins, no framing, forms only to this origin), HSTS, no MIME sniffing, no referrer leak, no powerful
 * browser features and a short public cache for pages: a static export has no per-user data and its CSP uses
 * hashes, not a nonce. Never `no-transform`, which makes Cloudflare skip compression. Written to the Cloudflare
 * `_headers` file by scripts/headers.ts.
 */
export function securityHeaders({ hashes, connectSrc = [], imgSrc = [], frameAncestors = [] }: SecurityHeadersOptions): Record<string, string> {
  const csp = [
    "default-src 'self'",
    ["script-src 'self'", ...hashes.map((h) => `'${h}'`)].join(" "),
    // Inline style attributes come from the components; scripts never do.
    "style-src 'self' 'unsafe-inline'",
    ["img-src 'self' data:", ...imgSrc].join(" "),
    ["connect-src 'self'", ...connectSrc].join(" "),
    "font-src 'self'",
    "object-src 'none'",
    "base-uri 'none'",
    "form-action 'self'",
    frameAncestors.length ? `frame-ancestors ${frameAncestors.join(" ")}` : "frame-ancestors 'none'",
    "upgrade-insecure-requests",
  ].join("; ");
  return {
    "Content-Security-Policy": csp,
    "Strict-Transport-Security": "max-age=63072000; includeSubDomains; preload",
    "X-Content-Type-Options": "nosniff",
    "X-Frame-Options": frameAncestors.length ? "SAMEORIGIN" : "DENY",
    "Referrer-Policy": "strict-origin-when-cross-origin",
    "Permissions-Policy": "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
    "Cross-Origin-Opener-Policy": "same-origin",
    "Cross-Origin-Resource-Policy": "same-origin",
    "Cache-Control": "public, max-age=3600, stale-while-revalidate=86400",
  };
}

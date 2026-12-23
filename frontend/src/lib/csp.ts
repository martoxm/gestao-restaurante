
export function gerarNonce(): string {
  return Buffer.from(crypto.randomUUID()).toString("base64");
}

function origemDoGateway(): string {
  const url = process.env.NEXT_PUBLIC_API_URL;
  return url ? new URL(url).origin : "";
}

export function montarCsp(nonce: string): string {
  const emDesenvolvimento = process.env.NODE_ENV === "development";

  return [
    "default-src 'self'",
    `script-src 'self' 'nonce-${nonce}' 'strict-dynamic'${emDesenvolvimento ? " 'unsafe-eval'" : ""}`,
    "style-src 'self' 'unsafe-inline'",
    "img-src 'self' data: blob:",
    "font-src 'self'",
    `connect-src 'self' ${origemDoGateway()}${emDesenvolvimento ? " ws:" : ""}`,
    "object-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
  ].join("; ");
}

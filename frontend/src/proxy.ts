import { NextResponse } from "next/server";
import type { NextRequest } from "next/server";
import { gerarNonce, montarCsp } from "@/lib/csp";

const PUBLIC_PATHS = ["/login", "/registrar", "/esqueci-senha"];

const SEMPRE_LIBERADAS = ["/aceitar-convite", "/redefinir-senha", "/confirmar-email"];

const ROTAS_SO_ADMIN: { padrao: RegExp; voltarPara: string }[] = [
  { padrao: /^\/categorias\/[^/]+\/editar$/, voltarPara: "/categorias" },
  { padrao: /^\/fornecedores\/[^/]+\/editar$/, voltarPara: "/fornecedores" },
  { padrao: /^\/produtos\/[^/]+\/editar$/, voltarPara: "/produtos" },
  { padrao: /^\/usuarios(\/|$)/, voltarPara: "/" },
  { padrao: /^\/assinatura(\/|$)/, voltarPara: "/" },
];

function temRole(sessao: string, role: string): boolean {
  return sessao.split(",").includes(role);
}

function seguirComCsp(request: NextRequest) {
  const nonce = gerarNonce();
  const csp = montarCsp(nonce);

  const headersDoPedido = new Headers(request.headers);
  headersDoPedido.set("x-nonce", nonce);
  headersDoPedido.set("Content-Security-Policy", csp);

  const resposta = NextResponse.next({ request: { headers: headersDoPedido } });
  resposta.headers.set("Content-Security-Policy", csp);
  return resposta;
}

export function proxy(request: NextRequest) {
  const { pathname } = request.nextUrl;
  const isPublicPath = PUBLIC_PATHS.includes(pathname);
  const token = request.cookies.get("sessao")?.value;

  if (SEMPRE_LIBERADAS.includes(pathname)) {
    return seguirComCsp(request);
  }

  if (!token && !isPublicPath) {
    return NextResponse.redirect(new URL("/login", request.url));
  }

  const ehPlataforma = /^\/admin-plataforma(\/|$)/.test(pathname);

  if (token && !ehPlataforma && temRole(token, "SuperAdmin")) {
    return NextResponse.redirect(new URL("/admin-plataforma", request.url));
  }

  if (token && isPublicPath) {
    return NextResponse.redirect(new URL("/", request.url));
  }

  const rotaSoAdmin = ROTAS_SO_ADMIN.find((rota) => rota.padrao.test(pathname));
  if (token && rotaSoAdmin && !temRole(token, "Admin")) {
    const destino = new URL(rotaSoAdmin.voltarPara, request.url);
    destino.searchParams.set("aviso", "sem-permissao");
    return NextResponse.redirect(destino);
  }

  if (token && ehPlataforma && !temRole(token, "SuperAdmin")) {
    const destino = new URL("/", request.url);
    destino.searchParams.set("aviso", "sem-permissao");
    return NextResponse.redirect(destino);
  }

  return seguirComCsp(request);
}

export const config = {
  matcher: ["/((?!_next/static|_next/image|favicon.ico).*)"],
};

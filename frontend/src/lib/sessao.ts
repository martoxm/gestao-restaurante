import Cookies from "js-cookie";
import { decodeToken } from "@/lib/jwt";
import { ROLE_CLAIM, type DecodedToken } from "@/features/auth/types/auth";

let tokenEmMemoria: string | null = null;

export const COOKIE_SESSAO = "sessao";

const DURACAO_SESSAO_MS = 14 * 24 * 60 * 60 * 1000;

if (typeof window !== "undefined") {
  Cookies.remove("token", { path: "/" });
  Cookies.remove("refreshToken", { path: "/" });
}

export interface TokensSessao {
  token: string;
}

function rolesDoToken(token: string): string[] {
  const roles = decodeToken<DecodedToken>(token)?.[ROLE_CLAIM] as string | string[] | undefined;
  return !roles ? [] : Array.isArray(roles) ? roles : [roles];
}

export function salvarSessao({ token }: TokensSessao) {
  tokenEmMemoria = token;

  Cookies.set(COOKIE_SESSAO, rolesDoToken(token).join(",") || "nenhuma", {
    expires: new Date(Date.now() + DURACAO_SESSAO_MS),
    path: "/",
    sameSite: "strict",
    secure: window.location.protocol === "https:",
  });
}

export function limparSessao() {
  tokenEmMemoria = null;
  Cookies.remove(COOKIE_SESSAO, { path: "/" });
}

export function obterToken() {
  return tokenEmMemoria ?? undefined;
}

export function temSessao() {
  return Cookies.get(COOKIE_SESSAO) !== undefined;
}

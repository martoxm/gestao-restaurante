import axios, { type AxiosError, type AxiosInstance, type InternalAxiosRequestConfig } from "axios";
import type { LoginResponse } from "@/features/auth/types/auth";
import { limparSessao, obterToken, salvarSessao, temSessao } from "@/lib/sessao";

const AUTH_PUBLIC_PATHS = ["/auth/login", "/auth/registrar", "/auth/renovar", "/auth/convite", "/auth/aceitar-convite", "/auth/esqueci-senha", "/auth/redefinir-senha", "/auth/confirmar-email", "/auth/logout"];

const URL_GATEWAY = process.env.NEXT_PUBLIC_API_URL;

interface ConfigComRetentativa extends InternalAxiosRequestConfig {
  _jaRenovou?: boolean;
}

let renovacaoEmAndamento: Promise<string> | null = null;

export async function obterTokenOuRenovar(): Promise<string | undefined> {
  const token = obterToken();
  if (token || !temSessao()) return token;
  return renovarSessao().catch(() => undefined);
}

export function renovarSessao(): Promise<string> {
  if (!renovacaoEmAndamento) {
    renovacaoEmAndamento = (async () => {
      if (!temSessao()) throw new Error("Sem sessão.");

      const { data } = await axios.post<LoginResponse>(`${URL_GATEWAY}/identidade/api/v1/auth/renovar`, null, { withCredentials: true });
      salvarSessao(data);
      return data.token;
    })().finally(() => {
      renovacaoEmAndamento = null;
    });
  }

  return renovacaoEmAndamento;
}

export async function encerrarSessao() {
  try {
    await axios.post(`${URL_GATEWAY}/identidade/api/v1/auth/logout`, null, { withCredentials: true });
  } catch {
  } finally {
    limparSessao();
  }
}

function irParaLogin() {
  limparSessao();
  window.location.href = "/login";
}

function criarClienteApi(prefixoNoGateway: string, usaCookies = false): AxiosInstance {
  const cliente = axios.create({
    baseURL: `${URL_GATEWAY}/${prefixoNoGateway}/api/v1`,
    headers: {
      "Content-Type": "application/json",
    },
    withCredentials: usaCookies,
  });

  cliente.interceptors.request.use(async (config) => {
    const ehAuthPublica = AUTH_PUBLIC_PATHS.some((path) => (config.url ?? "").includes(path));
    const token = ehAuthPublica ? obterToken() : await obterTokenOuRenovar();

    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }

    return config;
  });

  cliente.interceptors.response.use(
    (response) => response,
    async (error: AxiosError) => {
      const config = error.config as ConfigComRetentativa | undefined;
      const requestUrl = config?.url ?? "";
      const isPublicAuthRequest = AUTH_PUBLIC_PATHS.some((path) =>
        requestUrl.includes(path)
      );

      if (
        error.response?.status !== 401 ||
        isPublicAuthRequest ||
        !config ||
        typeof window === "undefined"
      ) {
        return Promise.reject(error);
      }

      if (config._jaRenovou) {
        irParaLogin();
        return Promise.reject(error);
      }

      try {
        const novoToken = await renovarSessao();
        config._jaRenovou = true;
        config.headers.Authorization = `Bearer ${novoToken}`;
        return cliente(config);
      } catch {
        irParaLogin();
        return Promise.reject(error);
      }
    }
  );

  return cliente;
}


export const api = criarClienteApi("estoque");

export const apiIdentidade = criarClienteApi("identidade", true);

export const apiVendas = criarClienteApi("vendas");

export const apiPagamentos = criarClienteApi("pagamentos");

export const apiAssistente = criarClienteApi("assistente");

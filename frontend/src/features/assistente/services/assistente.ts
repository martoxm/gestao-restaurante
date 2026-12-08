import { apiAssistente } from "@/lib/axios";

export interface AcaoPendente {
  ferramenta: string;
  argumentos: Record<string, unknown>;
  descricao: string;
}

export interface RespostaAssistente {
  resposta: string;
  acaoPendente: AcaoPendente | null;
}

export interface ResultadoAcaoAssistente {
  sucesso: boolean;
  mensagem: string;
}

export async function perguntarAoAssistente(pergunta: string): Promise<RespostaAssistente> {
  const response = await apiAssistente.post<RespostaAssistente>("/assistente/perguntar", { pergunta });
  return response.data;
}

export async function confirmarAcaoAssistente(acao: AcaoPendente): Promise<ResultadoAcaoAssistente> {
  const response = await apiAssistente.post<ResultadoAcaoAssistente>("/assistente/confirmar-acao", {
    ferramenta: acao.ferramenta,
    argumentos: acao.argumentos,
  });
  return response.data;
}

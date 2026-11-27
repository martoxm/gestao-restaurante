import { apiAssistente } from "@/lib/axios";

export interface RespostaAssistente {
  resposta: string;
}

export async function perguntarAoAssistente(pergunta: string): Promise<RespostaAssistente> {
  const response = await apiAssistente.post<RespostaAssistente>("/assistente/perguntar", { pergunta });
  return response.data;
}

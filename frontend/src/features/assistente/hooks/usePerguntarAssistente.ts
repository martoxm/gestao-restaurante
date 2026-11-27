import { useMutation } from "@tanstack/react-query";
import { perguntarAoAssistente } from "@/features/assistente/services/assistente";

export function usePerguntarAssistente() {
  return useMutation({
    mutationFn: perguntarAoAssistente,
  });
}

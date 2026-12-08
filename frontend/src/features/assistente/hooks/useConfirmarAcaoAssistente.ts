import { useMutation, useQueryClient } from "@tanstack/react-query";
import { confirmarAcaoAssistente } from "@/features/assistente/services/assistente";

export function useConfirmarAcaoAssistente() {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: confirmarAcaoAssistente,
    onSuccess: ({ sucesso }) => {
      if (!sucesso) return;
      queryClient.invalidateQueries({ queryKey: ["produtos"] });
      queryClient.invalidateQueries({ queryKey: ["movimentacoes-estoque"] });
    },
  });
}

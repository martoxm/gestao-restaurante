import { useMutation } from "@tanstack/react-query";
import { salvarSessao } from "@/lib/sessao";
import { registrar } from "@/features/auth/services/auth";

export function useRegistrar() {

  return useMutation({
    mutationFn: registrar,
    onSuccess: (data) => {
      salvarSessao(data);
      window.location.assign("/");
    },
  });
}

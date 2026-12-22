import { useMutation } from "@tanstack/react-query"
import { salvarSessao } from "@/lib/sessao"
import { login } from "@/features/auth/services/auth"


export function useLogin() {


  return useMutation({
    mutationFn: login, //Aqui a gente fala pro useMutation: "quando alguém chamar mutate(dadosDeLogin), roda a função login com esses dados". É ela que faz a chamada de verdade pro backend e devolve uma Promise com a resposta (token, etc.).
    onSuccess: (data) => {//Esse callback só roda se a chamada der certo (status 2xx). Repara que o data é exatamente o que a função login devolveu — no caso, algo como { token: "..." }.
      salvarSessao(data)//Guarda o token em memória e as roles no cookie "sessao" (S1d); o refresh token já veio num cookie HttpOnly gravado pelo backend.
      window.location.assign("/")
    },
  })
}

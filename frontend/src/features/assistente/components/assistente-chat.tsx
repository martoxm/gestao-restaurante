"use client";

import { Fragment, useEffect, useRef, useState, type FormEvent, type ReactNode } from "react";
import { Send, Sparkles } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle, SheetTrigger } from "@/components/ui/sheet";
import { cn } from "@/lib/utils";
import { obterMensagemErro } from "@/lib/api-errors";
import { usePerguntarAssistente } from "@/features/assistente/hooks/usePerguntarAssistente";

interface Mensagem {
  autor: "usuario" | "assistente";
  texto: string;
  erro?: boolean;
}

const TAMANHO_MAXIMO = 500; // igual ao PerguntarAssistenteCommandValidator do backend

const SUGESTOES = [
  "Quais produtos estão com estoque baixo?",
  "Quanto eu vendi hoje?",
  "Como foram as vendas dos últimos 7 dias?",
  "Liste meus produtos com preço e estoque",
  "Detalhe a venda #1",
  "Por que vendas foram canceladas nos últimos 7 dias?",
  "Como dou entrada no estoque?",
  "Como convido um funcionário?",
];

function comNegrito(texto: string): ReactNode {
  return texto.split(/(\*\*[^*]+\*\*)/g).map((parte, i) =>
    parte.startsWith("**") && parte.endsWith("**") ? (
      <strong key={i}>{parte.slice(2, -2)}</strong>
    ) : (
      <Fragment key={i}>{parte}</Fragment>
    )
  );
}

export function AssistenteChat() {
  const [aberto, setAberto] = useState(false);
  const [pergunta, setPergunta] = useState("");
  const [mensagens, setMensagens] = useState<Mensagem[]>([]);
  const perguntar = usePerguntarAssistente();
  const fimRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    fimRef.current?.scrollIntoView({ behavior: "smooth" });
  }, [mensagens, perguntar.isPending]);

  function enviar(texto: string) {
    const limpo = texto.trim();
    if (!limpo || perguntar.isPending) return;

    setMensagens((atuais) => [...atuais, { autor: "usuario", texto: limpo }]);
    setPergunta("");

    perguntar.mutate(limpo, {
      onSuccess: ({ resposta }) =>
        setMensagens((atuais) => [...atuais, { autor: "assistente", texto: resposta }]),
      onError: (error) =>
        setMensagens((atuais) => [
          ...atuais,
          { autor: "assistente", texto: obterMensagemErro(error, "Não consegui responder agora. Tente de novo."), erro: true },
        ]),
    });
  }

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    enviar(pergunta);
  }

  return (
    <Sheet open={aberto} onOpenChange={setAberto}>
      <SheetTrigger asChild>
        <Button variant="ghost" size="sm" aria-label="Abrir o assistente">
          <Sparkles className="size-4 text-primary" />
          <span className="hidden sm:inline">Assistente</span>
        </Button>
      </SheetTrigger>

      <SheetContent side="right" className="flex w-full flex-col gap-0 sm:max-w-md">
        <SheetHeader className="border-b">
          <SheetTitle className="flex items-center gap-2">
            <Sparkles className="size-4 text-primary" />
            Assistente
          </SheetTitle>
          <SheetDescription>
            Pergunte sobre o seu estoque, suas vendas ou como usar o sistema. É uma IA e pode errar: confira os números importantes.
          </SheetDescription>
        </SheetHeader>

        <div className="flex-1 space-y-3 overflow-y-auto p-4">
          {mensagens.length === 0 && (
            <div className="space-y-2">
              <p className="text-sm text-muted-foreground">
                Clique numa pergunta pronta ou escreva a sua. Eu consulto o estoque e as vendas do seu restaurante e explico como usar o sistema.
              </p>
              {SUGESTOES.map((sugestao) => (
                <Button
                  key={sugestao}
                  variant="outline"
                  size="sm"
                  className="h-auto w-full justify-start whitespace-normal py-2 text-left"
                  onClick={() => enviar(sugestao)}
                >
                  {sugestao}
                </Button>
              ))}
            </div>
          )}

          {mensagens.map((mensagem, indice) => (
            <div
              key={indice}
              className={cn(
                "max-w-[85%] whitespace-pre-wrap rounded-lg px-3 py-2 text-sm",
                mensagem.autor === "usuario"
                  ? "ml-auto bg-primary text-primary-foreground"
                  : mensagem.erro
                    ? "bg-destructive/10 text-destructive"
                    : "bg-muted"
              )}
            >
              {mensagem.autor === "assistente" ? comNegrito(mensagem.texto) : mensagem.texto}
            </div>
          ))}

          {perguntar.isPending && (
            <div className="w-fit rounded-lg bg-muted px-3 py-2 text-sm text-muted-foreground">Pensando...</div>
          )}

          <div ref={fimRef} />
        </div>

        {mensagens.length > 0 && (
          <div className="flex gap-1.5 overflow-x-auto border-t px-3 pt-3 pb-1">
            {SUGESTOES.map((sugestao) => (
              <Button
                key={sugestao}
                type="button"
                variant="outline"
                size="sm"
                className="h-auto shrink-0 rounded-full px-3 py-1 text-xs font-normal"
                disabled={perguntar.isPending}
                onClick={() => enviar(sugestao)}
              >
                {sugestao}
              </Button>
            ))}
          </div>
        )}

        <form onSubmit={onSubmit} className={cn("flex gap-2 p-3", mensagens.length === 0 && "border-t")}>
          <Input
            value={pergunta}
            onChange={(event) => setPergunta(event.target.value)}
            placeholder="Digite sua pergunta..."
            maxLength={TAMANHO_MAXIMO}
            disabled={perguntar.isPending}
            autoFocus
          />
          <Button type="submit" size="icon" disabled={!pergunta.trim() || perguntar.isPending} aria-label="Enviar">
            <Send className="size-4" />
          </Button>
        </form>
      </SheetContent>
    </Sheet>
  );
}

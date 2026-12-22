"use client";

import { encerrarSessao } from "@/lib/axios";
import { LogOut, Warehouse } from "lucide-react";
import { Button } from "@/components/ui/button";
import { MobileNav } from "@/components/layout/mobile-nav";
import { ThemeToggle } from "@/components/layout/theme-toggle";
import { useUsuarioAtual } from "@/features/auth/hooks/useUsuarioAtual";
import { SinoNotificacoes } from "@/features/plataforma/components/sino-notificacoes";
import { AssistenteChat } from "@/features/assistente/components/assistente-chat";

export function Header() {
  const { isSuperAdmin } = useUsuarioAtual();

  async function handleLogout() {
    await encerrarSessao();
    window.location.assign("/login");
  }

  return (
    <header className="sticky top-0 z-10 flex h-14 items-center justify-between border-b bg-background/95 px-4 backdrop-blur supports-[backdrop-filter]:bg-background/60">
      <div className="flex items-center gap-2">
        <MobileNav />
        <Warehouse className="size-5 text-primary" />
        <span className="font-heading text-sm font-semibold">
          Gestão Restaurante
        </span>
      </div>

      <div className="flex items-center gap-2">
        {isSuperAdmin && <SinoNotificacoes />}
        {!isSuperAdmin && <AssistenteChat />}
        <ThemeToggle />
        <Button variant="outline" size="sm" onClick={handleLogout}>
          <LogOut className="size-4" />
          Sair
        </Button>
      </div>
    </header>
  );
}

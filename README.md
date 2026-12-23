# Gestão Restaurante

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![Next.js](https://img.shields.io/badge/Next.js-16-000000?logo=nextdotjs&logoColor=white)
![Azure](https://img.shields.io/badge/Azure-App%20Service%20%2B%20SQL-0078D4?logo=microsoftazure&logoColor=white)
![RabbitMQ](https://img.shields.io/badge/RabbitMQ-filas-FF6600?logo=rabbitmq&logoColor=white)

### 🌐 [Testar agora: gestao.martodev.online](https://gestao.martodev.online)

Crie a conta da sua empresa em **Criar conta**, cadastre uma categoria e um produto e faça uma venda. Os pagamentos são **só de teste**: use o cartão `4242 4242 4242 4242` (data futura e CVC qualquer), nunca um cartão de verdade. É um projeto de estudo: os dados podem ser apagados a qualquer momento.

<!-- GIF do sistema: grave a tela (ScreenToGif/ShareX), salve em docs/demo.gif e descomente a linha abaixo -->
<!-- ![Demonstração](docs/demo.gif) -->

Sistema de gestão para restaurantes — estoque, vendas, pagamentos, assinatura da plataforma e um assistente com IA — feito em **microserviços .NET** (CQRS + DDD) com front-end em **Next.js**. Vários restaurantes usam as mesmas APIs e o mesmo banco, e cada um só enxerga os próprios dados (multi-tenant). Projeto de estudo full stack, construído do zero em etapas.

**Hospedagem:** front na Vercel; APIs no Azure App Service, banco no Azure SQL e RabbitMQ no CloudAMQP.

## Stack

**Backend** — C# / .NET 10, Minimal API, CQRS com MediatR, DDD (entidades ricas, Value Objects, Domain Services, Domain Events), Entity Framework Core sobre SQL Server (Azure SQL), FluentValidation, ASP.NET Core Identity + JWT com refresh token, RabbitMQ (Outbox, idempotência e dead-letter), API Gateway com YARP, Stripe em modo teste, assistente com IA (Groq, tool calling) e servidor MCP (Model Context Protocol), OpenTelemetry + .NET Aspire, testes com xUnit e Testcontainers.

**Frontend** — Next.js (App Router) + TypeScript, Tailwind CSS, shadcn/ui, Axios, TanStack Query, Recharts, tema claro/escuro.

## Funcionalidades

**Restaurante**
- Conta da empresa: quem se cadastra cria o restaurante e já nasce `Admin`, com 14 dias de teste grátis
- Convite de funcionários por e-mail, com papel `Admin` ou `Funcionario` e limite de usuários por plano (Teste 3, Básico 5, Pro ilimitado)
- Tela de usuários (só Admin): trocar papel, desativar e reativar acesso
- Esqueci a senha, confirmação de e-mail e sessão renovada sozinha (refresh token)
- Produtos, Categorias e Fornecedores com busca, filtro, ordenação e paginação
- Exclusão lógica (soft delete): o item excluído some das listas, mas o histórico é preservado e o Admin pode reativá-lo
- Movimentação de estoque (entrada/saída) direto da linha do produto, com histórico filtrável
- Aviso por e-mail aos Admins quando um produto fica com estoque baixo
- Vendas numeradas por restaurante (#1, #2...), com baixa de estoque e cobrança automáticas; se faltar estoque ou o pagamento for recusado, a venda é cancelada e o estoque volta
- Dashboard com totais, gráficos, faturamento, ticket médio e produtos para repor
- Assinatura do plano Básico/Pro pelo Stripe Checkout (modo teste); com o teste ou o plano vencido, o login continua, mas a escrita fica bloqueada até pagar
- **Assistente com IA**: chat que responde perguntas sobre estoque e vendas consultando os dados reais do restaurante; também registra movimentação de estoque, sempre pedindo confirmação antes (card Confirmar/Cancelar)
- Layout responsivo (tabelas viram cartões no celular) e modo escuro

**Plataforma (SuperAdmin)**
- Painel com restaurantes por plano e situação, funil de conversão, MRR estimado e cadastros por dia
- Busca e filtros de restaurantes, com detalhes, mudança de plano, extensão do teste, ativar/desativar, reenviar convite e forçar logout
- Auditoria de toda ação do SuperAdmin e sino de notificações (cadastros, assinaturas, renovações e vencimentos)

## Arquitetura

```mermaid
flowchart LR
    U([Navegador]) --> F[Front Next.js<br/>Vercel]
    F --> G[API Gateway<br/>YARP + JWT]
    G --> I[Identidade]
    G --> E[Estoque]
    G --> V[Vendas]
    G --> P[Pagamentos<br/>/assinaturas]
    G --> A[Assistente IA]
    A -->|MCP| MC[Api.Mcp<br/>Estoque]
    A -->|HTTP| V
    A <--> GQ[Groq]
    I & E & V & P & MC --> DB[(Azure SQL<br/>1 schema por API)]
    I & E & V & P <-->|Outbox| MQ{{RabbitMQ}}
    MQ --> M[Email] --> SMTP[Gmail]
    P <-->|webhook HMAC| S[Stripe teste]
```

**Saga da venda (por filas):**

```mermaid
sequenceDiagram
    participant V as Vendas
    participant E as Estoque
    participant P as Pagamentos
    V->>E: baixar-estoque
    E-->>V: baixado / sem saldo
    V->>P: processar-pagamento
    P-->>V: aprovado / recusado
    alt recusado
        V->>E: devolver-estoque (compensação)
    end
```

- `backend/services/Gateway` — porta única do front: repassa `/identidade`, `/estoque`, `/vendas`, `/assistente` e `/pagamentos/api/v1/assinaturas`, confere o JWT na entrada, concentra o CORS, limita requisições por IP e esconde os endpoints internos
- `backend/services/Identidade` — usuários, roles, restaurantes, planos, convites e painel da plataforma; é a única API que gera o token
- `backend/services/Estoque` — produtos, categorias, fornecedores e movimentações
- `backend/services/Vendas` — vendas e itens; lê nome e preço de uma cópia local dos produtos, mantida pelo Estoque via fila
- `backend/services/Pagamentos` — cobrança das vendas (gateway falso ou Stripe em modo teste, com webhook assinado por HMAC) e do plano da assinatura
- `backend/services/Estoque/Api.Mcp` — servidor MCP do Estoque (stdio para clientes como o Claude Code, HTTP para o Assistente): expõe `listar_produtos`, `obter_produto`, `listar_movimentacoes_estoque` e `registrar_movimentacao_estoque`, com o mesmo JWT e o mesmo isolamento por restaurante
- `backend/services/Assistente` — chat com IA (Groq): é cliente MCP do Api.Mcp (as tools do estoque vêm do `tools/list`, sem código à mão) e consulta Vendas por HTTP repassando o token; ação de escrita nunca roda direto, volta como `acaoPendente` e só executa em `POST /api/v1/assistente/confirmar-acao`. Se o MCP estiver fora, responde só com as tools de Vendas
- `backend/services/Email` — só envia e-mails: escuta a `email-queue` e manda pelo SMTP
- `backend/shared/Core` e `Core.Persistencia` — código comum: `Entity`, Value Objects, validação, erros, JWT, CorrelationId, mensageria, Outbox e idempotência
- `backend/AppHost` e `backend/shared/ServiceDefaults` — .NET Aspire: sobe tudo junto, com OpenTelemetry e `/health`

Cada API segue Clean Architecture (`Domain` → `Application` → `Infrastructure` → `Api`, mais `Contracts` com os DTOs), com o código em português (linguagem ubíqua).

Alguns detalhes:

- **Saga da venda**: Vendas → baixa o estoque → cobra → confirma; qualquer recusa cancela e devolve o estoque (compensação), tudo por filas do RabbitMQ.
- **Outbox + idempotência**: a mensagem é gravada na mesma transação do dado e publicada depois por um worker; cada consumidor marca o que já processou, e o que falha 5 vezes vai para a dead-letter queue.
- **Multi-tenant**: o `restauranteId` vem do JWT e vira Global Query Filter do EF Core; testes de isolamento (inclusive em SQL Server real) garantem que um restaurante não lê dados de outro.
- **Banco**: um banco só, com um schema por API (`identidade`, `estoque`, `vendas`, `pagamentos`, `email`) e sem FK nem JOIN entre APIs. As tabelas de negócio são criadas por script SQL; só as do Identity usam Migration.
- **Concorrência otimista** (`rowversion`) em produtos e vendas, e retry automático em falhas passageiras do SQL.

- **Decisões de arquitetura** registradas como ADRs em [`docs/adr/`](docs/adr/README.md) (RabbitMQ, schema por API, Outbox, gateway, sem AutoMapper...).

O frontend fica em `frontend/src`, organizado por funcionalidade (`features/produtos`, `features/vendas`, `features/plataforma`, ...).

## Como rodar localmente

**Pré-requisitos**: .NET 10 SDK, Node.js, SQL Server (local ou Azure SQL), Docker Desktop (RabbitMQ e testes de integração) e `dotnet tool install --global dotnet-ef`.

### 1. Banco de dados

Rode os scripts de `backend/services/Estoque/Database/scripts/` em ordem numérica. Entre o `05` e o `07`, crie as tabelas do Identity:

```bash
dotnet ef database update --project backend/services/Identidade/Infrastructure --startup-project backend/services/Identidade/Api
```

Observações: o `06` é só um modelo para promover alguém a Admin (opcional); o `10` só é necessário se o banco tiver dados antigos sem restaurante. Os scripts sem `USE` devem ser rodados com o banco `RestauranteEstoqueDb` selecionado.

### 2. Configuração

Todas as APIs compartilham o mesmo *user-secrets*. Fora da sua máquina, defina por variável de ambiente pelo menos `Jwt__Secret`, `ConnectionStrings__DefaultConnection` e `ApiInterna__Chave`.

O `Jwt:Secret` é a chave que assina e confere os tokens:

- **Em Development** não precisa configurar nada: cada API que usa JWT tem um valor de exemplo no `appsettings.Development.json`.
- **Em qualquer outro ambiente** ele é obrigatório, com pelo menos 32 bytes e o mesmo valor em todas as APIs. Sem isso, a API não sobe. O valor de exemplo é público: nunca use fora da sua máquina. Para gerar um:

```bash
openssl rand -base64 48
```

Opcionais, sempre no user-secrets:

- **E-mail (Gmail)**: `Email:Usuario` e `Email:Senha` (uma [senha de app](https://myaccount.google.com/apppasswords)). Sem isso, as mensagens vão para a `email-queue.dlq`.
- **Assistente (Groq)**: `Assistente:Provedor` = `Groq` e `Groq:ChaveApi` (chave gratuita em [console.groq.com](https://console.groq.com)). Sem isso, usa um provedor falso. `ApiEstoqueMcp:Url` e `ApiVendas:Url` já apontam para as portas locais.
- **Stripe (modo teste)**: `Gateway:Provedor` = `Stripe`, `Stripe:ChaveSecreta` e `Stripe:SegredoWebhook`. Sem isso, usa o gateway falso.
- **SuperAdmin**: `SuperAdmin:Email` e `SuperAdmin:Senha` — a Identidade cria a conta ao subir.

```bash
dotnet user-secrets set "Email:Usuario" "seu.email@gmail.com" --project backend/services/Email/Api
```

### 3. RabbitMQ

```bash
docker run -d --name rabbitmq --restart unless-stopped -p 5672:5672 -p 15672:15672 rabbitmq:4-management
```

Painel em http://localhost:15672 (`guest`/`guest`).

### 4. Backend

Na primeira vez:

```bash
dotnet dev-certs https --trust
```

O jeito mais simples é subir tudo pelo Aspire:

```bash
dotnet run --project backend/AppHost
```

Ou cada API no seu terminal, com `--launch-profile https`:

| API | Projeto | HTTPS |
|---|---|---|
| Identidade | `backend/services/Identidade/Api` | `https://localhost:7010` |
| Estoque | `backend/services/Estoque/Api` | `https://localhost:7008` |
| Vendas | `backend/services/Vendas/Api` | `https://localhost:7012` |
| Pagamentos | `backend/services/Pagamentos/Api` | `https://localhost:7014` |
| Email | `backend/services/Email/Api` | `https://localhost:7016` |
| Gateway | `backend/services/Gateway/Api` | `https://localhost:7018` |
| Assistente | `backend/services/Assistente/Api` | `https://localhost:7020` |
| Servidor MCP | `backend/services/Estoque/Api.Mcp` (com `--http`) | `https://localhost:7022` |

Cada API tem Swagger em `/swagger` (na própria porta, não pelo gateway) e `/health`. Cartões de teste do gateway falso: `tok_aprovado`, `tok_saldo_insuficiente`, `tok_fraude`, `tok_gateway_fora`.

### 5. Frontend

Crie `frontend/.env.local` apontando para o gateway:

```
NEXT_PUBLIC_API_URL=https://localhost:7018
```

```bash
npm install --prefix frontend
```

```bash
npm run dev --prefix frontend
```

O app sobe em `http://localhost:3000`. Crie a conta da empresa em `/registrar`.

## Testes

```bash
dotnet test backend/GestaoRestaurante.slnx
```

Cobrem regras de domínio, Handlers, isolamento entre restaurantes, **regras de arquitetura** (NetArchTest: o Domain não depende de EF/MediatR/ASP.NET, o Application não enxerga o Infrastructure...), **contratos das mensagens** das filas (o JSON não muda de nome e mensagens antigas continuam sendo lidas) e, com o Docker aberto, testes de integração num SQL Server em container (Testcontainers) — sem Docker, eles são pulados.

## Deploy

- **Front**: Vercel (plano Hobby), lendo a pasta `frontend` da branch `prod`, com `NEXT_PUBLIC_API_URL` apontando para o gateway.
- **APIs**: 8 Web Apps Linux no Azure App Service, no mesmo plano (Identidade, Estoque, Vendas, Pagamentos, Email, Gateway, Assistente e Api.Mcp), publicadas pelo `azure-pipelines.yml` (Azure DevOps) a cada push na `prod`. Segredos e URLs vêm das App Settings (`Jwt__Secret`, `ConnectionStrings__DefaultConnection`, `RabbitMq__Url`, `ApiInterna__Chave`, `Groq__ChaveApi`, `ApiEstoqueMcp__Url`, clusters do YARP...), nunca do repositório.
- **Banco**: Azure SQL com a oferta gratuita (pausa sozinho quando fica parado).
- **Mensageria**: RabbitMQ gerenciado no CloudAMQP (`RabbitMq__Url` com `amqps://`).
- **Saúde**: `/alive` (não toca no banco, usado pelo health check do App Service) e `/health` (banco e RabbitMQ).

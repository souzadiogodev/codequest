# CodeQuest

[![CI](https://github.com/souzadiogodev/codequest/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/souzadiogodev/codequest/actions/workflows/ci.yml)

Plataforma de estudo full stack em **.NET 10, React e PostgreSQL**, com um **servidor MCP** que conecta
o app ao Claude.

O estudo acontece em uma conversa com a IA. O CodeQuest guarda a trilha, o que já foi aprendido de cada
conceito e quando revisar. Antes de ensinar, a IA consulta esse mapa; depois, registra o resultado.
É um projeto pessoal, em uso no meu próprio estudo.

## Telas

Imagens com dados fictícios.

**Mapa do conhecimento**: o que revisar hoje e a situação de cada conceito.

![Mapa do conhecimento: revisões de hoje e módulos com a contagem de conceitos por situação](docs/imagens/mapa.png)

**Painel**: nível, XP, streak, atividade dos últimos 30 dias e radar por módulo.

![Painel com nível, XP, gold, streak, atividade e radar de habilidades](docs/imagens/painel.png)

**Árvore de habilidades**: módulos da trilha, nível de cada tópico e boss.

![Árvore de habilidades com os módulos e o nível de cada tópico](docs/imagens/arvore.png)

## Tecnologias

| Área | O que usa |
|---|---|
| Back-end | C#, ASP.NET Core (.NET 10), Entity Framework Core, API REST, JWT |
| Banco | PostgreSQL 17, com migrations |
| Front-end | React 18, React Router, Vite |
| IA | servidor MCP (Model Context Protocol) para o Claude; API do Gemini para exercícios e correção |
| Testes | xUnit, Testcontainers, Vitest, Testing Library |
| Infra | Docker, Docker Compose, Nginx, GitHub Actions |

## Arquitetura

```mermaid
flowchart TB
    Navegador["Site (React)"] -->|REST + JWT| API["API (ASP.NET Core)"]
    Claude["Claude"] -->|MCP via stdio| MCP["Servidor MCP (.NET)"]
    API --> Regras["Serviços e regras de negócio"]
    MCP --> Regras
    Regras --> Banco[("PostgreSQL")]
    API -->|exercícios e correção| Gemini["Gemini"]
```

A API e o servidor MCP são duas entradas para os mesmos serviços: a regra existe em um lugar só.

## Como a IA foi organizada

```mermaid
flowchart LR
    A["iniciar_aula"] --> B["ler_material"] --> C["registrar_conceito"] --> D["encerrar_aula"]
```

- **Memória fora do chat**: o mapa fica no banco; a ficha do aluno e o diário de cada aula, em arquivos.
  Uma conversa nova continua de onde a anterior parou.
- **A IA relata, a regra decide**: o modelo informa como o aluno foi (não pegou, com ajuda, sozinho).
  Quem define se ele domina o conceito e quando revisar é código em C#, com teste.
- **Ferramentas com papel claro**: são 6, e a descrição de cada uma diz ao modelo quando usá-la.
- **Falha segura**: se a gravação do diário ou da ficha falhar, o fechamento da aula é desfeito nos
  arquivos e no banco.

## Como o projeto foi feito

- **Em fases**: trilha, mapa do conhecimento, servidor MCP e tela do mapa, cada uma testada antes de
  entrar.
- **Mais de 300 testes** automatizados, entre unitários, integração e front-end.
- **Entrega**: uma branch por assunto; a `main` só recebe o que já passou no CI da `dev`.
- **Problemas resolvidos no caminho**:
  - o dia virava às 21h no Brasil, por causa do UTC, e isso afetava streak, missões e painel;
  - o diário podia se perder se o banco falhasse bem na hora de fechar a aula.

Desenvolvido com apoio do Claude Code: defini o escopo, as fases e os limites, e aprovei cada entrega.

## Funcionalidades

- **Trilha** com 13 módulos, dos fundamentos à liderança técnica.
- **Mapa do conhecimento**: situação de cada conceito (domina, parcial, não pegou), o que faltou e as
  revisões do dia.
- **Prática com IA**: exercícios, testes de avaliação e mentor para dúvidas.
- **Gamificação**: missões, XP, gold, streak, boss por módulo, loja e sessões de foco (Pomodoro).

## Decisões técnicas

- **Regras em classes puras**, sem banco nem relógio, testadas isoladamente. Exemplo:
  [`PoliticaDominio`](CodeQuest/Services/Regras/PoliticaDominio.cs), a revisão espaçada em que ninguém
  domina um conceito no mesmo dia em que aprendeu.
- **Falha esperada não é exceção**: os serviços devolvem `Resultado<T>`.
- **Autenticação**: senha com PBKDF2; refresh token de uso único, com rotação e só o hash no banco;
  limite de tentativas de login por IP.
- **Data e hora**: instantes em UTC e virada do dia no fuso de São Paulo, em
  [um único lugar](CodeQuest/Common/FusoHorario.cs).
- **Integridade no banco**: um índice único parcial garante no máximo uma aula aberta por jogador.
- **IA opcional**: sem a chave do Gemini, o app sobe e o resto continua funcionando.
- **Leitura de arquivos restrita no MCP**: `ler_material` só abre os nomes de uma lista fixa e recusa
  qualquer outro caminho.

## Testes

- **Unitários** nas regras e nos serviços.
- **Integração** na API e no servidor MCP, com PostgreSQL real em contêiner (Testcontainers).
- **Front-end** nas telas, na autenticação e no cliente da API.

O CI roda os três, e os builds, a cada push ou pull request em `main` e `dev`.

## Estrutura

| Pasta | Conteúdo |
|---|---|
| `CodeQuest/` | API, serviços, regras e migrations |
| `CodeQuest.Mcp/` | servidor MCP |
| `frontend/` | site em React |
| `CodeQuest.Tests/` | testes unitários |
| `CodeQuest.IntegrationTests/` | testes de integração |
| `prototipo/` | telas estáticas que serviram de base para o site |

## Como rodar

Precisa só do Docker.

1. Copie `.env.example` para `.env` e preencha `POSTGRES_PASSWORD`, a mesma senha em
   `ConnectionStrings__CodeQuest`, e `Jwt__Secret` (aleatório, 32 caracteres ou mais).
   `Gemini__ApiKey` é opcional: sem ela o app sobe, mas a parte com IA não funciona.
2. Suba tudo:
   ```
   docker compose up -d --build
   ```
3. Abra http://localhost:3000 e crie a conta.

A API fica em http://localhost:8080 e aplica as migrations ao iniciar. Se a 5432 ou a 8080 já
estiverem em uso, mude `PORTA_BANCO` e `PORTA_API` no `.env`; ao mudar a do banco, mude também a
connection string. Os contêineres voltam sozinhos quando o Docker abre.

## Desenvolvimento

Precisa do SDK do .NET 10, do Node 22 e do Docker. Em terminais separados:

```
docker compose up -d db
dotnet run --project CodeQuest
cd frontend && npm ci && npm run dev
```

A API sobe em http://localhost:5289 e o site em http://localhost:5173.

Testes (os de integração exigem o Docker rodando):

```
dotnet test CodeQuest.Tests
dotnet test CodeQuest.IntegrationTests
cd frontend && npm test
```

## Servidor MCP

O banco precisa estar no ar e a conta, criada no site. Publique o executável fora do repositório:

```
dotnet publish CodeQuest.Mcp -c Release -o <pasta-de-destino>
```

Depois registre no Claude Code ou no Claude Desktop, em `mcpServers`:

```json
{
  "mcpServers": {
    "codequest": {
      "command": "<pasta-de-destino>\\CodeQuest.Mcp.exe",
      "args": [],
      "env": {
        "ConnectionStrings__CodeQuest": "Host=localhost;Port=5432;Database=codequest;Username=postgres;Password=SUA_SENHA",
        "CODEQUEST_LOGIN": "SEU_LOGIN",
        "CODEQUEST_ESTUDOS_DIR": "<pasta-de-estudos>"
      }
    }
  }
}
```

A senha fica só nessa configuração local. A pasta de estudos precisa ter `professor.md` (roteiro da
aula) e `ficha.md` (resumo do aluno); `material/` é opcional. O servidor cria `diarios/` e `fichas/`.

| Ferramenta | Para quê |
|---|---|
| `iniciar_aula` | abre a aula e traz roteiro, ficha, último diário, revisões e próximo tópico |
| `ver_mapa` | mostra a trilha e o que já se sabe de cada conceito |
| `ler_material` | lê, em páginas, os arquivos de aula citados na trilha |
| `registrar_conceito` | grava o que foi mostrado e agenda a revisão |
| `ajustar_trilha` | acrescenta um tópico ou põe um módulo em foco |
| `encerrar_aula` | grava o diário, atualiza a ficha e fecha a aula |

O material de aula é dos professores e não faz parte deste repositório.

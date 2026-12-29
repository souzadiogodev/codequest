namespace CodeQuest.Data;

/// <summary>Tópico da trilha. Prioridade usa a escala de <c>Topico.Prioridade</c>:
/// 1 essencial, 2 importante, 3 depois.</summary>
public sealed record TopicoTrilha(string Nome, int Prioridade);

/// <summary>Módulo da trilha: posição, nome, tópicos em ordem de estudo e material de aula (se houver).</summary>
/// <param name="Material">
/// Nomes dos arquivos de aula que cobrem o módulo. Só a REFERÊNCIA fica no repositório: o
/// conteúdo é dos professores e o repo é público, então os arquivos ficam na máquina do aluno.
/// </param>
public sealed record ModuloTrilha(int Ordem, string Nome, TopicoTrilha[] Topicos, string[] Material);

/// <summary>
/// Trilha sênior .NET + Azure + IA. É dado puro (sem EF) para ser revisada e testada isolada;
/// o <see cref="DatabaseSeeder"/> só sincroniza o banco com ela. Nenhum módulo nasce bloqueado.
/// </summary>
public static class TrilhaSenior
{
    /// <summary>Módulo estudado em paralelo, uma vez por semana, em vez de esperar o fim da trilha.</summary>
    public const string ModuloParalelo = "IA com .NET";

    private static TopicoTrilha Essencial(string nome) => new(nome, 1);
    private static TopicoTrilha Importante(string nome) => new(nome, 2);
    private static TopicoTrilha Depois(string nome) => new(nome, 3);

    public static readonly IReadOnlyList<ModuloTrilha> Modulos =
    [
        new(0, "Revisão dos fundamentos",
            [
                Essencial("Tipos por valor e por referência"),
                Essencial("Classes, interfaces e polimorfismo"),
                Essencial("Coleções e LINQ básico"),
                Essencial("Exceções"),
                Essencial("SQL essencial (JOIN, GROUP BY)"),
                Importante("Records, imutabilidade e pattern matching"),
                Importante("Git no dia a dia"),
            ],
            ["PANET.AulaPratica1.md", "PANET.AulaPratica2.md"]),

        new(1, "C# a fundo",
            [
                Essencial("Generics, delegates e eventos"),
                Essencial("Execução adiada no LINQ"),
                Essencial("Async/await por dentro"),
                Essencial("Cancelamento"),
                Essencial("Condição de corrida e locks"),
                Importante("Coleções concorrentes"),
                Importante("Memória e garbage collector"),
                Importante("Benchmark e diagnóstico"),
                Depois("Channels e backpressure"),
            ],
            ["PANET.AulaPratica5.md", "PANET.AulaPratica6.md"]),

        new(2, "Algoritmos e estruturas de dados",
            [
                Essencial("Complexidade (Big O)"),
                Essencial("Arrays, strings e hash"),
                Essencial("Dois ponteiros e janela deslizante"),
                Essencial("Pilhas e filas"),
                Importante("Busca binária e ordenação"),
                Importante("Árvores e grafos"),
                Depois("Programação dinâmica básica"),
            ],
            []),

        new(3, "SQL Server e EF Core",
            [
                Essencial("CTE e window functions"),
                Essencial("Views e functions"),
                Essencial("Transações e TRY/CATCH"),
                Essencial("Stored procedures"),
                Essencial("Índices e plano de execução"),
                Essencial("Mapeamento e migrations no EF Core"),
                Essencial("Rastreamento e N+1"),
                Importante("Triggers e auditoria"),
                Importante("Isolamento, locks e deadlock"),
                Importante("Concorrência otimista"),
                Importante("Paginação e consultas compiladas"),
                Depois("Dapper e quando usar"),
            ],
            ["Atividade_Prática_Avaliativa_P1_Cadastro_Clientes_SQLServer.pdf", "PANET.AulaPratica4.md",
             "DWNet.Pratica6.EntityFramework.md"]),

        new(4, "Testes",
            [
                Essencial("O que vale testar"),
                Essencial("Testes unitários (xUnit)"),
                Essencial("Dublês: fake, stub e mock"),
                Essencial("Integração com WebApplicationFactory"),
                Importante("Banco efêmero (Testcontainers)"),
                Depois("Teste de carga"),
            ],
            ["PANET.AulaTeorica8.md", "PANET.AulaPratica6.md"]),

        new(5, "APIs de produção e segurança",
            [
                Essencial("HTTP: métodos, status e cache"),
                Essencial("Pipeline e middlewares"),
                Essencial("Desenho de API REST e Problem Details"),
                Essencial("CORS"),
                Essencial("Autenticação com cookie e JWT"),
                Essencial("Autorização: roles, claims e policies"),
                Essencial("Idempotência"),
                Essencial("Resiliência: timeout, retry e circuit breaker"),
                Importante("Cache de aplicação: output cache e Redis"),
                Importante("OWASP Top 10"),
                Importante("OAuth 2.0 e OpenID Connect"),
                Importante("Versionamento de API"),
                Depois("Tempo real com SignalR"),
            ],
            ["DWNet.Aula2.ProtocoHtpp.md", "DWNet.Pratica7.MinimalApi.md", "DWNet.Pratica8.Jwt.md",
             "DWNet.Pratica10.IdentityDocker.md", "PANET.AulaPratica7.md", "Guia_Exame_DWNET_2026.2.pdf"]),

        new(6, "Arquitetura de software",
            [
                Essencial("SOLID aplicado"),
                Essencial("Injeção de dependência e tempo de vida"),
                Essencial("Design patterns que se usam de verdade"),
                Essencial("Monólito modular x microsserviços"),
                Importante("Arquitetura hexagonal e Clean"),
                Importante("DDD: contextos e agregados"),
                Importante("Refatoração de código legado"),
                Depois("CQRS"),
            ],
            ["PANET.AulaTeorica8.md", "DWNet.Pratica5.Repository.md"]),

        new(7, "Front-end com React",
            [
                Importante("TypeScript essencial"),
                Importante("Componentes, estado e efeitos"),
                Importante("Consumo de API e estados de requisição"),
                Importante("Autenticação no front"),
                Depois("Testes de componente"),
            ],
            ["DWNet.Pratica9.NextJsJwt.md"]),

        new(8, "Mensageria e sistemas distribuídos",
            [
                Essencial("Filas, exchanges e acks (RabbitMQ)"),
                Essencial("Retry e dead-letter queue"),
                Essencial("Consumidor idempotente"),
                Essencial("Outbox"),
                Importante("Azure Service Bus"),
                Importante("Kafka: partições e offsets"),
                Importante("Saga e consistência eventual"),
            ],
            []),

        new(9, "Azure e operação",
            [
                Essencial("Docker para .NET"),
                Essencial("CI/CD"),
                Essencial("App Service, Functions e Container Apps"),
                Essencial("Logs, métricas e tracing (OpenTelemetry)"),
                Importante("Identidade e segredos (Entra ID, Key Vault)"),
                Importante("Azure SQL e Blob Storage"),
                Importante("Incidentes e postmortem"),
                Importante("Kubernetes e AKS"),
                Depois("Infraestrutura como código (Bicep)"),
            ],
            ["DWNet.Pratica10.IdentityDocker.md"]),

        new(10, "System design",
            [
                Essencial("Levantar requisitos e estimar carga"),
                Essencial("Escala horizontal e balanceamento"),
                Importante("Cache distribuído"),
                Importante("Replicação e particionamento"),
                Importante("Consistência x disponibilidade"),
                Importante("Casos práticos completos"),
            ],
            []),

        new(11, ModuloParalelo,
            [
                Essencial("Como um LLM funciona: tokens, contexto e alucinação"),
                Essencial("LLM em uma API com Microsoft.Extensions.AI"),
                Essencial("Saída estruturada e tool calling"),
                Essencial("MCP"),
                Essencial("Engenharia de contexto"),
                Essencial("Embeddings e busca vetorial"),
                Essencial("RAG: do básico à busca híbrida e reordenação"),
                Essencial("Avaliação de respostas"),
                Importante("Agentes e fluxos (Microsoft Agent Framework)"),
                Importante("Segurança: prompt injection e limites"),
                Importante("IA em produção: rastreio, latência e custo"),
                Importante("Microsoft Foundry e Azure AI Search"),
                Importante("Desenvolver e revisar código com IA"),
                Depois("Python para ler código de IA"),
            ],
            []),

        new(12, "Liderança técnica",
            [
                Importante("Registro de decisão (ADR)"),
                Importante("Trade-offs e estimativas"),
                Importante("Code review que ensina"),
                Importante("Comunicação com não técnicos"),
                Importante("Entrevista comportamental"),
                Depois("Mentoria"),
            ],
            []),
    ];
}

# Plano de Modernização — Softprime.Framework

> Documento de **planejamento e gestão de backlog**. Não descreve modernização concluída, e sim o estado atual verificado e o plano para evoluir com segurança. Decisões que dependem de informação ainda inacessível estão marcadas como **Pendente de validação**.
>
> Auditoria inicial: 2026-11-03 (commit `27ca3c1`) · Atualização de acompanhamento: 2026-12-02 · Branch base: `main` (commit `d3ce45e`).

## Sumário

- [Estado atual verificado](#estado-atual-verificado)
- [Inventário de consumidores e dependências (#10)](#inventário-de-consumidores-e-dependências-10)
- [Estratégia de testes e baseline comportamental (#7)](#estratégia-de-testes-e-baseline-comportamental-7)
- [Baseline de APIs públicas e compatibilidade binária/comportamental (#11)](#baseline-de-apis-públicas-e-compatibilidade-bináriacomportamental-11)
- [Arquitetura alvo proposta](#arquitetura-alvo-proposta)
- [Matriz de compatibilidade](#matriz-de-compatibilidade)
- [Política NuGet](#política-nuget)
- [Padronização de metadados e versões (#9)](#padronização-de-metadados-e-versões-9)
- [CI/CD planejado (#8)](#cicd-planejado-8)
- [Plano de modernização ASP.NET Core / MVC (#4)](#plano-de-modernização-aspnet-core--mvc-4)
- [Plano de modernização da camada de dados (#5)](#plano-de-modernização-da-camada-de-dados-5)
- [Plano de migração (fases e gates)](#plano-de-migração-fases-e-gates)
- [Auditoria de dependências e segurança (`Common.Security`) (#6)](#auditoria-de-dependências-e-segurança-commonsecurity-6)
- [Backlog de issues](#backlog-de-issues)
- [Riscos / pendências](#riscos--pendências)

---

## Estado atual verificado

Fatos confirmados por leitura direta do repositório (não inferidos):

- Solution única: `src/Softprime.Framework.All.sln` com **15 projetos de biblioteca** em 5 áreas (general, data, api, mail, multitenant): 14 projetos em `Version=2.0.0` e `Softprime.Framework.EFCore10` em `Version=3.0.0` ([#46]).
- **14 projetos em `Version=2.0.0`** e **`EFCore10` em `Version=3.0.0`**, todos sem `PackageId` explícito (o id do pacote é o nome do projeto) e com `GeneratePackageOnBuild=true`.
- **Já existentes na `main`:** 12 projetos de testes de caracterização (incluindo `EF6`/`NH` com cenários SQL Server/Oracle [#54] e `EFCore10` [#76]) + `tests/PackageSmoke` ([#51]–[#58]), `src/Directory.Build.props` e `PublicAPI.*.txt` ([#67]), workflows `.github/workflows/sdk-ci.yml` (preflight, `TreatWarningsAsErrors`, caracterização e validação de pacotes/assets — [#58], [#78]) e `.github/workflows/samples-ci.yml`, 8 samples (`01-Common` a `08-CompleteSample`, com `03-Data-EFCore` migrado para `EFCore10` — [#19], [#20], [#77]), remoção de `netstandard2.1` nos compartilhados/legados ([#71]), modernização de `Api`/`Multitenancy` para `3.0.0` ([#72]), atualização de dependências ([#73]), modernização de `Common.Security` ([#74]) e desacoplamento de `ITemplateRenderer` + `RazorLight 2.3.1` em `Mailer` ([#75]). **Pendente na Fase 3 ([#79]):** workflow manual de publicação (`workflow_dispatch`), saneamento de feed privado/depreciação de `EFCore5` e homologação com aplicações-piloto (`net48` e moderna). `Directory.Packages.props` permanece adiado.
- Metadados NuGet (Authors `Marcelo Paiva`, Company `Softprime`, licença `LICENSE.txt` MIT, ícone `logo-nuget.png`, URLs do GitHub) estão **duplicados** em cada `.csproj`.
- A dependência `Domain → DAL` existe e é intencional no desenho atual (entidades de domínio referenciam contratos de persistência). Classificar como "a corrigir" exigiria decisão — **não** refatorar agora.

### Matriz factual de projetos (verificada)

| Projeto | Área | Targets atuais | Dependências diretas relevantes | Dependentes internos |
|---|---|---|---|---|
| Common | general | `netstandard2.0;netstandard2.1` | `System.ComponentModel.Annotations` 5.0.0 | — (utilitário) |
| Domain | data | `netstandard2.0;netstandard2.1;net48` | `System.ComponentModel.Annotations` 5.0.0; → DAL | — |
| DAL | data | `netstandard2.0;netstandard2.1;net48` | (nenhuma externa) | Domain, EFCore3, EFCore5, EFCore10, EF6, NH |
| EFCore3 | data | `netstandard2.0;netstandard2.1;net48` | `Microsoft.EntityFrameworkCore` 3.1.11; → DAL | — |
| EFCore5 | data | `netstandard2.1` | `Microsoft.EntityFrameworkCore` 5.0.2; → DAL | — |
| EF6 | data | `netstandard2.1;net48` | `EntityFramework` 6.4.4; → DAL | — |
| NH | data | `netstandard2.0;netstandard2.1;net48` | `NHibernate` 5.3.5, `FluentNHibernate` 3.1.0; → DAL | — |
| Api.Dto | api | `netstandard2.0;netstandard2.1` | (nenhuma externa) | Api, Api.Client |
| Api | api | `netstandard2.0;netstandard2.1` | `Microsoft.AspNetCore.Mvc` 2.2.0 (+ Abstractions); → Api.Dto | — |
| Api.Client | api | `netstandard2.0;netstandard2.1` | `Newtonsoft.Json` 12.0.3; → Api.Dto | — |
| Mailer | mail | `netstandard2.0;netstandard2.1;net48` | `RazorLight` 2.0.0-rc.3 | Mailer.AWS, Mailer.SendGrid |
| Mailer.AWS | mail | `netstandard2.0;netstandard2.1;net48` | `AWSSDK.SimpleEmailV2` 3.5.1.25; → Mailer | — |
| Mailer.SendGrid | mail | `netstandard2.0;netstandard2.1;net48` | `SendGrid` 9.22.0; → Mailer | — |
| Multitenancy | multitenant | `netstandard2.0;netstandard2.1;net48` | `Microsoft.AspNetCore` 2.2.0, `Microsoft.Extensions.Caching.Memory` 5.0.0, `System.ComponentModel.Annotations` 5.0.0 | — |

**Consumidores externos:** não serão inventariados. Preservar contratos e linhas legadas com validação por aplicações de referência.

### Observações factuais relevantes

- A documentação preliminar (`tech.md`) afirmava apenas `netstandard2.0`/`2.1`; a auditoria confirma que **vários projetos também miram `net48`** e que **EFCore5 mira apenas `netstandard2.1`** e **EF6 mira `netstandard2.1;net48`**.
- `Version=2.0.0` é a versão declarada no build dos 14 pacotes legados (`EFCore10` declara `3.0.0`). Em consulta ao `nuget.org` (2026-12-02), confirmaram-se: 12 pacotes em `2.0.0` (`Api`, `Api.Client` e `Mailer` também em `2.0.1`), `Mailer.AWS` e `Mailer.SendGrid` apenas em `2.0.1` (com sobrecarga `Task<MailerResponse> Send(...)` ausente na `main`), `EFCore5` `2.0.0` publicado sob namespace `Softprime.Framework.EF` (enquanto a `main` usa `Softprime.Framework.EFCore5`) e `EFCore10` inédito (`404`). Disponibilidade em feed privado corporativo segue não verificada.

---

## Inventário de consumidores e dependências (#10)

> **Entregável da issue [#10] (Fase 0 — Conhecer e proteger)**.

O mapeamento detalhado dos 14 pacotes da solution, suas dependências internas e transitivas, e os bloqueadores de upgrade conhecidos estão documentados na íntegra no documento dedicado:

👉 **[Inventário de Pacotes, Consumidores e Dependências (`docs/package-inventory.md`)](package-inventory.md)**

### Síntese executiva dos achados:

- **14 pacotes catalogados:** Todos com `Version=2.0.0` no `.csproj` (versão declarada de build; versões efetivamente publicadas marcadas como `a confirmar`).
- **Suporte explícito a `net48` (9 pacotes):** `Domain`, `DAL`, `EFCore3`, `EF6`, `NH`, `Mailer`, `Mailer.AWS`, `Mailer.SendGrid`, `Multitenancy`. Consumidores legados corporativos precisam ser preservados via multi-targeting.
- **Assimetrias e bloqueadores críticos identificados:**
  - `EFCore5`: Mira **apenas `netstandard2.1`** (incompatível com `.NET Framework 4.8`).
  - `EF6`: Linha isolada (`netstandard2.1;net48`), ecossistema distinto de EF Core.
  - `Api` e `Multitenancy`: Acoplamento ao `Microsoft.AspNetCore.Mvc 2.2.0` / `Microsoft.AspNetCore 2.2.0` (fora de suporte desde 2019 e incompatível com .NET 8/10 moderno).
  - `Common.Security`: Exige auditoria e preservação comportamental de algoritmos criptográficos para não quebrar a leitura de dados legados já armazenados.
  - `Mailer`: Depende de versão Release Candidate instável (`RazorLight 2.0.0-rc.3`) com compilação Roslyn em runtime.

---

## Estratégia de testes e baseline comportamental (#7)

> **Entregável da issue [#7] (Fase 0 — Conhecer e proteger)**.

A estratégia completa de testes de caracterização para fixar o comportamento atual pré-migração está documentada na íntegra no documento dedicado:

👉 **[Estratégia de Testes e Caracterização (`docs/test-strategy.md`)](test-strategy.md)**

### Síntese executiva da estratégia:

- **Framework, asserções e convenção aprovados:** `xUnit` + `Fluent Assertions 7.x`, com testes no padrão Arrange, Act, Assert (AAA). `Moq 4.x` como padrão para mocks de dependências externas; fakes manuais quando mais simples. Usar objetos reais para regras puras e banco de integração para persistência, sem mocks de `DbSet`/`IQueryable`. Fixar versões exatas e verificar execução na implementação. SQL Server e Oracle foram informados como bancos usuais dos consumidores; definir e testar combinações de referência de ORM/provider/versões/runtime, sem levantamento externo. SQLite é apenas complementar.
- **Estrutura 1:1 aprovada:**
  - Um projeto `tests/<NomeDaBiblioteca>.Tests/<NomeDaBiblioteca>.Tests.csproj` por biblioteca, criado junto dos primeiros testes relevantes, sem projetos vazios ou declaração automática de cobertura.
  - Domain, Common, DTOs e cada ORM têm projetos separados, com dependências e fixtures próprias. Contratos de persistência são exercitados nas implementações; `DAL.Tests` será criado quando houver comportamento concreto relevante.
  - `tests/Softprime.Framework.SmokeTests.Net48`, `Net10` e `Net8` quando aplicável: consumo dos pacotes NuGet reais (`.nupkg`), com cache isolado e registro do asset selecionado.
- **Matriz de execução aprovada para o planejamento:** `net48;net10.0` como ponto de partida para bibliotecas compartilhadas, com exceções por compatibilidade; EFCore5 somente em runtime moderno. Api/Multitenancy exigem validação legada separada da implementação modernizada. `net8.0` inicialmente nos smoke tests aplicáveis. Compilar e exercitar explicitamente o asset `netstandard2.0`, além de verificar a seleção normal do NuGet. Falhas de compatibilidade serão registradas como bloqueadores, não como execução bem-sucedida.
- **Ordem de prioridade de caracterização em 3 etapas:**
  1. *Etapa 1 (P0 - Crítica):* `EntityWithTypedId` (igualdade, `IsTransient`, hash em cache e hooks atualmente sem chamadas nos repositórios), paginação/CRUD e golden tests de criptografia em `Common.Security`. Preservar o `out total` atual, calculado após paginação; sua correção será mudança funcional separada.
  2. *Etapa 2 (P1 - Alta):* Mapeamentos e consultas relacionais dos ORMs (`EFCore3`, `EFCore5`, `EF6`, `NH`) e extensions selecionadas de `Common`, antes de migrar os respectivos pacotes.
  3. *Etapa 3 (P2 - Média):* DTOs, serialização HTTP e dispatchers de e-mail.
- **Invariante da Fase 0:** Nenhum projeto de teste foi criado no código-fonte nesta rodada; a criação dos `.csproj` ocorrerá no início da fase de desenvolvimento.
- **Caracterização e smoke tests aprovados:** registrar a baseline antes da migração e executar os cenários críticos e o consumo dos `.nupkg` por pacote. Incluir operações representativas de domínio, utilitários, persistência, HTTP, e-mail e hosting conforme aplicabilidade. Não enviar e-mails reais; executar persistência em ambientes de teste isolados SQL Server/Oracle nas combinações confirmadas. Infraestrutura e compatibilidade ainda não verificadas permanecem lacunas explícitas, sem declaração de cobertura.

---

## Baseline de APIs públicas e compatibilidade binária/comportamental (#11)

> **Entregável da issue [#11] (Fase 0 — Conhecer e proteger)**.

O detalhamento completo da baseline de superfícies públicas, critérios de detecção de breaking changes e especificações de ferramentas está documentado no documento dedicado:

👉 **[Estratégia de Baseline de APIs Públicas e Compatibilidade (`docs/api-baseline-strategy.md`)](api-baseline-strategy.md)**

Esta seção atende e documenta formalmente os dois gates obrigatórios vinculados à issue [#11]:

### 1. Baseline de APIs e estratégia de regressão definidas ([#11], [#7])

- **Abordagem híbrida de validação aprovada:**
  - *Camada 1 (Desenvolvimento e Git):* Analisador Roslyn `Microsoft.CodeAnalysis.PublicApiAnalyzers` com arquivos declarativos `PublicAPI.Shipped.txt` (congelando a versão estável `2.0.0`) e `PublicAPI.Unshipped.txt` (novas APIs). Fornece feedback imediato na compilação local e torna qualquer alteração na superfície pública 100% visível nos diffs de Pull Request no GitHub.
  - *Camada 2 (Empacotamento e CI):* Recurso nativo do SDK `EnablePackageValidation` com `PackageValidationBaselineVersion = 2.0.0`, validando os binários dos `.nupkg` contra o feed no `dotnet pack` e garantindo paridade entre fatias de multi-targeting (`net48`, `netstandard2.0`, `net10.0`), conforme prática comprovada no `Codout.Framework`.
- **Critérios objetivos de breaking changes definidos:**
  - *Quebra Binária:* Remoção/renomeação de tipos ou membros públicos/protegidos, mudança de namespace, alteração de assinaturas, adição de parâmetros (mesmo opcionais, que quebram binários antigos em C# sem recompilação), adição do modificador `sealed` e adição de métodos a interfaces públicas em runtimes sem Default Interface Methods (`net48`/`netstandard2.0`).
  - *Quebra de Compilação:* Ambiguidade de sobrecargas e renomeação de parâmetros que quebrem invocação com argumentos nomeados.
  - *Quebra Comportamental:* Proteção mandatória dos 3 pontos críticos identificados: estabilidade de hash e igualdade em `EntityWithTypedId`, preservação da semântica atual do parâmetro `out total` na paginação de `IRepository.Find`, e *golden tests* de criptografia em `Common.Security` para garantir decifragem contínua de dados legados já gravados em produção.
- **Estratégia de regressão e testes mínimos (alinhada à issue [#7]):**
  - Ordem de prioridade em 3 etapas:
    1. *Etapa 1 (P0 - Crítica):* `EntityWithTypedId` (igualdade e cache de hash), golden tests de criptografia em `Common.Security`, operações CRUD e paginação de `IRepository`.
    2. *Etapa 2 (P1 - Alta):* Mapeamentos relacionais de ORMs (`EFCore3`, `EFCore5`, `EF6`, `NH`) em ambientes isolados com SQL Server e Oracle.
    3. *Etapa 3 (P2 - Média):* DTOs (`Api.Dto`), clientes HTTP (`Api.Client`) e dispatchers de e-mail (`Mailer`).
  - Invariante da Fase 0 respeitada: nenhuma cobertura de testes é declarada atingida.

### 2. Plano para validar consumidores net48 ([#11])

Dado que 9 dos 14 pacotes da solution (`Domain`, `DAL`, `EFCore3`, `EF6`, `NH`, `Mailer`, `Mailer.AWS`, `Mailer.SendGrid`, `Multitenancy`) atendem obrigatoriamente consumidores corporativos legados em `.NET Framework 4.8`, o plano de validação específico para `net48` é estruturado em 4 etapas:

1. **Invariante de compatibilidade de target:**
   - `.NET Standard 2.1 NÃO roda em .NET Framework 4.8`.
   - Consumidores legados em `net48` consomem a fatia `netstandard2.0` (em projetos multi-target compartilhados) ou o target nativo `net48` explícito.
   - Qualquer pacote evoluído que sirva `net48` deve manter compilação e testes específicos no target `net48`.
2. **Ambiente de execução dos testes:**
   - A validação de `net48` exige runners Windows na esteira de CI (não roda em runners Linux puros).
   - Testes de regressão automatizados e testes de fumaça (*smoke tests*) serão compilados e executados sob o runtime `.NET Framework 4.8` no Windows.
3. **Validação prática com aplicação-piloto legada:**
   - Selecionar uma aplicação corporativa legada da Softprime rodando em `.NET Framework 4.8` que consuma o núcleo do framework (`Domain`, `DAL`, `EF6` ou `NH`).
   - Gerar pacotes pré-lançamento (ex.: `2.1.0-preview.1` ou `2.1.0-rc.1`) em um feed NuGet corporativo interno de homologação (sem publicação em feeds públicos).
   - Apontar a aplicação-piloto para a versão pré-lançamento, compilar a solução completa e executar sua suíte de testes de integração e smoke tests de operações reais de banco de dados (SQL Server / Oracle).
4. **Gate de aprovação manual e rollback:**
   - Nenhuma versão com alterações de target ou dependências será promovida para o feed principal sem a aprovação formal (*sign-off*) dos responsáveis pela aplicação-piloto legada.
   - Em caso de qualquer incompatibilidade ou regressão binária/comportamental detectada, o pacote pré-lançamento é cancelado no feed interno e a issue é devolvida para correção.

---

## Arquitetura alvo proposta

> **Decisões arquiteturais aprovadas na issue [#3]** (Fase 1 — Definir e automatizar). Documento de especificação detalhada: 👉 **[Matriz de Compatibilidade e Estratégia de Targets (`docs/target-compatibility-matrix.md`)](target-compatibility-matrix.md)**.

- **Separação estrita de papéis:**
  - **Contratos e Utilitários Compartilhados:** Alvo primário universal em `netstandard2.0`, preservando `net48` nativo nos projetos onde já existe (`Domain`, `DAL`, `Api.Dto`, `Api.Client`). Atendem universalmente a `net48`, `net8.0` e `net10.0`.
  - **Implementações Web Modernas:** Alvo multi-targeting em `net10.0;net8.0` via `<FrameworkReference Include="Microsoft.AspNetCore.App" />` (`Api`, `Multitenancy`).
  - **Implementação Moderna de Persistência:** Novo pacote `Softprime.Framework.EFCore10` em `net10.0;net8.0` ([#5]).
  - **Linhas Legadas Isoladas:** Preservação estrita das linhas de persistência existentes (`EF6`, `EFCore3`, `EFCore5`, `NH`) sem migrações forçadas.
- **Referência Moderna LTS:** `.NET 10` é a referência moderna LTS primária (GA 2025-11-11, suporte até 2028-11-10).
- **Transição Corporativa Segura com `.NET 8` (`net8.0`):** Embora o suporte oficial do .NET 8 / EF Core 8 tenha encerrado em 2026-11-10, por decisão registrada em 2026-12-02 os pacotes modernos `3.0.0` (`EFCore10`, `Api`, `Multitenancy`) mantêm `net10.0;net8.0` exclusivamente como compatibilidade de transição para quem ainda migra para o .NET 10 LTS.
- **Multi-targeting com Justificativa Registrada:** Apenas adotado onde houver incompatibilidade de shared framework ou otimização comprovada. Proibido multi-targeting cosmético ou redundante com `netstandard2.1`.

### Invariantes de compatibilidade (fatos consolidados)

1. **`.NET Standard 2.1` NÃO é compatível com `.NET Framework 4.8`.** Para servir `net48`, os pacotes utilizam `netstandard2.0` ou `net48` explícito. `netstandard2.1` será descontinuado dos pacotes compartilhados na Fase 2 por ser redundante.
2. **Resolução de pacotes no NuGet:**
   - Um pacote `netstandard2.0` atende com perfeição `net48`, `net8.0` e `net10.0`.
   - Um pacote `netstandard2.0;net10.0` permite a `net10.0` usar o asset moderno; consumidores `net8.0` caem com total segurança no asset `netstandard2.0`.
   - Implementações web modernas exclusivas (`Api`, `Multitenancy`, `EFCore10`) usam `net10.0;net8.0` para cobrir todo o espectro moderno.
3. **ASP.NET Core moderno (`Microsoft.AspNetCore.App`)** não é referenciável a partir de `net48` nem de `netstandard2.0`. Consumidores web legados em `net48` permanecem atendidos pela linha estável `2.0.0`.
4. **EF6 é linha distinta de EF Core.** O pacote `Softprime.Framework.EF6` é mantido isolado (`netstandard2.1;net48`).

---

## Matriz de compatibilidade

> **Matriz aprovada por pacote na issue [#3]**. Para detalhes sobre resolução do NuGet, justificativas individuais e diretrizes de CI, consulte 👉 **[docs/target-compatibility-matrix.md](target-compatibility-matrix.md)**.

| Pacote (`PackageId`) | Papel Arquitetural | Targets Atuais | Targets Aprovados (Alvo) | Suporte `net48` | Suporte `net8.0` | Adoção .NET 10 | Destino `netstandard2.1` |
|---|---|---|---|---|---|---|---|
| `Common` | Utilitário compartilhado | `netstandard2.0;netstandard2.1` | `netstandard2.0` *(+ `net10.0` se justificado em #6)* | Sim (via `netstandard2.0`) | Sim (via `netstandard2.0`) | Sob demanda de otimização | Remover na Fase 2 |
| `Domain` | Contrato de domínio | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via `netstandard2.0`) | Transparente via `netstandard2.0` | Remover na Fase 2 |
| `DAL` | Contrato de persistência | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via `netstandard2.0`) | Transparente via `netstandard2.0` | Remover na Fase 2 |
| `Api.Dto` | Contrato de DTO | `netstandard2.0;netstandard2.1` | `netstandard2.0` | Sim (via `netstandard2.0`) | Sim (via `netstandard2.0`) | Transparente via `netstandard2.0` | Remover na Fase 2 |
| `Api.Client` | Cliente HTTP | `netstandard2.0;netstandard2.1` | `netstandard2.0` *(+ `net10.0` em #6)* | Sim (via `netstandard2.0`) | Sim (via `netstandard2.0`) | Alvo na modernização #6 | Remover na Fase 2 |
| `EF6` | Persistência legada EF6 | `netstandard2.1;net48` | `netstandard2.1;net48` | Sim (nativo `net48`) | Sim (via `netstandard2.1`) | Não se aplica | Manter (linha legada) |
| `EFCore3` | Persistência legada EF Core 3 | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via standard) | Não se aplica | Remover na Fase 2 |
| `EFCore5` | Persistência legada EF Core 5 | `netstandard2.1` | `netstandard2.1` | Não atende (congelado) | Sim (via `netstandard2.1`) | Não se aplica | Manter (linha legada) |
| `NH` | Persistência legada NHibernate | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via `netstandard2.0`) | Avaliar em #5 | Remover na Fase 2 |
| `EFCore10` | Persistência moderna (implementado) | `net10.0;net8.0` (`3.0.0`) | **`net10.0;net8.0`** | Não atende (incompatível) | Sim (transição `net8.0`) | Sim (nativo `net10.0`) | Não se aplica |
| `Api` | Implementação Web API | `netstandard2.0;netstandard2.1` | **`net10.0;net8.0`** | Não atende (incompatível) | Sim (nativo `net8.0`) | Sim (nativo `net10.0`) | Remover na Fase 2 |
| `Multitenancy` | Implementação Web Multitenant | `netstandard2.0;netstandard2.1;net48` | **`net10.0;net8.0`** | Não atende (incompatível) | Sim (nativo `net8.0`) | Sim (nativo `net10.0`) | Remover na Fase 2 |
| `Mailer` | Mensageria / Contrato e Envio | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via standard) | Avaliar segregação em #6 | Remover na Fase 2 |
| `Mailer.AWS` | Sender AWS SES | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via standard) | Transparente via SDK | Remover na Fase 2 |
| `Mailer.SendGrid` | Sender SendGrid | `netstandard2.0;netstandard2.1;net48` | `netstandard2.0;net48` | Sim (nativo `net48`) | Sim (via standard) | Transparente via SDK | Remover na Fase 2 |

---

## Política NuGet

> **Política oficial aprovada na issue [#12]** (Fase 1 — Definir e automatizar). Documento de especificação detalhada: 👉 **[Política de Versionamento, Suporte e Publicação NuGet (`docs/nuget-versioning-policy.md`)](nuget-versioning-policy.md)**.

- **SemVer 2.0.0 Rigoroso:** Critérios objetivos para MAJOR, MINOR e PATCH vinculados à superfície pública de API ([#11]). Quebra de compatibilidade binária ou comportamental exige major.
- **Distinção entre Versão de Pacote e Target Framework:** Subir ou adicionar um target (ex.: adicionar `net10.0` a um pacote que mantém `netstandard2.0`) **não** é major, configurando minor, pois consumidores existentes continuam atendidos. Remoção de target sem alternativa compatível exige major.
- **Imutabilidade Absoluta:** **Nunca** sobrescrever uma versão já publicada no feed corporativo. Versões defeituosas são deslistadas (*unlisted*) ou depreciadas, e a correção é publicada em novo patch (`X.Y.Z+1`).
- **Coexistência de Linhas Paralelas:** Linha 2.x mantida para correções críticas e segurança de consumidores legados em `.NET Framework 4.8`; modernização avança na linha 3.0.0 (`Api`, `Multitenancy`, `EFCore10`, contratos modernizados).
- **Publicação com Aprovação Manual:** Sem publish automático contínuo em produção neste ciclo. Publicações estáveis exigem gatilho manual (`workflow_dispatch`), aprovação formal (*sign-off*) e validação prévia com aplicações-piloto (1 legada em `net48` e 1 moderna em `net8/10`).
- **Centralização de Metadados:** Padronização em `src/Directory.Build.props` planejada na issue [#9]; Central Package Management (`Directory.Packages.props`) adiado para evitar quebras em EFCore3/EFCore5.

---

## Padronização de metadados e versões (#9)

> **Entregável da issue [#9] (Fase 1 — Definir e automatizar)**.

### Especificação proposta (#9 — somente planejamento)

A proposta é criar **`src/Directory.Build.props` em uma implementação futura**, centralizando os metadados comuns dos 14 projetos. Esta issue entrega apenas a especificação e a avaliação de CPM: não cria arquivos de build nem altera `.csproj`.

O arquivo proposto terá um elemento raiz `Project` e um `PropertyGroup` com os seguintes valores, extraídos dos projetos atuais:

| Propriedade | Valor proposto, preservando o atual |
|---|---|
| `Authors` | `Marcelo Paiva` |
| `Company`, `Copyright` | `Softprime` |
| `PackageProjectUrl`, `RepositoryUrl` | `https://github.com/softprime/Softprime.Framework` |
| `RepositoryType` | `git` |
| `PackageTags` | `Softprime;Framework` |
| `PackageIcon` | `logo-nuget.png` |
| `PackageLicenseFile` | `LICENSE.txt` |
| `PackageRequireLicenseAcceptance` | `false` |
| `GeneratePackageOnBuild` | `true` |
| `Version` | `2.0.0` |

`Version=2.0.0` apenas registra o valor atual a preservar na migração; não é uma nova política para futuros pacotes nem evidência das versões publicadas no feed. O fluxo de alteração da versão central deve ser coordenado com a [#12]. `PackageId` continuará implícito, derivado do nome de cada projeto.

Na implementação futura, deverão permanecer nos `.csproj`:

- `Description` em português e tags específicas de Mailer, Mailer.AWS e Mailer.SendGrid. As tags específicas substituem o valor comum e preservam também `Softprime;Framework`.
- `TargetFramework`/`TargetFrameworks`, dependências externas com suas versões e condições, e referências entre projetos.
- Os itens `None` com `Pack=true` que incluem `../../LICENSE.txt` e o `logo-nuget.png` local na raiz de cada pacote. A proposta não exige mover assets nem mudar o modelo de licença.

Somente as declarações comuns migradas ao props deverão ser removidas dos projetos. `Product`, `PackageIconUrl` e `PackageLicenseExpression` estão vazios; não propagar essas declarações ao arquivo comum. Uma eventual remoção dos campos vazios dos projetos exige conferir a equivalência dos valores efetivos. Manter a licença por arquivo, sem adicionar uma expressão de licença em paralelo a `PackageLicenseFile`.

O MSBuild importa `Directory.Build.props` antes do corpo dos projetos; uma propriedade declarada posteriormente no `.csproj` sobrescreve o valor comum. Assim, as tags específicas dos mailers poderão permanecer nos projetos sem imports manuais. A busca para no primeiro arquivo encontrado ao subir pelos diretórios; futuros props mais próximos precisarão importar explicitamente o arquivo de `src/` se quiserem herdar seus valores. Esse comportamento está descrito na [documentação oficial do MSBuild](https://learn.microsoft.com/en-us/visualstudio/msbuild/customize-by-directory).

A localização em `src/` limita a herança às bibliotecas ali contidas: futuros projetos em `tests/` e `samples/` na raiz não receberão essa configuração. Se um projeto sem finalidade de publicação for criado dentro de `src/`, deverá sobrescrever `IsPackable=false` e `GeneratePackageOnBuild=false` no próprio `.csproj`. Não centralizar targets nesta proposta; a matriz de compatibilidade continua na [#3].

### Decisão separada sobre Central Package Management

**Decisão de planejamento: adiar a adoção de CPM.** A futura centralização de metadados não deverá criar `Directory.Packages.props` nem ativar `ManagePackageVersionsCentrally`; manter as versões das dependências nos projetos. Uma eventual adoção será uma alteração independente.

O inventário atual contém 16 referências diretas a 13 IDs distintos. A repetição com a mesma versão se concentra em `System.ComponentModel.Annotations` 5.0.0 (Common, Domain e Multitenancy). `Microsoft.EntityFrameworkCore` tem duas linhas intencionais: 3.1.11 no EFCore3 e 5.0.2 no EFCore5. Centralizar ingenuamente esse ID em uma única versão alteraria o contrato dos pacotes. As demais dependências diretas aparecem em apenas um projeto cada.

A migração para CPM exigiria criar entradas `PackageVersion`, remover as versões dos `PackageReference` e modelar explicitamente a diferença entre os projetos EFCore3 e EFCore5. Condições apenas por target não resolveriam a distinção, pois ambos publicam `netstandard2.1`. Também seria necessário validar restore, grafo transitivo e dependências dos `.nuspec` em todos os targets. O benefício imediato de reduzir duplicação não justifica ampliar a mudança de metadados para esse trabalho; a matriz de targets e a evolução dos ORMs seguem nas issues [#3] e [#5].

Uma futura adoção deve preservar inicialmente as versões atuais, explicitar as exceções por projeto e comparar os grafos restaurados e os grupos de dependências dos pacotes. Não habilitar transitive pinning incidentalmente: essa opção pode promover dependências transitivas a diretas. A configuração e seus efeitos estão documentados em [Central Package Management — NuGet](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management).

### Procedimento proposto para validar a futura implementação

Antes da migração, registrar o commit de referência e manter uma cópia isolada da versão anterior. Construir a referência e a versão alterada com o mesmo SDK, configuração Release, fontes NuGet, versões de dependências e targets. Garantir que a referência não herde o props da versão alterada. Usar pastas de saída distintas e sem pacotes de outras execuções.

Procedimento de verificação:

1. Avaliar os 14 projetos com `dotnet msbuild <projeto> -getProperty:<lista>`, antes e depois: autoria, empresa, produto, descrição, copyright, URLs, tipo de repositório, tags, ícone, licença, aceitação da licença, geração de pacote, `Version`, `PackageVersion`, `PackageId` e targets. Confirmar equivalência, inclusive dos campos vazios removidos.
2. Executar restore e `dotnet build <solution> -c Release --no-restore` nas duas versões. Executar `dotnet pack <solution> -c Release --no-build --no-restore -o <pasta>` com diretórios de saída distintos para referência e versão alterada. Não publicar os pacotes.
3. Exigir exatamente os mesmos 14 nomes de pacotes. Abrir os `.nupkg` como ZIP e comparar os `.nuspec` completos como XML, incluindo identidade, versão, descrição, tags, licença, ícone, repositório, grupos de dependências e versões.
4. Comparar a lista de arquivos `lib/<target>/` para conferir os assets publicados. Exigir `LICENSE.txt` e `logo-nuget.png` na raiz de todos os pacotes e comparar seu conteúdo por SHA-256. Não exigir igualdade binária do ZIP ou das DLLs, pois caminhos e outros dados de build podem variar.
5. Registrar SDK, commit de referência, comandos, resultados e avisos preexistentes. Falhas de restore/build/pack são bloqueios, não validação aprovada. Guardar logs e pacotes em uma pasta ignorada pelo Git, com resumo revisável na entrega da implementação.

A implementação futura será considerada validada quando os 14 projetos importarem `src/Directory.Build.props` automaticamente, as propriedades avaliadas forem equivalentes, build e pack passarem nos targets atuais e os pacotes preservarem metadados, dependências e assets conforme as verificações acima. Esta entrega de planejamento não afirma que a migração foi implementada.

---

## CI/CD planejado (#8)

> **Planejamento oficial da esteira de automação aprovado na issue [#8]** (Fase 1 — Definir e automatizar). Documento de especificação detalhada: 👉 **[Especificação da Esteira de Integração Contínua (`docs/ci-pipeline-spec.md`)](ci-pipeline-spec.md)**.

### Síntese executiva da esteira (GitHub Actions):
- **Topologia Padronizada 100% Windows (`windows-latest`):**
  - Todo o parque corporativo da Softprime opera exclusivamente em ambiente Windows (Windows Server e IIS). A esteira adota `windows-latest` de ponta a ponta com PowerShell Core (`pwsh`), garantindo suporte pleno aos alvos nativos `net48` (`Domain`, `DAL`, `EF6`, `Multitenancy`, `Mailer`, etc.), execução dos testes de runtimes modernos (`net8.0` e `net10.0`), compilando e exercitando os samples ([#21]) em ambiente com paridade total com a produção, eliminando custos e falsos positivos de compatibilidade Linux.
- **Gates de Compatibilidade Automatizados:**
  - Análise de superfície de API pública em tempo de compilação via Roslyn `PublicApiAnalyzers` (erros `RS0016` e `RS0017`).
  - Validação binária de pacotes e multi-targeting com `EnablePackageValidation=true` contra a baseline `2.0.0` durante o empacotamento ([#17]).
- **Validação de Samples e Smoke Tests ([#21]):**
  - Implementação do workflow dedicado `.github/workflows/samples-ci.yml` em `windows-latest`.
  - Compilação isolada de `samples/Softprime.Framework.Samples.sln` e execução da bateria de smoke tests via `samples/run-smoke-tests.ps1` (samples 01 a 07).
  - Auditoria estrita garantindo que `IsPackable=false` seja respeitado e nenhum pacote de sample seja produzido no pack.
- **Política Inviolável de Não-Publicação (No-Push no CI):**
  - O pipeline de CI **nunca** executa `dotnet nuget push`. Os pacotes `.nupkg` e `.snupkg` são arquivados estritamente como artefatos temporários no GitHub Actions com retenção de 7 dias para download, inspeção e testes locais. Publicação em produção permanece restrita ao workflow manual de release com aprovação formal (*sign-off*) dos mantenedores ([#12]).
- **Otimização e Concorrência:** Cache global de pacotes NuGet em `%userprofile%\.nuget\packages`, flags `--no-restore` e `--no-build` em estágios subsequentes e cancelamento automático de execuções redundantes em Pull Requests.


---

## Plano de modernização ASP.NET Core / MVC (#4)

> **Planejamento oficial da camada web aprovado na issue [#4]** (Fase 2 — Modernizar seletivamente). Documento de especificação detalhada: 👉 **[Plano de Modernização ASP.NET Core e Multitenancy (`docs/aspnetcore-modernization-plan.md`)](aspnetcore-modernization-plan.md)**.

### Síntese executiva do plano:
- **Substituição do Ecossistema ASP.NET Core 2.2 pelo Shared Framework:**
  - `Softprime.Framework.Api` e `Softprime.Framework.Multitenancy` eliminam todas as dependências diretas e transitivas de pacotes descontinuados (`Microsoft.AspNetCore.Mvc 2.2.0`, `Microsoft.AspNetCore 2.2.0`, `Microsoft.Extensions.Caching.Memory 5.0.0` e `System.ComponentModel.Annotations 5.0.0`).
  - Adoção exclusiva de `<FrameworkReference Include="Microsoft.AspNetCore.App" />` nos alvos modernos **`net10.0;net8.0`**.
- **Decisão Explícita sobre `net48` e Consumidores Legados:**
  - O Shared Framework moderno não é referenciável nem suportado em `.NET Framework 4.8` ou `.NET Standard 2.0/2.1`.
  - O suporte a `net48` e `netstandard2.x` é **descontinuado** em `Api` e `Multitenancy` na versão **`3.0.0`** (MAJOR SemVer).
  - A decisão é manter a linha legada **`2.0.0`** para consumidores em `net48`. A disponibilidade dessa versão no feed corporativo ainda precisa ser confirmada.
- **Preservação de Contrato em `IApi<TDto, TId>`:**
  - Preservar as assinaturas CRUD e o retorno `Task<IActionResult>`. Validar a compatibilidade binária, de compilação e de comportamento com baseline de API e aplicações de referência no shared framework moderno.
- **Endurecimento de Segurança em `ApiKeyAuthorizeFilter`:**
  - Preservação da herança `ActionFilterAttribute` e do retorno HTTP `403 Forbidden` (`StatusCodeResult(StatusCodes.Status403Forbidden)`).
  - Modernização planejada da leitura de cabeçalho (`TryGetValue`) e comparação de tempo constante (`CryptographicOperations.FixedTimeEquals`) contra ataques de temporização (*timing attacks*).
- **Adequação do Pipeline Multitenancy e DI:**
  - Garantia de interoperabilidade dos middlewares de resolução e branch de pipeline (`IApplicationBuilder.New()`) com o *Endpoint Routing* do ASP.NET Core 8/10.
  - Preservação da extensão `services.AddMultitenancy<TResolver>()` com proposta não-breaking de sobrecarga tipada `AddMultitenancy<TTenant, TResolver>()`.
- **Invariante da Fase 2 (Planejamento):**
  - Nenhuma alteração de código C# ou em arquivos de projeto (`.csproj`) foi realizada nesta rodada; todo o escopo de execução permanece documentado e especificado para os PRs subsequentes da Fase 2.

---

## Plano de modernização da camada de dados (#5)

Planejamento concluído e execução entregue: `Softprime.Framework.EFCore10` implementado e complementado ([#46], [#76]) e `netstandard2.1` removido das linhas compartilhadas/legadas aplicáveis ([#71]); depreciação de `EFCore5` no feed permanece para a Fase 3 ([#79]).

> **Planejamento oficial da camada de persistência aprovado na issue [#5]** (Fase 2 — Modernizar seletivamente). Documento de especificação detalhada: 👉 **[Plano de Modernização da Camada de Dados (`docs/data-layer-modernization-plan.md`)](data-layer-modernization-plan.md)**.

### Síntese executiva do plano:
- **Preservação e Manutenção das Linhas Legadas (`EF6`, `NH`, `EFCore3`, `EFCore5`):**
  - **Não consolidação / Não remoção:** EF6 (6.4.4) e NHibernate (5.3.5) são ecossistemas e tecnologias totalmente independentes de EF Core. Ficam preservadas como linhas ativas no feed corporativo para assegurar o funcionamento dos sistemas legados em `.NET Framework 4.8` com SQL Server e Oracle.
  - `Softprime.Framework.EFCore3` (3.1.11): Mantido congelado na versão `2.0.0` (com eventuais patches em `2.0.x`). Na Fase 2 de código, remove `netstandard2.1` por redundância, preservando `netstandard2.0;net48`.
  - `Softprime.Framework.EFCore5` (5.0.2): Permanece congelado na versão `2.0.0` (target exclusivo `netstandard2.1`). Será depreciado no feed corporativo quando os consumidores migrarem para o EF Core moderno.
- **Implementação da Nova Biblioteca Moderna `Softprime.Framework.EFCore10`:**
  - Multi-targeting nos alvos modernos **`net10.0;net8.0`** (conforme aprovado na issue [#3]).
  - Implementa `IRepository<T>` e `IUnitOfWork` sobre o EF Core 10 LTS e EF Core 8 LTS com dependências oficiais (`Microsoft.EntityFrameworkCore` 10.0.0 / 8.0.12).
  - Versionamento inicial na linha **`3.0.0`** (MAJOR SemVer).
- **Proteção e Mitigação de Riscos Comportamentais entre Versões de ORM:**
  - *Tracking & Identity Resolution:* Suporte a `AsNoTrackingWithIdentityResolution()` para consultas somente leitura complexas.
  - *Anti-patterns Assíncronos:* Eliminação dos wrappers `Task.Run` existentes no `EFRepository` legado em operações de `ChangeTracker` em memória (`DeleteAsync`, `UpdateAsync`).
  - *Quirk de Paginação:* Preservação do cálculo legado de `out total` nas versões `2.0.x` das bibliotecas legadas; introdução de `Task<PagedResult<T>> FindPagedAsync(...)` na nova biblioteca moderna.
  - *Operações em Lote:* Adoção de `ExecuteDeleteAsync` e `ExecuteUpdateAsync` diretamente no banco sem carregamento em memória.
- **Invariante da Fase 2 (Planejamento):**
  - Nenhuma alteração de código C# ou de arquivos de projeto (`.csproj`) foi realizada nesta rodada; todo o escopo de execução permanece documentado e especificado para os PRs subsequentes da Fase 2.

---

## Plano de migração (fases e gates)

### Fase 0 — Conhecer e proteger (pré-requisito de qualquer código)
- [#10] Inventário de consumidores e dependências (P0) — *Concluído no planejamento*
- [#11] Baseline de APIs públicas e comportamento (P0) — *Concluído no planejamento*
- [#7] Estratégia de testes / caracterização (P0) — *Concluído no planejamento*

### Fase 1 — Definir e automatizar
- [#3] Matriz de compatibilidade e estratégia de targets (P1) — *Concluído no planejamento*
- [#12] Política de versionamento, suporte e publicação (P1) — *Concluído no planejamento*
- [#8] Planejamento de CI (build/test/pack, sem publish) (P1) — *Concluído no planejamento*
- [#9] Centralização de metadados / avaliar CPM (P2) — *Concluído no planejamento*

### Fase 2 — Modernizar seletivamente (só após os gates)
- [#4] ASP.NET Core / MVC 2.2 → moderno (P1) — *Implementado (`Api` e `Multitenancy` em `3.0.0`, [#72])*
- [#5] Legado EF Core/EF6/NH + implementação EF Core 10 (P1) — *Implementado (`EFCore10` [#46]/[#76] e limpeza de `netstandard2.1` [#71])*
- [#6] Auditoria/atualização de dependências + segurança `Common.Security` (P1) — *Implementado ([#73], [#74], [#75])*

### Fase 3 — Consolidar e homologar
- [#13] Atualizar documentação/diretrizes para a arquitetura aprovada (P1) — *Concluído*
- Validação com consumidores, release candidate (prerelease) e **aprovação manual** de publicação.

### Gates obrigatórios antes do primeiro PR de modernização
- [x] Inventário auditado e lacunas de consumidores explicitadas ([#10])
- [x] Decisão de targets aprovada por pacote ([#3])
- [x] Baseline de APIs e estratégia de regressão definidas ([#11], [#7])
- [x] Plano para validar consumidores `net48` ([#11])
- [x] Regras de versionamento e rollback definidas ([#12])
- [x] Especificação da esteira de CI e matriz de runners documentada ([#8])

### Gates antes de release
- [ ] Build e testes passando nos targets aplicáveis
- [ ] Testes de integração essenciais + smoke tests de consumo (`net48`, `net10.0`, `net8.0` quando aplicável)
- [ ] Verificação de compatibilidade pública (API surface)
- [ ] Avaliação de breaking changes
- [ ] Pacote prerelease validado
- [ ] Aprovação manual de publicação

---

## Auditoria de dependências e segurança (`Common.Security`) (#6)

Auditoria documental concluída e atualizações da Fase 2 integradas (`Api.Client`, `NH`, `EF6`, `Mailer.AWS`, `Mailer.SendGrid`, `Mailer`/`RazorLight`, `Common.Security` em [#73]–[#75]).

> **Planejamento oficial de dependências e segurança aprovado na issue [#6]** (Fase 2 — Modernizar seletivamente). Documento de especificação detalhada: 👉 **[Relatório de Auditoria de Dependências e Segurança (`docs/dependency-and-security-audit.md`)](dependency-and-security-audit.md)**.

### Síntese executiva da auditoria:
- **Atualizações candidatas para dependências com vulnerabilidades conhecidas:**
  - `Newtonsoft.Json 12.0.3` (`Softprime.Framework.Api.Client`): Vulnerabilidade de alta severidade (GHSA-5crp-9r3c-p9vr — DoS por StackOverflow). Atualização candidata: atualização para `Newtonsoft.Json 13.0.3` no target `netstandard2.0` (compatibilidade net48 a validar).
  - `NHibernate 5.3.5` (`Softprime.Framework.NH`): Vulnerabilidade de alta severidade (GHSA-fg4q-ccq8-3r5q — SQL injection em mappings, HQL e utilitários). Atualização candidata: atualização para `NHibernate 5.7.1` e `FluentNHibernate 3.5.0` na linha legada 5.x, com validação dos mapeamentos.
- **Desacoplamento e Estabilização do Mailer:**
  - `RazorLight 2.0.0-rc.3` (`Softprime.Framework.Mailer`): Saída do pré-release antigo para a versão estável `RazorLight 2.3.1`.
  - Desacoplamento arquitetural (achado do comparativo com Codout [#17]/[#22]): introdução da abstração `ITemplateRenderer` para separar o contrato de despacho de e-mails da compilação de templates Razor, viabilizando testes mais simples e novos renderizadores sem acoplamento forçado.
- **Atualização Seletiva de Pacotes Adicionais:**
  - `EntityFramework 6.4.4` (`Softprime.Framework.EF6`): Atualização para `EntityFramework 6.5.1` (candidata; depreciação e compatibilidade precisam ser verificadas).
  - `AWSSDK.SimpleEmailV2 3.5.1.25`: Atualização para a linha estável madura `3.7.x` candidata, com suporte vigente a confirmar.
  - `SendGrid 9.22.0`: Atualização menor/patch para `SendGrid 9.29.3`.
- **Invariantes Invioláveis de Segurança e Retrocompatibilidade (`Common.Security`):**
  - **Preservação de Leitura:** Nenhuma chave, IV ou rotina de descriptografia legada (`CryptoString.Decrypt`, `CryptoFile.DecryptFile`, `SimpleHash.VerifyHash`) será descontinuada ou alterada de forma incompatível. A leitura dos dados já cifrados deve ser validada com testes de regressão.
  - **Criptografia Moderna Paralela:** Especificação de `AesCryptoString` (AES-256 com IV dinâmico e chave externa) com detecção automática de formato por prefixo (`$aes$v1$`) no `Decrypt`.
  - **Rehash Transparente de Senhas no Login:** Especificação de `IPasswordHasher` moderno (Argon2id/PBKDF2). Durante a autenticação, se a senha for válida pelo algoritmo legado do `SimpleHash`, o sistema aciona o rehash transparente em background, atualizando o hash no banco sem exigir ação do usuário final.
- **Invariante da Fase 2 (Planejamento):**
  - Nenhuma alteração de código C# ou de arquivos de projeto (`.csproj`) foi realizada nesta rodada; todo o escopo de execução permanece documentado e especificado para os PRs subsequentes da Fase 2.

---

## Backlog de issues

### Frente A — avaliação de componentes (#22)

A revisão de [docs/codout-gap-analysis.md](codout-gap-analysis.md), em 2026-11-17,
compara revisões fixadas dos dois repositórios e apresenta recomendações para
aprovação. Prioriza práticas de validação de pacotes/testes (#11/#8/#7) e a
adaptação do desenho de Security/Mailer (#6). Os componentes novos permanecem
candidatos sem demanda confirmada; nenhum pacote ou sub-issue de implementação
é criado por esta análise. O registro de defeitos do próprio Codout impede
presumir que suas implementações estejam prontas para incorporação.

A #22 foi concluída e fechada após integração da revisão do PR `#43`. A cronologia pública e o nome do build de compatibilidade de Multitenancy estão registrados; eventuais novos componentes permanecem candidatos condicionados à demanda confirmada.
### Modernização dos pacotes

| # | Título | Prioridade | Fase | Bloqueada por | Status / Entregável |
|---|---|---|---|---|---|
| [#10] | [Arquitetura] Inventariar consumidores e dependências | P0 | 0 | — | Entregue ([docs/package-inventory.md](package-inventory.md)) |
| [#11] | [Qualidade] Baseline de APIs públicas e compatibilidade | P0 | 0 | relaciona #7, #10 | Entregue ([docs/api-baseline-strategy.md](api-baseline-strategy.md)) |
| [#7]  | Estratégia de testes / caracterização | P0 | 0 | — | Entregue ([docs/test-strategy.md](test-strategy.md)) |
| [#3]  | [Arquitetura] Matriz de compatibilidade e targets | P1 | 1 | #10, #11 | Entregue ([docs/target-compatibility-matrix.md](target-compatibility-matrix.md)) |
| [#12] | [NuGet] Política de versionamento e publicação | P1 | 1 | relaciona #9, #8 | Entregue ([docs/nuget-versioning-policy.md](nuget-versioning-policy.md)) |
| [#8]  | Planejamento de CI (GitHub Actions) | P1 | 1 | relaciona #7, #3, #12 | Entregue ([docs/ci-pipeline-spec.md](ci-pipeline-spec.md)) |
| [#9]  | Centralizar metadados / avaliar CPM | P2 | 1 | relaciona #12, #3 | Entregue (Seção "Padronização de metadados e versões") |
| [#4]  | ASP.NET Core / MVC 2.2 → moderno | P1 | 2 | relaciona #3, #10, #11, #12 | Entregue ([docs/aspnetcore-modernization-plan.md](aspnetcore-modernization-plan.md)) |
| [#5]  | Legado EF/NH + EF Core 10 | P1 | 2 | relaciona #3, #10, #12 | Implementado (`EFCore10` [#46]/[#76] e remoção de `netstandard2.1` [#71]) |
| [#6]  | Dependências + segurança `Common.Security` | P1 | 2 | relaciona #3, #11, #12 | Implementado ([#73], [#74], [#75]) |
| [#13] | [Docs/Kiro] Atualizar diretrizes | P1 | 3 | relaciona #3, #12 | Entregue (`README.md`, `.kiro/steering/`, `CONTRIBUTING.md`) |
| [#23] | [Frente B] Samples e experiência do desenvolvedor (DX) | P1 | DX | relaciona #18, #19, #20, #21 | Concluído (`01`–`08` e `samples-ci.yml`) |
| [#18] | [DX] Definir padrão de samples e documentação | P1 | DX | — | Entregue ([docs/samples-design.md](samples-design.md)) |
| [#19] | [Samples] Exemplos isolados por componente (01–07) | P2 | DX | #18, #3 | Entregue ([samples/README.md](../samples/README.md); `03` migrado em [#77]) |
| [#20] | [Samples] Aplicação demonstrativa integrada (08) | P2 | DX | #19 | Entregue (`samples/08-CompleteSample`) |
| [#21] | [CI] Compilar e executar smoke tests dos samples | P2 | DX | #18, #8 | Entregue (`samples-ci.yml` e `samples/validate-ci.ps1`) |
| [#51]–[#58] | Caracterização SDK, `EF6`/`NH` e CI (`sdk-ci.yml`) | P0–P1 | 0–1 | #7, #8 | Entregues na `main` (`tests/` e `.github/workflows/sdk-ci.yml`) |
| [#67] | Implementar `src/Directory.Build.props` e baseline de APIs | P1 | 1 | #9, #11 | Entregue na `main` (`src/Directory.Build.props` e `PublicAPI.*.txt`) |
| [#71]–[#77] | Execução da Fase 2 (targets, web, deps, security, mailer, EFCore10, sample 03) | P1 | 2 | #4, #5, #6, #67 | Entregues na `main` (PRs `#80`–`#86`) |
| [#78] | Completar pipeline de produção (`preflight`, `TreatWarningsAsErrors`, spec) | P1 | 1–3 | #67, #73, #75 | Implementado em `.github/workflows/sdk-ci.yml`, `tests/ci-preflight.ps1` e `docs/ci-pipeline-spec.md` |
| [#79] | Workflow manual de release NuGet, saneamento de feed e homologação com pilotos | P1 | 3 | #71–#78 | Pendente (Fase 3) |

### Critérios de aceite e merges de origem (#4 e #13)

- **[#4] · Planejamento ASP.NET Core e Multitenancy.** O [PR #30](https://github.com/softprime/Softprime.Framework/pull/30), integrado no [merge `2fbaf64`](https://github.com/softprime/Softprime.Framework/commit/2fbaf6465da3e83c92185df83fd4baaa2d6ca02c), documentou a adoção de `Microsoft.AspNetCore.App`, a adaptação de pipeline e DI e a manutenção da linha legada para `net48`. O [plano da camada web](aspnetcore-modernization-plan.md) registra o impacto de mudanças em `IApi<TDto, TId>` e preserva o retorno HTTP 403 do `ApiKeyAuthorizeFilter`. A alteração dos projetos e os testes de compatibilidade pertencem à implementação da Fase 2.
- **[#13] · Diretrizes de arquitetura e governança.** O [PR #33](https://github.com/softprime/Softprime.Framework/pull/33), integrado no [merge `102d710`](https://github.com/softprime/Softprime.Framework/commit/102d710bbdb7730a32ec3a7beb329251dd64f44c), separou a arquitetura vigente da arquitetura alvo no [README](../README.md) e nas diretrizes Kiro de [produto](../.kiro/steering/product.md), [estrutura](../.kiro/steering/structure.md) e [tecnologia](../.kiro/steering/tech.md). Os novos projetos seguem a [matriz de targets e critérios de exceção](target-compatibility-matrix.md) e a [política de versionamento](nuget-versioning-policy.md). `netstandard2.1` e a versão declarada `2.0.0` descrevem o legado.

### Primeiro lote seguro de execução

Começar **somente** pela Fase 0: [#10], [#11] e [#7]. São somente planejamento/levantamento, não alteram código e destravam todo o resto. Nenhum PR de modernização de código antes de os gates da Fase 0/1 fecharem.

---

## Riscos / pendências

- **Consumidores externos e NuGet:** não haverá levantamento externo. Em consulta ao `nuget.org` (2026-12-02), confirmaram-se `2.0.0` em 12 pacotes, `2.0.1` em `Api`/`Api.Client`/`Mailer`/`Mailer.AWS`/`Mailer.SendGrid`, divergências históricas de `EFCore5` (`EF` vs `EFCore5`) e `Mailer.AWS`/`SendGrid` (`Task<MailerResponse> Send(...)`), e ausência de `EFCore10`. Disponibilidade em feed privado corporativo segue a confirmar.
- **`Common.Security`:** Auditoria concluída na issue [#6] em [docs/dependency-and-security-audit.md](dependency-and-security-audit.md). Formalizado o requisito de retrocompatibilidade de leitura de dados preexistentes e especificado o rehash transparente no login.
- **`net48` + ASP.NET Core moderno:** o [plano da issue #4](aspnetcore-modernization-plan.md) prevê retirar o suporte a `net48` de `Api` e `Multitenancy` na linha `3.0.0` e manter a linha legada `2.0.0`. A implementação e a confirmação da disponibilidade no feed corporativo seguem pendentes.
- **Runners de CI:** mitigado e formalizado no planejamento da esteira de CI em [#8] ([docs/ci-pipeline-spec.md](ci-pipeline-spec.md)) com topologia unificada 100% Windows (`windows-latest`), garantindo paridade com a produção (IIS/Windows Server) e suporte direto a `net48` e aos runtimes modernos.
- **Documentação:** Resolvido na issue [#13]. As diretrizes em `.kiro/steering/` (`tech.md`, `product.md`, `structure.md`) e `README.md` foram devidamente harmonizadas, eliminando a instrução inadequada de `netstandard2.1`/`2.0.0` para novos projetos e separando o estado atual factual (2.0.0) da arquitetura alvo (SemVer 2.0.0, targets [#3], CI [#8] e governança [#17]/[#22] em `CONTRIBUTING.md`).
- **Persistência legada vs. EF Core moderno:** mitigado e formalizado no planejamento da issue [#5] ([docs/data-layer-modernization-plan.md](data-layer-modernization-plan.md)): EF6 e NHibernate preservados como linhas ativas independentes; EFCore3 e EFCore5 congelados na linha 2.0.0; e novo pacote EFCore10 adotará targets net10.0;net8.0 sem remoções prematuras.

---

<!-- Links -->
[#3]: https://github.com/softprime/Softprime.Framework/issues/3
[#4]: https://github.com/softprime/Softprime.Framework/issues/4
[#5]: https://github.com/softprime/Softprime.Framework/issues/5
[#6]: https://github.com/softprime/Softprime.Framework/issues/6
[#7]: https://github.com/softprime/Softprime.Framework/issues/7
[#8]: https://github.com/softprime/Softprime.Framework/issues/8
[#9]: https://github.com/softprime/Softprime.Framework/issues/9
[#10]: https://github.com/softprime/Softprime.Framework/issues/10
[#11]: https://github.com/softprime/Softprime.Framework/issues/11
[#12]: https://github.com/softprime/Softprime.Framework/issues/12
[#13]: https://github.com/softprime/Softprime.Framework/issues/13
[#17]: https://github.com/softprime/Softprime.Framework/issues/17
[#21]: https://github.com/softprime/Softprime.Framework/issues/21
[#18]: https://github.com/softprime/Softprime.Framework/issues/18
[#19]: https://github.com/softprime/Softprime.Framework/issues/19
[#20]: https://github.com/softprime/Softprime.Framework/issues/20
[#23]: https://github.com/softprime/Softprime.Framework/issues/23
[#46]: https://github.com/softprime/Softprime.Framework/issues/46
[#51]: https://github.com/softprime/Softprime.Framework/issues/51
[#53]: https://github.com/softprime/Softprime.Framework/issues/53
[#54]: https://github.com/softprime/Softprime.Framework/issues/54
[#55]: https://github.com/softprime/Softprime.Framework/issues/55
[#58]: https://github.com/softprime/Softprime.Framework/issues/58
[#67]: https://github.com/softprime/Softprime.Framework/issues/67
[#71]: https://github.com/softprime/Softprime.Framework/issues/71
[#72]: https://github.com/softprime/Softprime.Framework/issues/72
[#73]: https://github.com/softprime/Softprime.Framework/issues/73
[#74]: https://github.com/softprime/Softprime.Framework/issues/74
[#75]: https://github.com/softprime/Softprime.Framework/issues/75
[#76]: https://github.com/softprime/Softprime.Framework/issues/76
[#77]: https://github.com/softprime/Softprime.Framework/issues/77
[#78]: https://github.com/softprime/Softprime.Framework/issues/78
[#79]: https://github.com/softprime/Softprime.Framework/issues/79
